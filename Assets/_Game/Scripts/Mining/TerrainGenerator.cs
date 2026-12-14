using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using Underlab.Core;

namespace Underlab.Mining
{
    public enum TileKind { Empty, Surface, Layer1, Layer2, Layer3, Ore, Bedrock }

    [Serializable]
    public struct TerrainCell
    {
        public TileKind kind;
        public ResourceType ore;   // chỉ có nghĩa khi kind == Ore
        public int oreAmount;
        public int maxHp;
        public float hp;
        public bool reinforced;
        public int layer;              // tầng 1..3 (0 = ô trống / viền)
        public int requiredDrillLevel; // mũi khoan thấp hơn cấp này thì không đào được (bom vẫn phá được)
        public bool hardRock;          // đá cứng: cùng tầng nhưng lâu vỡ hơn
        public bool gas;               // túi khí độc

        public bool IsSolid => kind != TileKind.Empty;
        public bool IsBreakable => IsSolid && kind != TileKind.Bedrock && !reinforced;
    }

    /// <summary>
    /// Sinh map lòng đất trên Tilemap và giữ dữ liệu từng ô (loại, HP, quặng).
    /// Toạ độ: mặt đất ở y = 0; hàng ô trên cùng là cell y = -1, đào xuống y âm.
    /// x chạy từ -width/2 tới width/2 - 1. Viền trái/phải/đáy là bedrock.
    /// Drill (A03) dùng: TryGetCell / Damage / OnCellDestroyed.
    /// </summary>
    public partial class TerrainGenerator : MonoBehaviour
    {
        [SerializeField] private TerrainConfig config;
        [SerializeField] private Tilemap tilemap;
        [SerializeField] private bool generateOnAwake = true;

        /// <summary>Phát khi 1 ô bị phá (cell, dữ liệu trước khi phá).</summary>
        public event Action<Vector3Int, TerrainCell> OnCellDestroyed;

        public TerrainConfig Config => config;
        public Tilemap Tilemap => tilemap;
        public int Width => config.width;
        public int Depth => config.depth;
        public int MinX => -config.width / 2;
        public int MaxX => MinX + config.width - 1;
        internal float EntranceOpeningWidth => Mathf.Min(config.entranceShaftWidth,
            Mathf.Max(2, config.entranceChamberWidth), config.entranceHatchWidth);

        /// <summary>Khung thế giới của map (kể cả viền bedrock).</summary>
        public Bounds WorldBounds
        {
            get
            {
                var min = new Vector3(MinX - 1, -config.depth - 1, 0f);
                var max = new Vector3(MaxX + 2, 0f, 0f);
                var b = new Bounds();
                b.SetMinMax(min, max);
                return b;
            }
        }

        private TerrainCell[,] cells; // [x - MinX + 1, -y - 1 + 0] với viền
        private System.Random rng;

        private void Awake()
        {
            if (gameObject.scene.path == Underlab.Game.SaveManager.GameplayScene)
            {
                var saved = Underlab.Game.SaveManager.PendingLoad;
                if (saved != null && CanLoad(saved)) { LoadMapFromSave(saved); return; }
                if (Underlab.Game.SaveManager.PendingNewGame) { GenerateNewMap(); return; }
            }
            if (generateOnAwake) Generate();
        }

        [ContextMenu("Generate")]
        public void Generate() => Generate(config && config.seed != 0 ? config.seed : Environment.TickCount);

        public void GenerateNewMap() => Generate(Guid.NewGuid().GetHashCode());

        private int mapSeed;

        private void Generate(int seed)
        {
            if (config == null || tilemap == null)
            {
                Debug.LogError("[Terrain] Thiếu config hoặc tilemap", this);
                return;
            }

            mapSeed = seed;
            rng = new System.Random(seed);

            // +2 cột viền, +1 hàng đáy
            cells = new TerrainCell[config.width + 2, config.depth + 1];

            for (int ix = 0; ix < config.width + 2; ix++)
            for (int iy = 0; iy < config.depth + 1; iy++)
            {
                bool border = ix == 0 || ix == config.width + 1 || iy == config.depth;
                cells[ix, iy] = border ? Make(TileKind.Bedrock, 0) : BaseCell(iy);
                if (iy == 0) cells[ix, iy].reinforced = true;
            }

            PlaceOres();
            CarveCaves();
            PlaceHardRock();
            PlaceGas();
            ReinforceSurfaceBand(true);
            CarveBaseEntrance();
            PlaceIce(seed);
            PaintAll();
            PaintCave(seed);
            BuildEntranceFloors();

            Debug.Log($"[Terrain] Sinh map {config.width}x{config.depth}, seed {seed}");
        }

