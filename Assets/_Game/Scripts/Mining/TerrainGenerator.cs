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
        public bool excavated;         // ô trống do người chơi đào hoặc phá bằng bom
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
        [Tooltip("X là chiều rộng sàn trên, Y là cao độ sàn theo Tilemap. X = 0 dùng TerrainConfig.")]
        [SerializeField] private Vector2 entranceDeck;
        [Tooltip("Chiều rộng cửa sập. Giá trị 0 dùng TerrainConfig.")]
        [SerializeField, Min(0f)] private float entranceHatchSpan;
        [Tooltip("Độ lệch X của tâm cửa sập tầng trên so với tâm giếng.")]
        [SerializeField] private float entranceHatchOffsetX;
        [Tooltip("Cao độ Y sàn tầng dưới trong Base (theo Tilemap, chỉ dùng khi entranceDeck.x > 0).")]
        [SerializeField, Min(0.05f)] private float entranceLowerFloorY = 0.55f;
        [Tooltip("Chiều rộng khoang tầng dưới trong Base (chỉ dùng khi entranceDeck.x > 0).")]
        [SerializeField, Min(2f)] private float entranceLowerWidth = 7.8f;

        /// <summary>Phát khi 1 ô bị phá (cell, dữ liệu trước khi phá).</summary>
        public event Action<Vector3Int, TerrainCell> OnCellDestroyed;

        public TerrainConfig Config => config;
        public Tilemap Tilemap => tilemap;
        public int Width => config.width;
        public int Depth => config.depth;
        public int MinX => -config.width / 2;
        public int MaxX => MinX + config.width - 1;
        internal bool HasElevatedDeck => entranceDeck.x > 0f;
        internal int ShaftWidth => Mathf.Clamp(config.entranceShaftWidth, 1,
            HasElevatedDeck ? Mathf.Max(1, config.width) : Mathf.Max(2, config.entranceChamberWidth));
        internal int ShaftLeft => config.entranceCenterX - ShaftWidth / 2;
        internal float EntranceCenterX => ShaftLeft + ShaftWidth * .5f;
        internal float EntranceOpeningWidth => HasElevatedDeck
            ? (entranceHatchSpan > 0f ? entranceHatchSpan : config.entranceHatchWidth)
            : Mathf.Min(config.entranceShaftWidth, Mathf.Max(2, config.entranceChamberWidth),
                entranceHatchSpan > 0f ? entranceHatchSpan : config.entranceHatchWidth);
        internal float EntranceDeckY => HasElevatedDeck ? entranceDeck.y : config.entranceTopFloorY;
        public float SurfaceY => tilemap.CellToWorld(Vector3Int.zero).y;

        /// <summary>Khung thế giới của map (kể cả viền bedrock).</summary>
        public Bounds WorldBounds
        {
            get
            {
                var min = tilemap.CellToWorld(new Vector3Int(MinX - 1, -config.depth - 1, 0));
                var max = tilemap.CellToWorld(new Vector3Int(MaxX + 2, 0, 0));
                var b = new Bounds();
                b.SetMinMax(min, max);
                return b;
            }
        }

        private TerrainCell[,] cells; // [x - MinX + 1, -y - 1 + 0] với viền
        private System.Random rng;

        private void Awake()
        {
            if (Underlab.Game.SaveManager.IsGameplayScene(gameObject.scene.path))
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
            PlaceScatteredOres(seed);
            PaintAll();
            PaintCave(seed);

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
            ReinforceEntranceShoulders();
            PaintAll();
            PaintCave(mapSeed);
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
            int chamberDepth = Mathf.Max(1, config.entranceChamberDepth);
            int bottom = chamberDepth + Mathf.Max(1, config.entranceShaftDepth);
            int shaftWidth = ShaftWidth;
            int shaftLeft = ShaftLeft;

            if (HasElevatedDeck)
            {
                // Base hai tầng nằm phía trên Tilemap: khoét thẳng giếng xuống đúng bề rộng shaftWidth (1 ô).
                for (int depth = 0; depth < Mathf.Min(bottom, config.depth); depth++)
                {
                    for (int x = shaftLeft; x < shaftLeft + shaftWidth; x++)
                        if (x >= MinX && x <= MaxX && ToIndex(new Vector3Int(x, -depth - 1, 0), out int ix, out int iy))
                            cells[ix, iy] = Make(TileKind.Empty, 0);
                    Reinforce(shaftLeft - 1, depth);
                    Reinforce(shaftLeft + shaftWidth, depth);
                }
                return;
            }

            int chamberWidth = Mathf.Max(2, config.entranceChamberWidth);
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
            for (int row = 0; row < chamberDepth; row++)
            {
                Reinforce(chamberLeft - 1, row);
                Reinforce(chamberLeft + chamberWidth, row);
            }
            for (int x = chamberLeft; x < chamberLeft + chamberWidth; x++)
                if (x < shaftLeft || x >= shaftLeft + shaftWidth) Reinforce(x, chamberDepth);
            ReinforceEntranceShoulders();
        }

        private void ReinforceEntranceShoulders()
        {
            if (!config.carveBaseEntrance || HasElevatedDeck || config.entranceChamberDepth < 2) return;
            int chamberWidth = Mathf.Max(2, config.entranceChamberWidth);
            int shaftWidth = ShaftWidth;
            int chamberLeft = config.entranceCenterX - chamberWidth / 2;
            int shaftLeft = ShaftLeft;
            int row = config.entranceChamberDepth - 1;
            if (shaftLeft > chamberLeft) Reinforce(shaftLeft - 1, row);
            if (shaftLeft + shaftWidth < chamberLeft + chamberWidth) Reinforce(shaftLeft + shaftWidth, row);
        }

        private void Reinforce(int x, int row)
        {
            if (!ToIndex(new Vector3Int(x, -row - 1, 0), out int ix, out int iy)) return;
            if (!cells[ix, iy].IsSolid) cells[ix, iy] = BaseCell(row);
            cells[ix, iy].reinforced = true;
        }

