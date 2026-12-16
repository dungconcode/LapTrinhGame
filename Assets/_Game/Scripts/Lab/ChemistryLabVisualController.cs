using System;
using System.Collections.Generic;
using Underlab.Art;
using Underlab.Core;
using UnityEngine;

namespace Underlab.Lab
{
    /// <summary>
    /// Quản lý phản hồi hình ảnh Trạm trộn qua ArtDatabase (bộ vẽ tay Dome Keeper).
    /// Ánh xạ tự động các key trong ChemistryLabRecipes.asset sang art id mới (icon_*, lab_*).
    /// KHÔNG chứa logic công thức, nhiệt độ hay trừ tài nguyên.
    /// </summary>
    public class ChemistryLabVisualController : MonoBehaviour
    {
        [Serializable]
        public class NamedSprite
        {
            public string key;
            public Sprite sprite;
        }

        [Serializable]
        public class NamedAnim
        {
            public string key;
            public Sprite[] frames;
        }

        [SerializeField] private LabReactorVisual reactorVisual;
        [SerializeField] private NamedSprite[] singleSprites = Array.Empty<NamedSprite>();
        [SerializeField] private NamedAnim[] animations = Array.Empty<NamedAnim>();

        private static readonly Dictionary<string, string> SpriteAliases = new(StringComparer.OrdinalIgnoreCase)
        {
            { "Ammo_Normal", "icon_ammo_normal" },
            { "Ammo_Acid", "icon_ammo_acid" },
            { "Ammo_Fire", "icon_ammo_fire" },
            { "Ammo_Ice", "icon_ammo_ice" },
            { "Resource_Sulfur", "icon_ore_sulfur" },
            { "Resource_Magnesium", "icon_ore_mg" },
            { "Resource_KCl", "icon_ore_kcl" },
            { "Resource_Water", "Icon_Water" },
            { "Resource_Oxygen", "icon_oxygen" },
            { "Resource_Catalyst", "lab_catalyst_crystal" },
            { "Container_Sulfur", "lab_jar_sulfur" },
            { "Container_Magnesium", "lab_jar_mg" },
            { "Container_KCl", "lab_jar_kcl" },
            { "Container_Oxygen", "lab_jar_oxygen" },
            { "Container_Water", "lab_jar_water" },
            { "Container_Catalyst", "lab_jar_catalyst" },
            { "Product_SO2", "lab_prod_so2" },
            { "Product_SO3", "lab_prod_so3" },
            { "Product_H2SO4", "lab_prod_h2so4" },
            { "Product_MgO", "lab_prod_mgo" },
            { "Product_Heat", "lab_prod_heat" },
            { "Product_ColdSolution", "lab_prod_cold" },
            { "ColdBar_Gradient", "lab_cold_gradient" },
        };

        private static readonly Dictionary<string, string> AnimAliases = new(StringComparer.OrdinalIgnoreCase)
        {
            { "Anim_Acid_Bubbling", "lab_anim_acid_bubbling_6f" },
            { "Anim_Acid_Vapor", "lab_anim_acid_vapor_6f" },
            { "Anim_Fire_Reaction", "lab_anim_fire_reaction_6f" },
            { "Anim_Fire_Sparks", "lab_anim_fire_sparks_4f" },
            { "Anim_Ice_Reaction", "lab_anim_ice_reaction_6f" },
            { "Anim_Ice_Frost", "lab_anim_ice_frost_4f" },
            { "Anim_Overheat_Smoke", "lab_anim_overheat_smoke_6f" },
            { "Anim_Catalyst_Glow", "lab_anim_catalyst_glow_4f" },
            { "Anim_Heater_Glow", "lab_anim_heater_glow_4f" },
            { "Anim_Cooler_Fan", "lab_anim_cooler_fan_4f" },
            { "Anim_Reaction_Success", "lab_anim_success_6f" },
            { "Anim_Reaction_Failed", "lab_anim_failed_6f" },
        };

        private Dictionary<string, Sprite> spriteMap;
        private Dictionary<string, Sprite[]> animMap;