        internal bool CanLoad(Underlab.Game.GameSaveData data) =>
            config && tilemap && data.width == Width && data.depth == Depth;

        public void LoadMapFromSave(Underlab.Game.GameSaveData data)
        {
            if (!Underlab.Game.SaveManager.IsValid(data) || !CanLoad(data))
                throw new ArgumentException("Invalid terrain save", nameof(data));

            mapSeed = data.seed;
            cells = new TerrainCell[Width + 2, Depth + 1];
            foreach (var cell in data.terrain)
            {
                int row = -cell.y - 1;
                var tile = cell.tile;
                if (tile.kind == TileKind.Ore && !AllowsOre(cell.x, row))
                {
                    var ground = BaseCell(row);
                    ground.reinforced = tile.reinforced;
                    ground.hp = Mathf.Min(ground.maxHp, tile.hp);
                    tile = ground;
                }
                cells[cell.x - MinX + 1, row] = tile;
            }
            ReinforceSurfaceBand(false);
            PaintAll();
            PaintCave(mapSeed);
            BuildEntranceFloors();
        }

        internal void CaptureMap(Underlab.Game.GameSaveData data)
        {
            data.width = Width;
            data.depth = Depth;
            data.seed = mapSeed;
            data.terrain = new Underlab.Game.GameSaveData.Cell[cells.Length];
            int index = 0;
            for (int x = 0; x < cells.GetLength(0); x++)
            for (int y = 0; y < cells.GetLength(1); y++)
            {
                var position = ToCell(x, y);
                data.terrain[index++] = new Underlab.Game.GameSaveData.Cell
                    { x = position.x, y = position.y, tile = cells[x, y] };
            }
        }

        private void ReinforceSurfaceBand(bool newMap)
        {
            if (!config.carveBaseEntrance) return;
            int bottom = Mathf.Min(Depth, Mathf.Max(1, config.entranceChamberDepth)
                + Mathf.Max(1, config.entranceShaftDepth));
            for (int row = 0; row < bottom; row++)
            for (int x = 1; x <= Width; x++)
            {
                ref var cell = ref cells[x, row];
                // Map mới: lấp hang ngẫu nhiên trước khi khoét giếng. Save cũ giữ lối đã đào.
                if (!cell.IsSolid && !newMap) continue;
                cell = BaseCell(row);
                cell.reinforced = true;
            }
        }

        private void CarveBaseEntrance()
        {
            if (!config.carveBaseEntrance) return;
            int chamberWidth = Mathf.Max(2, config.entranceChamberWidth);
            int shaftWidth = Mathf.Clamp(config.entranceShaftWidth, 1, chamberWidth);
            int chamberDepth = Mathf.Max(1, config.entranceChamberDepth);
            int bottom = chamberDepth + Mathf.Max(1, config.entranceShaftDepth);
            // Cập nhật cả dữ liệu ô và Tilemap để collider/logic khoan đều thấy lối trống.
            for (int depth = 0; depth < Mathf.Min(bottom, config.depth); depth++)
            {
                int width = depth < chamberDepth ? chamberWidth : shaftWidth;
                int left = config.entranceCenterX - width / 2;
                for (int x = left; x < left + width; x++)
                    if (x >= MinX && x <= MaxX && ToIndex(new Vector3Int(x, -depth - 1, 0), out int ix, out int iy))
                        cells[ix, iy] = Make(TileKind.Empty, 0);
            }

            int chamberLeft = config.entranceCenterX - chamberWidth / 2;
            int shaftLeft = config.entranceCenterX - shaftWidth / 2;
            for (int row = 0; row < chamberDepth; row++)
            {
                Reinforce(chamberLeft - 1, row);
                Reinforce(chamberLeft + chamberWidth, row);
            }
            for (int x = chamberLeft; x < chamberLeft + chamberWidth; x++)
                if (x < shaftLeft || x >= shaftLeft + shaftWidth) Reinforce(x, chamberDepth);
        }

        private void Reinforce(int x, int row)
        {
            if (!ToIndex(new Vector3Int(x, -row - 1, 0), out int ix, out int iy)) return;
            if (!cells[ix, iy].IsSolid) cells[ix, iy] = BaseCell(row);
            cells[ix, iy].reinforced = true;
        }

