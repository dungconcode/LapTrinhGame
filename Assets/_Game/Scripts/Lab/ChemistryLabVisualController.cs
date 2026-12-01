using System;
using System.Collections.Generic;
using Underlab.Art;
using Underlab.Core;
using UnityEngine;

namespace Underlab.Lab
{
    /// <summary>
    /// Quản lý toàn bộ phản hồi hình ảnh phòng Lab (bình phản ứng, màu dung dịch,
    /// animation phản ứng theo loại đạn, máy gia nhiệt/làm mát, khói quá nhiệt, VFX thành công/thất bại).
    /// KHÔNG chứa bất kỳ logic công thức, nhiệt độ hay tiêu hao tài nguyên nào.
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
                    {
                        var imported = ArtDatabase.Get(entry.key + "_6f") ?? ArtDatabase.Get(entry.key + "_4f");
                        animMap[entry.key] = imported?.frames?.Length > 0 ? imported.frames : entry.frames;
                    }
                }
            }
        }

        public Sprite GetSprite(string key)
        {
            EnsureMaps();
            if (string.IsNullOrEmpty(key)) return null;
            return spriteMap.TryGetValue(key, out var spr) ? spr : ArtDatabase.GetSprite(key);
        }

        public Sprite[] GetAnim(string key)
        {
            EnsureMaps();
            if (string.IsNullOrEmpty(key)) return null;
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

        /// <summary>Đồng bộ toàn bộ hình ảnh bình phản ứng theo trạng thái từ Backend.</summary>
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
            bool isIce = recipe.ammoType == AmmoType.Ice;
            Sprite equipment = recipe.ammoType switch
            {
                AmmoType.Fire => GetSprite("Equipment_Burner"),
                AmmoType.Ice => (isReacting ? GetSprite("Product_KClSolution") : null) ??
                    GetSprite("Equipment_Beaker_Empty"),
                _ => null
            };
            reactorVisual.SetEquipment(equipment);
            float fill = !recipe.craftable ? 0.28f : isReacting ? 0.90f : hasIngredients ? 0.72f : 0.30f;
            reactorVisual.SetLiquid(recipe.liquidColor, fill);

            reactorVisual.SetHeaterActive(heaterPulsed || (isReacting && tempState == ReactionTempState.Overheat), GetAnim("Anim_Heater_Glow"));
            reactorVisual.SetCoolerActive(coolerPulsed || (isReacting && tempState == ReactionTempState.Low),
                GetAnim("Anim_Cooler_Fan"), isIce ? GetSprite("Equipment_Cooler") : null);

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