        private void EnsureMaps()
        {
            if (spriteMap == null)
            {
                spriteMap = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in singleSprites)
                    if (!string.IsNullOrEmpty(entry.key) && entry.sprite)
                        spriteMap[entry.key] = entry.sprite;
            }
            if (animMap == null)
            {
                animMap = new Dictionary<string, Sprite[]>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in animations)
                {
                    if (!string.IsNullOrEmpty(entry.key) && entry.frames != null && entry.frames.Length > 0)
                        animMap[entry.key] = entry.frames;
                }
            }
        }

        public Sprite GetSprite(string key)
        {
            EnsureMaps();
            if (string.IsNullOrEmpty(key)) return null;
            // Ưu tiên bộ hình vẽ tay mới qua ArtDatabase
            if (SpriteAliases.TryGetValue(key, out var mapped))
            {
                var s = ArtDatabase.GetSprite(mapped);
                if (s != null) return s;
            }
            var direct = ArtDatabase.GetSprite(key);
            if (direct != null) return direct;
            return spriteMap.TryGetValue(key, out var spr) ? spr : null;
        }

        public Sprite[] GetAnim(string key)
        {
            EnsureMaps();
            if (string.IsNullOrEmpty(key)) return null;
            if (AnimAliases.TryGetValue(key, out var mapped))
            {
                var entry = ArtDatabase.Get(mapped);
                if (entry?.frames?.Length > 0) return entry.frames;
            }
            var direct = ArtDatabase.Get(key);
            if (direct?.frames?.Length > 0) return direct.frames;
            return animMap.TryGetValue(key, out var fr) ? fr : null;
        }

        public void SetLibrary(NamedSprite[] sprites, NamedAnim[] anims, LabReactorVisual reactor)
        {
            singleSprites = sprites ?? Array.Empty<NamedSprite>();
            animations = anims ?? Array.Empty<NamedAnim>();
            reactorVisual = reactor;
            spriteMap = null;
            animMap = null;
        }

        /// <summary>Đồng bộ toàn bộ hình ảnh bình phản ứng tách lớp theo trạng thái từ Backend.</summary>
        public void ApplyVisualState(
            ReactionState state,
            ChemistryLabRecipeConfig.AmmoRecipeData recipe,
            ReactionTempState tempState,
            bool hasIngredients,
            bool heaterPulsed,
            bool coolerPulsed)
        {
            if (!reactorVisual || recipe == null) return;

            bool isReacting = state == ReactionState.Reacting || state == ReactionState.TemperatureWarning;
            // Giữ nguyên bình phản ứng kính tách lớp cho mọi loại đạn; đổi màu dung dịch & VFX theo loại đạn
            reactorVisual.SetEquipment(null);
            float fill = !recipe.craftable ? 0.28f : isReacting ? 0.92f : hasIngredients ? 0.74f : 0.34f;
            reactorVisual.SetLiquid(recipe.liquidColor, fill);

            reactorVisual.SetHeaterActive(heaterPulsed || (isReacting && tempState == ReactionTempState.Overheat), GetAnim("Anim_Heater_Glow"));
            reactorVisual.SetCoolerActive(coolerPulsed || (isReacting && tempState == ReactionTempState.Low),
                GetAnim("Anim_Cooler_Fan"), null);

            if (isReacting)
            {
                bool dimmed = tempState == ReactionTempState.Low;
                reactorVisual.PlayReaction(
                    GetAnim(recipe.mainAnimName),
                    GetAnim(recipe.secondaryAnimName),
                    recipe.liquidColor,
                    10f,
                    dimmed);

                if (tempState == ReactionTempState.Overheat)
                    reactorVisual.SetOverheatEffect(true, GetAnim("Anim_Overheat_Smoke"));
            }
            else
            {
                reactorVisual.StopReaction();
                if (tempState == ReactionTempState.Overheat && recipe.craftable)
                    reactorVisual.SetOverheatEffect(true, GetAnim("Anim_Overheat_Smoke"));
            }
        }

        public void PlaySuccessVisual()
        {
            if (!reactorVisual) return;
            reactorVisual.StopReaction();
            reactorVisual.PlayResultVFX(GetAnim("Anim_Reaction_Success"), 12f);
        }

        public void PlayFailVisual()
        {
            if (!reactorVisual) return;
            reactorVisual.StopReaction();
            reactorVisual.PlayResultVFX(GetAnim("Anim_Reaction_Failed"), 12f);
        }

        public void StopAllVisuals()
        {
            if (reactorVisual) reactorVisual.StopAllVFX();
        }
    }
}