        private void BuildEntranceFloors()
        {
            var floors = tilemap.transform.Find("BaseEntranceFloors");
            if (!config.carveBaseEntrance)
            {
                if (floors) floors.gameObject.SetActive(false);
                return;
            }
            if (!floors)
            {
                floors = new GameObject("BaseEntranceFloors").transform;
                floors.SetParent(tilemap.transform, false);
            }
            floors.gameObject.SetActive(true);
            float width = Mathf.Max(2, config.entranceChamberWidth);
            float opening = EntranceOpeningWidth;
            float ledge = (width - opening) * .5f;
            float thickness = Mathf.Max(.01f, config.entranceFloorThickness);
            for (int level = 0; level < 2; level++)
            for (int side = 0; side < 2; side++)
            {
                string name = $"Floor_{level}_{side}";
                var part = floors.Find(name);
                if (!part)
                {
                    part = new GameObject(name, typeof(BoxCollider2D)).transform;
                    part.SetParent(floors, false);
                }
                part.gameObject.layer = tilemap.gameObject.layer;
                float surfaceY = level == 0 ? config.entranceTopFloorY : -Mathf.Max(1, config.entranceChamberDepth);
                part.localPosition = new Vector3(config.entranceCenterX + (side == 0 ? -1 : 1) * (opening + ledge) * .5f,
                    surfaceY - thickness * .5f, 0);
                var collider = part.GetComponent<BoxCollider2D>();
                collider.enabled = ledge > 0;
                collider.size = new Vector2(Mathf.Max(.01f, ledge), thickness);
            }
        }

        // ---------------- API cho Drill / Player ----------------

        public Vector3Int WorldToCell(Vector3 world) => tilemap.WorldToCell(world);
        public Vector3 CellCenter(Vector3Int cell) => tilemap.GetCellCenterWorld(cell);

        public bool TryGetCell(Vector3Int cell, out TerrainCell data)
        {
            if (cells != null && ToIndex(cell, out int ix, out int iy))
            {
                data = cells[ix, iy];
                return true;
            }
            data = default;
            return false;
        }

        public bool IsSolid(Vector3Int cell) => TryGetCell(cell, out var c) && c.IsSolid;

        /// <summary>Gây damage vào ô. Trả về true nếu ô vỡ ở lần này.</summary>
        public bool Damage(Vector3Int cell, float amount)
        {
            if (!ToIndex(cell, out int ix, out int iy)) return false;
            ref var c = ref cells[ix, iy];
            if (!c.IsBreakable) return false;

            c.hp -= amount;
            if (c.hp > 0f) return false;

            var before = c;
            c = Make(TileKind.Empty, 0);
            tilemap.SetTile(cell, null);
            SetGoldSparkle(cell, false);
            RevealMinedCell(cell);
            OnCellDestroyed?.Invoke(cell, before);
            return true;
        }

        /// <summary>Tỉ lệ HP còn lại 0..1 (để chọn frame tile_crack).</summary>
        public float HpRatio(Vector3Int cell) =>
            TryGetCell(cell, out var c) && c.maxHp > 0 ? Mathf.Clamp01(c.hp / c.maxHp) : 1f;

        /// <summary>Độ sâu theo số ô của 1 vị trí (0 = trên mặt đất).</summary>
        /// (chân đứng ở y = -1 => đang ở hàng ô thứ 1 => độ sâu 1)
        public static int DepthOf(Vector3 world) => Mathf.Max(0, Mathf.CeilToInt(-world.y - 0.001f));

        // ---------------- Sinh map ----------------

        private TerrainCell BaseCell(int depthIndex)
        {
            if (depthIndex == 0) return Make(TileKind.Surface, config.surfaceHp, 1, config.layer1DrillLevel);
            if (depthIndex < config.layer2Depth) return Make(TileKind.Layer1, config.layer1Hp, 1, config.layer1DrillLevel);
            if (depthIndex < config.layer3Depth) return Make(TileKind.Layer2, config.layer2Hp, 2, config.layer2DrillLevel);
            return Make(TileKind.Layer3, config.layer3Hp, 3, config.layer3DrillLevel);
        }

        private static bool IsPlainRock(TerrainCell c) =>
            (c.kind == TileKind.Layer1 || c.kind == TileKind.Layer2 || c.kind == TileKind.Layer3) && !c.reinforced;

        /// <summary>Cụm đá cứng: giữ nguyên tầng (cấp khoan), chỉ nhân HP. Không đè lên quặng / hang.</summary>
        private void PlaceHardRock()
        {
            for (int iy = Mathf.Max(1, config.hardRockMinDepth); iy < config.depth; iy++)
            for (int ix = 1; ix <= config.width; ix++)
            {
                if (rng.NextDouble() >= config.hardRockChance) continue;
                int size = rng.Next(config.hardRockSizeMin, Mathf.Max(config.hardRockSizeMin, config.hardRockSizeMax) + 1);
                int x = ix, y = iy;
                for (int s = 0; s < size; s++)
                {
                    if (x >= 1 && x <= config.width && y >= config.hardRockMinDepth && y < config.depth)
                    {
                        ref var c = ref cells[x, y];
                        if (IsPlainRock(c) && !c.hardRock)
                        {
                            c.hardRock = true;
                            c.maxHp = Mathf.CeilToInt(c.maxHp * config.hardRockHpMultiplier);
                            c.hp = c.maxHp;
                        }
                    }
                    switch (rng.Next(4))
                    {
                        case 0: x++; break;
                        case 1: x--; break;
                        case 2: y++; break;
                        default: y--; break;
                    }
                }
            }
        }

