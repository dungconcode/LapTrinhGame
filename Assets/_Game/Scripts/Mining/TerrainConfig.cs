using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using Underlab.Core;

namespace Underlab.Mining
{
    /// <summary>Cấu hình sinh địa hình. Chỉnh số trong Inspector, không sửa code.</summary>
    [CreateAssetMenu(menuName = "Underlab/Mining/Terrain Config", fileName = "TerrainConfig")]
    public class TerrainConfig : ScriptableObject
    {
        [Serializable]
        public class OreRule
        {
            public ResourceType type;
            public TileBase tile;
            public TileBase[] tileVariants = Array.Empty<TileBase>();
            public TileBase overlayTile;
            [Tooltip("Độ sâu (số ô) bắt đầu xuất hiện")] public int minDepth = 3;
            [Tooltip("Độ sâu (số ô) ngừng xuất hiện")] public int maxDepth = 999;
            [Tooltip("Xác suất 1 ô bắt đầu 1 mạch quặng")] [Range(0f, 0.2f)] public float veinChance = 0.02f;
            [Min(1)] public int veinSizeMin = 2;
            [Min(1)] public int veinSizeMax = 5;
            [Tooltip("Quặng đơn rải rác, cộng thêm ngoài mạch: tỷ lệ trên tổng số ô của tầng 1 / 2 / 3 (0.02 = 2%, 0 = không rải). Không phụ thuộc minDepth / maxDepth.")]
            public Vector3 scatterByLayer;
            [Tooltip("Độ sâu tối thiểu cho quặng rải rác, tính từ 1. Để 0 dùng giới hạn chung.")]
            [Min(0)] public int scatterMinDepth;
            [Tooltip("HP cộng thêm so với đất xung quanh")] public int extraHp = 1;
            [Tooltip("Số quặng rơi ra khi phá 1 ô")] [Min(1)] public int dropAmount = 1;
        }

        [Header("Kích thước (ô)")]
        [Min(8)] public int width = 40;
        [Min(10)] public int depth = 120;
        [Tooltip("0 = ngẫu nhiên mỗi lần chơi")] public int seed = 0;

        [Header("Lối vào base hai tầng (ô)")]
        public bool carveBaseEntrance = true;
        public int entranceCenterX;
        [Min(2)] public int entranceChamberWidth = 4;
        [Min(1)] public int entranceChamberDepth = 2;
        [Min(1)] public int entranceShaftWidth = 2;
        [Min(1)] public int entranceShaftDepth = 3;
        [Min(.6f)] public float entranceHatchWidth = 1.4f;
        [Min(.01f)] public float entranceFloorThickness = .125f;
        [Tooltip("Cao độ Y của mặt sàn tầng trên trong Base (khớp với DomeFrame khi hạ Base xuống).")]
        public float entranceTopFloorY = -0.31f;

        [Header("Tầng đất (độ sâu bắt đầu, tính bằng ô)")]
        public int layer2Depth = 30;
        public int layer3Depth = 70;

        [Header("HP mỗi ô (drill gây damage/giây)")]
        public int surfaceHp = 2;
        public int layer1Hp = 2;
        public int layer2Hp = 5;
        public int layer3Hp = 10;

        [Header("Độ cứng: cấp mũi khoan tối thiểu để đào được từng tầng")]
        [Min(0)] public int layer1DrillLevel = 0;
        [Min(0)] public int layer2DrillLevel = 1;
        [Min(0)] public int layer3DrillLevel = 2;

        [Header("Vùng đá cứng (nằm rải trong mọi tầng, đào lâu hơn đất cùng tầng)")]
        [Min(1)] public int hardRockMinDepth = 8;
        [Tooltip("Xác suất 1 ô bắt đầu 1 cụm đá cứng")] [Range(0f, 0.1f)] public float hardRockChance = 0.012f;
        [Min(1)] public int hardRockSizeMin = 4;
        [Min(1)] public int hardRockSizeMax = 9;
        [Tooltip("HP đá cứng = HP đất cùng tầng × hệ số này")] [Min(1f)] public float hardRockHpMultiplier = 3f;

