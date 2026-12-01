using Underlab.Art;
using Underlab.Core;

namespace Underlab.Mining
{
    /// <summary>Vật liệu của ô đất — quyết định kiểu nứt, kiểu vỡ và âm thanh.</summary>
    public enum RockMaterial { Dirt, Stone, Crystal, Hard, Ice }

    /// <summary>
    /// Vật liệu -> art id. Thiếu hình riêng thì tự dùng hình chung (tile_crack / fx_block_break),
    /// nên hình mới chỉ cần thêm vào manifest là game dùng ngay.
    /// </summary>
    public static class RockArt
    {
        public static RockMaterial MaterialOf(TerrainCell c)
        {
            if (c.kind == TileKind.Ore && c.ore == ResourceType.Ice) return RockMaterial.Ice;
            if (c.hardRock) return RockMaterial.Hard;
            if (c.layer >= 3) return RockMaterial.Crystal;
            return c.layer == 2 ? RockMaterial.Stone : RockMaterial.Dirt;
        }

        public static string Crack(RockMaterial m)
        {
            switch (m)
            {
                case RockMaterial.Stone: return Or("tile_crack_stone", "tile_crack");
                case RockMaterial.Crystal:
                case RockMaterial.Ice: return Or("tile_crack_crystal", "tile_crack");
                case RockMaterial.Hard: return Or("tile_crack_hard", "tile_crack");
                default: return "tile_crack";
            }
        }

        public static string Break(RockMaterial m)
        {
            switch (m)
            {
                case RockMaterial.Stone: return Or("fx_break_stone", "fx_block_break");
                case RockMaterial.Crystal: return Or("fx_break_crystal", "fx_block_break");
                case RockMaterial.Hard: return Or("fx_break_hard", "fx_block_break");
                case RockMaterial.Ice: return AnimationOr("VFX_Ice_Break", 6, "fx_block_break");
                default: return "fx_block_break";
            }
        }

        public static string MiningSpark(TerrainCell cell) => cell.kind == TileKind.Ore && cell.ore == ResourceType.Ice
            ? AnimationOr("VFX_Ice_MiningParticles", 6, "fx_drill_spark") : "fx_drill_spark";

        public static string IceMelt => AnimationOr("Anim_Ice_Melting", 8, null);

        public static string Denied => Or("fx_drill_denied", "fx_drill_spark");

        public static string Or(string id, string fallback) => ArtDatabase.Get(id) != null ? id : fallback;

        private static string AnimationOr(string id, int frames, string fallback) =>
            ArtDatabase.Get(id)?.frames?.Length == frames ? id : fallback;
    }
}