        private void PlaceGas()
        {
            for (int iy = Mathf.Max(1, config.layer2Depth); iy < config.depth; iy++)
            for (int ix = 1; ix <= config.width; ix++)
            {
                if (rng.NextDouble() >= config.gasChance) continue;
                ref var c = ref cells[ix, iy];
                if (IsPlainRock(c) && !c.hardRock) c.gas = true;
            }
        }

        private bool AllowsOre(int worldX, int row)
        {
            if (row + 1 < config.minimumOreDepth) return false;
            if (!config.carveBaseEntrance) return true;
            int chamberDepth = Mathf.Max(1, config.entranceChamberDepth);
            int bottom = chamberDepth + Mathf.Max(1, config.entranceShaftDepth);
            if (row > bottom) return true;
            // Chừa một ô quanh hai vách, vai buồng và ngay dưới đáy giếng.
            int chamberWidth = Mathf.Max(2, config.entranceChamberWidth);
            int width = row <= chamberDepth ? chamberWidth : Mathf.Clamp(config.entranceShaftWidth, 1, chamberWidth);
            int left = config.entranceCenterX - width / 2;
            return worldX < left - 1 || worldX > left + width;
        }

        private void PlaceOres()
        {
            for (int r = 0; r < config.ores.Count; r++)
            {
                var rule = config.ores[r];
                if (rule.type == ResourceType.Ice || rule.type == ResourceType.Water) continue;
                int from = Mathf.Max(1, rule.minDepth);
                int to = Mathf.Min(config.depth - 1, rule.maxDepth);
                for (int iy = from; iy <= to; iy++)
                for (int ix = 1; ix <= config.width; ix++)
                {
                    if (rng.NextDouble() >= rule.veinChance) continue;
                    int size = rng.Next(rule.veinSizeMin, rule.veinSizeMax + 1);
                    int x = ix, y = iy;
                    for (int s = 0; s < size; s++)
                    {
                        if (x >= 1 && x <= config.width && y >= 1 && y < config.depth && AllowsOre(MinX + x - 1, y))
                        {
                            var ground = BaseCell(y);
                            int baseHp = ground.maxHp;
                            cells[x, y] = new TerrainCell
                            {
                                kind = TileKind.Ore,
                                ore = rule.type,
                                oreAmount = rule.dropAmount,
                                maxHp = baseHp + rule.extraHp,
                                hp = baseHp + rule.extraHp,
                                layer = ground.layer,
                                requiredDrillLevel = ground.requiredDrillLevel,
                            };
                        }
                        // đi ngẫu nhiên 4 hướng => mạch quặng liền nhau
                        switch (rng.Next(4))
                        {
                            case 0: x++; break;
                            case 1: x--; break;
                            case 2: y++; break;
                            default: y--; break;
                        }
                    }
                }
            }
        }

