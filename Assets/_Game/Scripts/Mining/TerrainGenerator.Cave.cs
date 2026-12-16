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

        private void OnDestroy() => ClearAllGoldSparkles();

        private void PaintCave(int seed)
        {
            ClearAllGoldSparkles();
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

            if (sides == 0 && IsShaftFloorCorner(position)) corners = 0;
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

        private TileBase UnbreakableRockTile(Vector3Int position)
        {
            var tiles = config.unbreakableRockTiles;
            if (tiles == null || tiles.Length != 9) return null;

            // Vách trong của giếng hiện sẵn. Các mặt khác chỉ lộ khi đào ô bên cạnh.
            int row = IsExcavatedOpening(position + Vector3Int.up) ? 0 :
                IsExcavatedOpening(position + Vector3Int.down) ? 2 : 1;
            int column = IsVisibleRockSide(position + Vector3Int.left) ? 0 :
                IsVisibleRockSide(position + Vector3Int.right) ? 2 : 1;
            return row == 1 && column == 1 ? config.caveEdges[0] : tiles[row * 3 + column];
        }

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

        private bool IsShaftFloorCorner(Vector3Int position)
        {
            // Hai ô chéo chân giếng chỉ lộ khi có một ô chung cạnh mở ra.
            if (SurfaceBandRows == 0 || position.y != -SurfaceBandRows - 1) return false;
            int shaftWidth = ShaftWidth;
            int shaftLeft = ShaftLeft;
            return position.x == shaftLeft - 1 || position.x == shaftLeft + shaftWidth;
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