#if UNITY_EDITOR
        public void AuthorEntranceFloors(Transform baseRoot)
        {
            if (Application.isPlaying || !config.carveBaseEntrance || baseRoot.Find("BaseEntranceFloors")) return;
            var floors = new GameObject("BaseEntranceFloors").transform;
            // Giữ nguyên hệ tọa độ Tilemap khi chuyển các box vào Hierarchy của Base.
            floors.SetParent(tilemap.transform, false);
            floors.SetParent(baseRoot, true);
            float centerX = EntranceCenterX;
            float thickness = Mathf.Max(.01f, config.entranceFloorThickness);

            if (HasElevatedDeck)
            {
                float deckWidth = entranceDeck.x;
                float lowerWidth = Mathf.Clamp(entranceLowerWidth, ShaftWidth + .5f, deckWidth);
                float upperOpening = EntranceOpeningWidth;
                float lowerOpening = ShaftWidth;
                float upperY = EntranceDeckY;
                float lowerY = Mathf.Clamp(entranceLowerFloorY, thickness, upperY - thickness);
                float wallHeight = Mathf.Max(.01f, upperY - thickness);

                float deckLeft = centerX - deckWidth * .5f;
                float deckRight = centerX + deckWidth * .5f;
                float hatchCenterX = centerX + entranceHatchOffsetX;
                float openLeft = hatchCenterX - upperOpening * .5f;
                float openRight = hatchCenterX + upperOpening * .5f;

                for (int side = 0; side < 2; side++)
                {
                    float direction = side == 0 ? -1f : 1f;
                    // Sàn tầng trên (ngang cửa sập DomeHatch) chạm tới kính vòm và khớp đúng mép cửa sập.
                    float ledgeLeft = side == 0 ? deckLeft : openRight;
                    float ledgeRight = side == 0 ? openLeft : deckRight;
                    float upperLedge = Mathf.Max(0f, ledgeRight - ledgeLeft);
                    SetEntranceCollider(floors, $"Floor_0_{side}",
                        new Vector2((ledgeLeft + ledgeRight) * .5f, upperY - thickness * .5f),
                        new Vector2(upperLedge, thickness));

                    // Hai vách bên của khoang tầng dưới, dừng dưới mặt sàn trên để không cản bước ở tầng trên.
                    float wallX = centerX + direction * (lowerWidth - thickness) * .5f;
                    SetEntranceCollider(floors, $"Wall_{side}",
                        new Vector2(wallX, wallHeight * .5f),
                        new Vector2(thickness, wallHeight));

                    // Sàn tầng dưới lấp kín phần đáy vỏ base xuống tới mép Tilemap, chừa đúng lối giếng 1 ô.
                    float lowerLedge = Mathf.Max(0f, (lowerWidth - lowerOpening) * .5f);
                    SetEntranceCollider(floors, $"Floor_1_{side}",
                        new Vector2(centerX + direction * (lowerOpening + lowerLedge) * .5f, lowerY * .5f),
                        new Vector2(lowerLedge, lowerY));
                }
                return;
            }

            float chamberWidth = Mathf.Max(2, config.entranceChamberWidth);
            float opening = EntranceOpeningWidth;
            for (int level = 0; level < 2; level++)
            for (int side = 0; side < 2; side++)
            {
                float ledge = (chamberWidth - opening) * .5f;
                float direction = side == 0 ? -1f : 1f;
                float surfaceY = level == 0 ? EntranceDeckY : -Mathf.Max(1, config.entranceChamberDepth);
                var position = new Vector2(centerX + direction * (opening + ledge) * .5f,
                    surfaceY - thickness * .5f);
                SetEntranceCollider(floors, $"Floor_{level}_{side}", position, new Vector2(ledge, thickness));
            }
        }

        private void SetEntranceCollider(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var part = parent.Find(name);
            if (!part)
            {
                part = new GameObject(name, typeof(BoxCollider2D)).transform;
                part.SetParent(parent, false);
            }
            part.gameObject.layer = tilemap.gameObject.layer;
            part.localPosition = position;
            var collider = part.GetComponent<BoxCollider2D>();
            collider.enabled = size.x > 0f && size.y > 0f;
            collider.size = Vector2.Max(size, Vector2.one * .01f);
        }