        private void PlaceIce(int seed)
        {
            var rule = config.ores.Find(entry => entry.type == ResourceType.Ice);
            if (rule == null || rule.veinChance <= 0f) return;

            // Luồng RNG riêng để giữ nguyên hang, quặng cũ và các tầng với cùng seed.
            var iceRandom = new System.Random(seed ^ 0x1CE);
            int firstRow = Mathf.Max(1, rule.minDepth - 1);
            int lastRow = Mathf.Min(config.depth - 1, rule.maxDepth - 1);
            int minSize = Mathf.Max(1, rule.veinSizeMin);
            int maxSize = Mathf.Max(minSize, rule.veinSizeMax);
            var cluster = new List<Vector2Int>();
            var frontier = new List<Vector2Int>();

            for (int y = firstRow; y <= lastRow; y++)
            for (int x = 1; x <= config.width; x++)
            {
                var start = new Vector2Int(x, y);
                if (!CanPlace(start) || iceRandom.NextDouble() >= rule.veinChance) continue;
                cluster.Clear();
                frontier.Clear();
                frontier.Add(start);
                int targetSize = iceRandom.Next(minSize, maxSize + 1);
                while (cluster.Count < targetSize && frontier.Count > 0)
                {
                    int index = iceRandom.Next(frontier.Count);
                    var point = frontier[index];
                    frontier.RemoveAt(index);
                    cluster.Add(point);
                    AddNeighbor(point + Vector2Int.left);
                    AddNeighbor(point + Vector2Int.right);
                    AddNeighbor(point + Vector2Int.up);
                    AddNeighbor(point + Vector2Int.down);
                }

                if (cluster.Count < minSize) continue;
                foreach (var point in cluster)
                {
                    ref var cell = ref cells[point.x, point.y];
                    cell.kind = TileKind.Ore;
                    cell.ore = ResourceType.Ice;
                    cell.oreAmount = rule.dropAmount;
                    cell.maxHp = Mathf.Max(1, cell.maxHp + rule.extraHp);
                    cell.hp = cell.maxHp;
                }
            }

            bool CanPlace(Vector2Int point)
            {
                if (point.x < 1 || point.x > config.width || point.y < firstRow || point.y > lastRow) return false;
                if (!AllowsOre(MinX + point.x - 1, point.y)) return false;
                var cell = cells[point.x, point.y];
                return IsPlainRock(cell) && !cell.hardRock && !cell.gas;
            }

            void AddNeighbor(Vector2Int point)
            {
                if (CanPlace(point) && !cluster.Contains(point) && !frontier.Contains(point))
                    frontier.Add(point);
            }
        }

        private void CarveCaves()
        {
            for (int iy = 4; iy < config.depth - 1; iy++)
            for (int ix = 2; ix < config.width; ix++)
            {
                if (rng.NextDouble() >= config.caveChance) continue;
                int size = rng.Next(2, config.caveSizeMax + 1);
                int x = ix, y = iy;
                for (int s = 0; s < size; s++)
                {
                    if (x >= 1 && x <= config.width && y >= 2 && y < config.depth && cells[x, y].kind != TileKind.Ore)
                        cells[x, y] = Make(TileKind.Empty, 0);
                    if (rng.Next(2) == 0) x += rng.Next(2) == 0 ? 1 : -1;
                    else y += rng.Next(2) == 0 ? 1 : -1;
                }
            }
        }

        private void PaintAll()
        {
            tilemap.ClearAllTiles();
            int w = config.width + 2, h = config.depth + 1;
            var positions = new Vector3Int[w * h];
            var tiles = new TileBase[w * h];
            int i = 0;
            for (int ix = 0; ix < w; ix++)
            for (int iy = 0; iy < h; iy++)
            {
                positions[i] = ToCell(ix, iy);
                tiles[i] = TileFor(cells[ix, iy], ix, iy);
                i++;
            }
            tilemap.SetTiles(positions, tiles);
        }

        private TileBase TileFor(TerrainCell c, int x, int y)
        {
            TileBase special = c.hardRock ? LayerTile(config.hardRockTiles, c.layer)
                : c.gas ? LayerTile(config.gasTiles, c.layer) : null;
            if (special) return special;
            switch (c.kind)
            {
                case TileKind.Surface: return config.surfaceTile;
                case TileKind.Layer1: return config.layer1Tile;
                case TileKind.Layer2: return config.layer2Tile;
                case TileKind.Layer3: return config.layer3Tile;
                case TileKind.Bedrock: return config.bedrockTile;
                case TileKind.Ore:
                    foreach (var r in config.ores)
                    {
                        if (r.type != c.ore) continue;
                        if (r.tileVariants != null && r.tileVariants.Length > 0)
                        {
                            var variant = r.tileVariants[(x * 31 + y * 17) % r.tileVariants.Length];
                            if (variant) return variant;
                        }
                        return r.tile;
                    }
                    return config.layer1Tile;
                default: return null;
            }
        }

        private static TileBase LayerTile(TileBase[] tiles, int layer) =>
            tiles != null && layer >= 1 && layer <= tiles.Length ? tiles[layer - 1] : null;

        private static TerrainCell Make(TileKind kind, int hp, int layer = 0, int requiredDrillLevel = 0) =>
            new TerrainCell { kind = kind, maxHp = hp, hp = hp, layer = layer, requiredDrillLevel = requiredDrillLevel };

        private Vector3Int ToCell(int ix, int iy) => new Vector3Int(ix - 1 + MinX, -iy - 1, 0);

        private bool ToIndex(Vector3Int cell, out int ix, out int iy)
        {
            ix = cell.x - MinX + 1;
            iy = -cell.y - 1;
            return cells != null && ix >= 0 && ix < cells.GetLength(0) && iy >= 0 && iy < cells.GetLength(1);
        }
    }
}
