using System.Collections.Generic;
using Underlab.Core;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Underlab.Mining
{
    public partial class TerrainGenerator
    {
        private static readonly Vector3Int[] CaveSides =
            { Vector3Int.up, Vector3Int.right, Vector3Int.down, Vector3Int.left };
        private const float CaveEdgeOverlap = 1f / 128f;

        private Tilemap caveVisuals, oreVisuals;
        private bool[,] revealedCave;
        private int caveArtSeed;
        private readonly Queue<Vector3Int> caveFrontier = new Queue<Vector3Int>();
        private readonly HashSet<Vector3Int> caveRepaint = new HashSet<Vector3Int>();
        private readonly Dictionary<Vector3Int, GameObject> goldSparkles = new Dictionary<Vector3Int, GameObject>();
        private Transform goldSparkleRoot;

        private void OnDestroy()
        {
            ClearAllGoldSparkles();
            ClearDecals();
        }

        private void PaintCave(int seed)
        {
            ClearAllGoldSparkles();
            ClearDecals();
            var terrainRenderer = tilemap.GetComponent<TilemapRenderer>();
            bool enabled = config.caveEdges != null && config.caveEdges.Length == 16 && config.caveEdges[0];
            if (!enabled)
            {
                if (revealedCave != null && terrainRenderer) terrainRenderer.enabled = true;
                if (caveVisuals) caveVisuals.ClearAllTiles();
                if (oreVisuals) oreVisuals.ClearAllTiles();
                revealedCave = null;
                return;
            }

            caveVisuals = GetVisualMap(caveVisuals, "Cave", terrainRenderer, 0);
            oreVisuals = GetVisualMap(oreVisuals, "Ore", terrainRenderer, 1);
            if (terrainRenderer) terrainRenderer.enabled = false;
            caveVisuals.ClearAllTiles();
            oreVisuals.ClearAllTiles();
            caveArtSeed = seed;
            revealedCave = new bool[cells.GetLength(0), cells.GetLength(1)];
            caveFrontier.Clear();
            caveRepaint.Clear();

            // Hang tạo sẵn vẫn tối cho đến khi có đường thông với cửa mỏ.
            for (int x = MinX; x <= MaxX; x++) EnqueueOpening(new Vector3Int(x, -1, 0));
            FloodOpenings(false);
            for (int x = 0; x < cells.GetLength(0); x++)
            for (int y = 0; y < cells.GetLength(1); y++)
                PaintCaveCell(ToCell(x, y));
            PaintDecals(seed);
        }

        private Tilemap GetVisualMap(Tilemap map, string suffix, TilemapRenderer source, int orderOffset)
        {
            var terrain = tilemap.transform;
            if (!map)
            {
                string name = $"{terrain.name} {suffix}";
                var sibling = terrain.parent ? terrain.parent.Find(name) : null;
                map = sibling ? sibling.GetComponent<Tilemap>() : null;
                if (!map)
                {
                    var layer = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
                    layer.transform.SetParent(terrain.parent, false);
                    map = layer.GetComponent<Tilemap>();
                }
            }

            map.transform.SetLocalPositionAndRotation(terrain.localPosition, terrain.localRotation);
            map.transform.localScale = terrain.localScale;
            map.gameObject.layer = tilemap.gameObject.layer;
            map.tileAnchor = tilemap.tileAnchor;
            var renderer = map.GetComponent<TilemapRenderer>();
            if (source)
            {
                renderer.sharedMaterial = source.sharedMaterial;
                renderer.sortingLayerID = source.sortingLayerID;
                renderer.sortingOrder = source.sortingOrder + orderOffset;
            }
            else renderer.sortingOrder = orderOffset;
            return map;
        }

        private bool IsOpenForArt(Vector3Int cell) =>
            (!config.carveBaseEntrance && cell.y >= 0) ||
            (ToIndex(cell, out int x, out int y) && revealedCave[x, y]);

        private void EnqueueOpening(Vector3Int cell)
        {
            if (!ToIndex(cell, out int x, out int y) || cells[x, y].IsSolid || revealedCave[x, y]) return;
            revealedCave[x, y] = true;
            caveFrontier.Enqueue(cell);
        }

        private void FloodOpenings(bool repaint)
        {
            while (caveFrontier.Count > 0)
            {
                var cell = caveFrontier.Dequeue();
                foreach (var side in CaveSides) EnqueueOpening(cell + side);
                if (!repaint) continue;
                // Cả ô chéo cần cập nhật vì chúng có thể vừa lộ một góc lõm.
                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    caveRepaint.Add(cell + new Vector3Int(dx, dy, 0));
            }
        }

        private void RevealMinedCell(Vector3Int cell)
        {
            if (revealedCave == null) return;
            foreach (var side in CaveSides)
                if (IsOpenForArt(cell + side))
                {
                    EnqueueOpening(cell);
                    break;
                }
            FloodOpenings(true);
            foreach (var position in caveRepaint) PaintCaveCell(position);
            caveRepaint.Clear();
        }

        private int SurfaceBandRows => config.carveBaseEntrance
            ? Mathf.Min(Depth, Mathf.Max(1, config.entranceChamberDepth) + Mathf.Max(1, config.entranceShaftDepth))
            : 0;

        private void PaintCaveCell(Vector3Int position)
        {
            if (!ToIndex(position, out int x, out int y)) return;
            var cell = cells[x, y];
            var unbreakable = cell.IsSolid && !cell.IsBreakable ? UnbreakableRockTile(position) : null;
            if (unbreakable)
            {
                SetArtTile(caveVisuals, position, unbreakable, Matrix4x4.identity);
                oreVisuals.SetTile(position, null);
                SetGoldSparkle(position, false);
                return;
            }

            if (revealedCave[x, y] || (config.carveBaseEntrance && y < SurfaceBandRows))
            {
                caveVisuals.SetTile(position, null);
                oreVisuals.SetTile(position, null);
                SetGoldSparkle(position, false);
                return;
            }

            int sides = 0, corners = 0;
            if (cell.IsSolid)
            {
                for (int i = 0; i < CaveSides.Length; i++)
                {
                    if (IsOpenForArt(position + CaveSides[i])) sides |= 1 << i;
                    if (IsOpenForArt(position + CaveSides[i] + CaveSides[(i + 1) % CaveSides.Length])) corners |= 1 << i;
                }
            }

            uint variation = CaveVariation(position);
            TileBase ground = config.caveEdges[sides];
            Matrix4x4 transform = Matrix4x4.identity;
            if (sides == 1 && (corners & 6) == 6 && config.northEdgeWithCorners)
                ground = config.northEdgeWithCorners;
            else if (sides == 1 && config.northEdgeVariants != null && config.northEdgeVariants.Length > 0)
            {
                var variant = config.northEdgeVariants[variation % (uint)config.northEdgeVariants.Length];
                if (variant) ground = variant;
            }
            else if (sides == 0 && corners == 15 && config.fourInnerCorners)
                ground = config.fourInnerCorners;
            else if (sides == 0 && corners != 0)
            {
                bool top = (corners & 9) != 0;
                bool west = (corners & (top ? 8 : 4)) != 0;
                TileBase corner = top ? config.innerCornerNorthWest : config.innerCornerSouthWest;
                if (corner)
                {
                    ground = corner;
                    if (!west) transform = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
                }
            }
            SetArtTile(caveVisuals, position, ground ? ground : config.caveEdges[0],
                CaveSeamTransform(position) * transform);

            TileBase ore = null;
            transform = Matrix4x4.identity;
            bool goldRevealed = false;
            if (cell.kind == TileKind.Ore && sides != 0)
            {
                if (cell.ore == ResourceType.Ice)
                    ore = TileFor(cell, x, y);
                else
                {
                    ore = config.ores.Find(rule => rule.type == cell.ore)?.overlayTile;
                    transform = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, 90f * (variation >> 8 & 3u)));
                    if (cell.ore == ResourceType.Gold) goldRevealed = true;
                }
            }
            SetArtTile(oreVisuals, position, ore, transform);
            SetGoldSparkle(position, goldRevealed);
        }

        // Thứ tự trong bảng 47 mẫu. Bit từ Bắc (1) theo chiều kim đồng hồ đến Tây Bắc (128).
        private static readonly int[] RockMasks =
        {
            28, 124, 112, 31, 255, 241, 7, 199, 193, // bộ 3×3 cũ
            0, 4, 68, 64, 16, 17, 1, 20, 80, 5, 65, 92, 116, 84, 71, 197, 69,
            29, 23, 21, 113, 209, 81, 127, 253, 223, 247, 125, 215, 95, 245,
            119, 221, 93, 117, 87, 213, 85
        };

        // Cùng thứ tự với bảng 27 mẫu nối. Duyệt từ đầu để ưu tiên Nam, Bắc, Đông, Tây.
        private static readonly int[] TransitionMasks =
        {
            112, 28, 241, 31, 16, 17, 92, 116, 84, // Nam
            193, 7, 241, 31, 1, 17,               // Bắc
            28, 124, 7, 199, 4, 68,               // Đông
            112, 124, 193, 199, 64, 68            // Tây
        };

        private TileBase UnbreakableRockTile(Vector3Int position)
        {
            bool north = !IsExcavatedOpening(position + Vector3Int.up);
            bool south = !IsExcavatedOpening(position + Vector3Int.down);
            bool east = !IsVisibleRockSide(position + Vector3Int.right);
            bool west = !IsVisibleRockSide(position + Vector3Int.left);

            // Chỉ xét góc lõm khi cả hai cạnh kề vẫn kín.
            int mask = (north ? 1 : 0) | (east ? 4 : 0) | (south ? 16 : 0) | (west ? 64 : 0);
            if (north && east && !IsExcavatedOpening(position + Vector3Int.up + Vector3Int.right)) mask |= 2;
            if (south && east && !IsExcavatedOpening(position + Vector3Int.down + Vector3Int.right)) mask |= 8;
            if (south && west && !IsExcavatedOpening(position + Vector3Int.down + Vector3Int.left)) mask |= 32;
            if (north && west && !IsExcavatedOpening(position + Vector3Int.up + Vector3Int.left)) mask |= 128;
            if (mask == 255) return config.caveEdges[0];

            var transitions = config.unbreakableTransitionTiles;
            for (int i = 0; transitions != null && i < transitions.Length && i < TransitionMasks.Length; i++)
            {
                if (TransitionMasks[i] != mask || !transitions[i]) continue;
                var side = i < 9 ? Vector3Int.down : i < 15 ? Vector3Int.up :
                    i < 21 ? Vector3Int.right : Vector3Int.left;
                if (TryGetCell(position + side, out var neighbor) && neighbor.IsBreakable)
                    return transitions[i];
            }

            var tiles = config.unbreakableRockTiles;
            int index = System.Array.IndexOf(RockMasks, mask);
            var tile = index < 9 ? RockAt(tiles, index) : RockAt(config.unbreakableExtraTiles, index - 9);
            if (tile) return tile;

            // Thiếu mẫu mới thì giữ cách chọn 3×3 cũ, ưu tiên mặt trên và bên trái.
            int row = !north ? 0 : !south ? 2 : 1;
            int column = !west ? 0 : !east ? 2 : 1;
            var fallback = RockAt(tiles, row * 3 + column);
            return row == 1 && column == 1 || !fallback ? config.caveEdges[0] : fallback;
        }

        private static TileBase RockAt(TileBase[] tiles, int index) =>
            tiles != null && index >= 0 && index < tiles.Length ? tiles[index] : null;

        private bool IsVisibleRockSide(Vector3Int position)
        {
            if (IsExcavatedOpening(position)) return true;
            int depth = -position.y;
            int minDepth = HasElevatedDeck ? 1 : Mathf.Max(2, config.entranceChamberDepth);
            if (depth < minDepth || depth > SurfaceBandRows ||
                !TryGetCell(position, out var cell) || cell.IsSolid) return false;

            int shaftWidth = ShaftWidth;
            int shaftLeft = ShaftLeft;
            return position.x >= shaftLeft && position.x < shaftLeft + shaftWidth;
        }

        private bool IsExcavatedOpening(Vector3Int position) =>
            ToIndex(position, out int x, out int y) && revealedCave[x, y] && cells[x, y].excavated;

        private void SetGoldSparkle(Vector3Int position, bool visible)
        {
            if (!visible)
            {
                if (goldSparkles.TryGetValue(position, out var existing))
                {
                    goldSparkles.Remove(position);
                    if (existing) Destroy(existing);
                }
                return;
            }

            if (goldSparkles.ContainsKey(position)) return;
            if (!config || !config.goldSparklePrefab) return;

            if (!goldSparkleRoot)
            {
                var parent = tilemap ? tilemap.transform.parent : transform;
                var found = parent ? parent.Find("GoldSparkles") : null;
                if (found) goldSparkleRoot = found;
                else
                {
                    var container = new GameObject("GoldSparkles");
                    container.transform.SetParent(parent, false);
                    goldSparkleRoot = container.transform;
                }
            }

            var vfx = Instantiate(config.goldSparklePrefab, tilemap.GetCellCenterWorld(position), Quaternion.identity, goldSparkleRoot);
            vfx.name = $"GoldSparkle_{position.x}_{position.y}";
            var oreRenderer = oreVisuals ? oreVisuals.GetComponent<TilemapRenderer>() : tilemap.GetComponent<TilemapRenderer>();
            if (oreRenderer)
            {
                foreach (var psr in vfx.GetComponentsInChildren<ParticleSystemRenderer>(true))
                {
                    psr.sortingLayerID = oreRenderer.sortingLayerID;
                    psr.sortingOrder = oreRenderer.sortingOrder + 1;
                }
            }
            goldSparkles[position] = vfx;
        }

        private void ClearAllGoldSparkles()
        {
            foreach (var kv in goldSparkles)
                if (kv.Value) Destroy(kv.Value);
            goldSparkles.Clear();
        }

        private Matrix4x4 CaveSeamTransform(Vector3Int position)
        {
            // Lấn một texel vào các ô liền kề còn bị che để nền không lọt qua khe render.
            float left = EdgeOverlap(position + Vector3Int.left);
            float right = EdgeOverlap(position + Vector3Int.right);
            float bottom = EdgeOverlap(position + Vector3Int.down);
            float top = EdgeOverlap(position + Vector3Int.up);
            return Matrix4x4.TRS(new Vector3((right - left) * .5f, (top - bottom) * .5f, 0f),
                Quaternion.identity, new Vector3(1f + left + right, 1f + bottom + top, 1f));
        }

        private float EdgeOverlap(Vector3Int neighbor) =>
            ToIndex(neighbor, out int x, out int y) && !revealedCave[x, y] ? CaveEdgeOverlap : 0f;

        private uint CaveVariation(Vector3Int cell)
        {
            // Biến thể giữ nguyên theo seed và tọa độ để không đổi hình khi cập nhật ô hàng xóm.
            unchecked
            {
                uint hash = (uint)(caveArtSeed ^ cell.x * 73856093 ^ cell.y * 19349663);
                hash = (hash ^ (hash >> 16)) * 0x7feb352d;
                return hash ^ (hash >> 15);
            }
        }

        private static void SetArtTile(Tilemap map, Vector3Int position, TileBase tile, Matrix4x4 transform)
        {
            map.SetTile(position, tile);
            if (!tile) return;
            map.RemoveTileFlags(position, TileFlags.LockTransform);
            map.SetTransformMatrix(position, transform);
        }
    }
}