#endif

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
            c.excavated = true;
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
        public int DepthAt(Vector3 world) => Mathf.Max(0, Mathf.CeilToInt(
            -tilemap.transform.InverseTransformPoint(world).y - .001f));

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
            if (HasElevatedDeck)
                return worldX < ShaftLeft - 1 || worldX > ShaftLeft + ShaftWidth;
            int chamberWidth = Mathf.Max(2, config.entranceChamberWidth);
            int width = row <= chamberDepth ? chamberWidth : ShaftWidth;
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
                        if (x >= 1 && x <= config.width && y >= from && y <= to && AllowsOre(MinX + x - 1, y))
                            cells[x, y] = OreCell(rule, y);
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

        private TerrainCell OreCell(TerrainConfig.OreRule rule, int row)
        {
            var ground = BaseCell(row);
            int hp = Mathf.Max(1, ground.maxHp + rule.extraHp);
            return new TerrainCell
            {
                kind = TileKind.Ore,
                ore = rule.type,
                oreAmount = rule.dropAmount,
                maxHp = hp,
                hp = hp,
                layer = ground.layer,
                requiredDrillLevel = ground.requiredDrillLevel,
            };
        }

        private const int ScatterSamples = 24; // số ô bốc thử cho mỗi viên quặng đơn
        private const int ScatterRadius = 4;   // xa quặng hơn bán kính này thì coi như trống hẳn

        /// <summary>
        /// Rải quặng đơn vào các khoảng trống giữa những mạch. Mỗi viên bốc thử vài ô ngẫu nhiên
        /// rồi chọn ô xa quặng gần nhất, nên quặng phủ đều mà không thành lưới và ít khi dính vào mạch.
        /// </summary>
        private void PlaceScatteredOres(int seed)
        {
            // Luồng RNG riêng để mạch quặng, hang và đá cứng giữ nguyên với cùng seed.
            var random = new System.Random(seed ^ 0x5CA77E2);
            var free = new List<Vector2Int>();
            var queue = new List<TerrainConfig.OreRule>();

            for (int layer = 1; layer <= 3; layer++)
            {
                free.Clear();
                queue.Clear();
                int layerCells = 0;
                for (int y = 0; y < config.depth; y++)
                {
                    if (BaseCell(y).layer != layer) continue;
                    layerCells += config.width;
                    for (int x = 1; x <= config.width; x++)
                    {
                        var cell = cells[x, y];
                        if (IsPlainRock(cell) && !cell.hardRock && !cell.gas && AllowsOre(MinX + x - 1, y))
                            free.Add(new Vector2Int(x, y));
                    }
                }

                foreach (var rule in config.ores)
                {
                    if (rule.type == ResourceType.Water) continue;
                    int count = Mathf.RoundToInt(layerCells * rule.scatterByLayer[layer - 1]);
                    for (int i = 0; i < count; i++) queue.Add(rule);
                }

                // Bốc loại quặng ngẫu nhiên để các loại trộn đều, không loại nào giành hết chỗ trống.
                while (queue.Count > 0 && free.Count > 0)
                {
                    int pick = random.Next(queue.Count);
                    var rule = queue[pick];
                    queue[pick] = queue[queue.Count - 1];
                    queue.RemoveAt(queue.Count - 1);

                    int best = -1, bestDistance = -1;
                    for (int i = 0; i < ScatterSamples; i++)
                    {
                        int index = random.Next(free.Count);
                        if (free[index].y + 1 < rule.scatterMinDepth) continue;
                        int distance = OreDistanceSqr(free[index]);
                        if (distance <= bestDistance) continue;
                        best = index;
                        bestDistance = distance;
                    }

                    // Nếu các ô thử đều quá nông, tìm ô hợp lệ để giữ đủ số quặng.
                    for (int i = 0; best < 0 && i < free.Count; i++)
                        if (free[i].y + 1 >= rule.scatterMinDepth) best = i;
                    if (best < 0) continue;
                    var spot = free[best];
                    free[best] = free[free.Count - 1];
                    free.RemoveAt(free.Count - 1);
                    cells[spot.x, spot.y] = OreCell(rule, spot.y);
                }
            }
        }

        /// <summary>Bình phương khoảng cách tới ô quặng gần nhất trong ScatterRadius.</summary>
        private int OreDistanceSqr(Vector2Int point)
        {
            int nearest = int.MaxValue;
            for (int dx = -ScatterRadius; dx <= ScatterRadius; dx++)
            for (int dy = -ScatterRadius; dy <= ScatterRadius; dy++)
            {
                int x = point.x + dx, y = point.y + dy;
                if (x < 1 || x > config.width || y < 0 || y >= config.depth) continue;
                if (cells[x, y].kind == TileKind.Ore) nearest = Mathf.Min(nearest, dx * dx + dy * dy);
            }
            return nearest;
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
            TileBase special = c.hardRock ? HardRockTileFor(c.layer, x, y)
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

        /// <summary>Trộn tile đá cứng của tầng với các tile đá khối bổ sung để vùng khó đào nổi khối rõ ràng.</summary>
        private TileBase HardRockTileFor(int layer, int x, int y)
        {
            TileBase primary = LayerTile(config.hardRockTiles, layer);
            var extras = config.hardRockExtraTiles;
            if (extras == null || extras.Length == 0) return primary;

            int hash = Mathf.Abs(x * 31 + y * 17);
            if (hash % 3 == 0 && primary) return primary;
            if (layer <= 1) return extras[0] ? extras[0] : primary;
            if (layer >= 3) return extras[extras.Length - 1] ? extras[extras.Length - 1] : primary;
            var picked = extras[hash % extras.Length];
            return picked ? picked : primary;
        }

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