        [Header("Túi khí độc (chỉ từ tầng Giữa = tầng 2 trở xuống)")]
        [Tooltip("Xác suất 1 ô đất là túi khí")] [Range(0f, 0.1f)] public float gasChance = 0.012f;

        [Header("Tile (kéo từ Assets/_Game/Art/_GeneratedTiles)")]
        public TileBase surfaceTile;
        public TileBase layer1Tile;
        public TileBase layer2Tile;
        public TileBase layer3Tile;
        public TileBase bedrockTile;
        [Tooltip("Đá không đào được theo lưới 3×3: trên, giữa, dưới; mỗi hàng từ trái sang phải.")]
        public TileBase[] unbreakableRockTiles = new TileBase[9];
        [Tooltip("Đá không phá được bổ sung theo thứ tự 10–47 trong bảng 47 mẫu. Thiếu hình sẽ dùng bộ 3×3.")]
        public TileBase[] unbreakableExtraTiles = new TileBase[38];
        [Tooltip("Viền nối sang đất đào được theo bảng 27 mẫu, lần lượt phía Nam, Bắc, Đông, Tây.")]
        public TileBase[] unbreakableTransitionTiles = new TileBase[27];
        [Tooltip("Đá cứng theo tầng 1-2-3. Trống = dùng tile đất cùng tầng")]
        public TileBase[] hardRockTiles = new TileBase[3];
        [Tooltip("Tile đá cứng khối bổ sung (xen kẽ tự động trong vùng đá cứng để dễ nhận biết vùng khó đào).")]
        public TileBase[] hardRockExtraTiles = Array.Empty<TileBase>();
        [Tooltip("Túi khí theo tầng 1-2-3 (tầng 1 không dùng). Trống = giấu hẳn, nhìn như đất thường")]
        public TileBase[] gasTiles = new TileBase[3];
        [Header("Viền hang")]
        [Tooltip("Chỉ số là tổng hướng mở: Bắc 1 / Đông 2 / Nam 4 / Tây 8.")]
        public TileBase[] caveEdges = new TileBase[16];
        public TileBase[] northEdgeVariants = Array.Empty<TileBase>();
        public TileBase northEdgeWithCorners;
        public TileBase innerCornerNorthWest;
        public TileBase innerCornerSouthWest;
        public TileBase fourInnerCorners;

        [Header("Quặng")]
        [Min(1), Tooltip("Độ sâu tối thiểu của từng ô quặng, tính hàng dưới mặt đất là 1.")]
        public int minimumOreDepth = 6;
        [Tooltip("Prefab Particle System lấp lánh hiển thị khi ô quặng Vàng lộ ra.")]
        public GameObject goldSparklePrefab;
        public List<OreRule> ores = new List<OreRule>();

        [Header("Hang trống ngẫu nhiên")]
        [Range(0f, 0.05f)] public float caveChance = 0.004f;
        [Min(1)] public int caveSizeMax = 6;

        [Serializable]
        public class CaveDecal
        {
            public string artId;
            public bool small;
            [Min(.01f)] public float scale = 1f;
            [Min(0f)] public float weight = 1f;
        }

        [Header("Trang trí nền hang")]
        public bool enableDecals = true;
        [Range(0f, 1f)] public float smallDecalDensity = .05f;
        [Range(0f, 1f)] public float largeDecalDensity = .04f;
        [Min(0f), Tooltip("Khoảng cách tối thiểu giữa mép hai hình, tính theo ô.")]
        public float decalSpacing = .5f;
        [Range(0f, 1f)] public float decalOpacity = 1f;
        public List<CaveDecal> caveDecals = new List<CaveDecal>();
    }
}
