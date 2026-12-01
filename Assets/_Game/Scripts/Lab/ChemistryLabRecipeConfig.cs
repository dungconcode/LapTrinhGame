using System;
using System.Collections.Generic;
using UnityEngine;
using Underlab.Core;

namespace Underlab.Lab
{
    /// <summary>
    /// Cấu hình công thức chế tạo đạn phòng thí nghiệm (ScriptableObject).
    /// Tách toàn bộ tỉ lệ, nhiệt phản ứng, xúc tác và mô tả ra khỏi UI.
    /// </summary>
    [CreateAssetMenu(menuName = "Underlab/Lab/Chemistry Lab Recipe Config", fileName = "ChemistryLabRecipeConfig")]
    public class ChemistryLabRecipeConfig : ScriptableObject
    {
        [Serializable]
        public class IngredientRequirement
        {
            public string symbol;
            public string displayName;
            public ResourceType resourceType;
            [Tooltip("Oxy dùng bình Lab. Dữ liệu cũ đánh dấu nước là nguồn Lab được quy về ResourceBank.")]
            public bool isLabSupply;
            public bool usesBaseOxygen;
            public float oxygenLitersPerUnit = 12f; // Tương thích với UI cũ.
            public bool UsesOxygen => isLabSupply && usesBaseOxygen;
            public ResourceType BankResource => isLabSupply ? ResourceType.Water : resourceType;
            public int requiredCount = 1;
            public string containerSpriteName;
            public string resourceIconName;
        }

        [Serializable]
        public class ProcessStepInfo
        {
            public string label;
            public string spriteName;
            public bool isProductIcon;
        }

        [Serializable]
        public class AmmoRecipeData
        {
            public AmmoType ammoType;
            public string displayName;
            public bool craftable = true;
            public string ammoSpriteName;
            public string formulaText;
            public string ratioText;
            public string effectText;
            public string reactorImpactText;
            public int outputPerBatch = 1;
            public float reactionDuration = 5f;
            public bool requiresCatalyst;
            public string catalystSymbol = "V<sub>2</sub>O<sub>5</sub>";
            [Range(0f, 1f)] public float optimalTempMin = 0.35f;
            [Range(0f, 1f)] public float optimalTempMax = 0.65f;
            [Range(0f, 1f)] public float ambientTemp = 0.25f;
            [Tooltip("Tốc độ tự đổi nhiệt phản ứng mỗi giây khi đang chạy (dương = tỏa nhiệt, âm = thu nhiệt).")]
            public float reactionHeatDrift = 0.04f;
            [Range(0f, 100f)] public float minTemperature = 5f;
            [Range(0f, 100f)] public float maxTemperature = 95f;
            [Min(0f)] public float heatIncreasePerClick = 5f;
            [Min(0f)] public float heatDecreasePerClick = 5f;
            [Min(0f)] public float overheatGraceTime = 2f;
            public string gameplayDescription;
            public Color liquidColor = new Color(0.38f, 0.92f, 0.28f, 0.9f);
            public string mainAnimName = "Anim_Acid_Bubbling";
            public string secondaryAnimName = "Anim_Acid_Vapor";
            public IngredientRequirement[] ingredients = Array.Empty<IngredientRequirement>();
            public ProcessStepInfo[] processSteps = Array.Empty<ProcessStepInfo>();
        }

        [Min(0.01f)] public float oxygenLitersPerUnit = 12f;
        public List<AmmoRecipeData> recipes = new List<AmmoRecipeData>();

        public AmmoRecipeData GetRecipe(AmmoType type)
        {
            for (int i = 0; i < recipes.Count; i++)
                if (recipes[i].ammoType == type) return recipes[i];
            return null;
        }

        /// <summary>Khởi tạo bộ công thức mặc định đồng bộ với LabConfig hiện tại.</summary>
        public static ChemistryLabRecipeConfig CreateDefaults(LabConfig cfg = null)
        {
            var asset = CreateInstance<ChemistryLabRecipeConfig>();
            asset.PopulateDefaults(cfg);
            return asset;
        }

        public void PopulateDefaults(LabConfig cfg = null)
        {
            recipes = new List<AmmoRecipeData>
            {
                new AmmoRecipeData
                {
                    ammoType = AmmoType.Normal,
                    displayName = "Đạn thường",
                    gameplayDescription = "Đạn có sẵn cho pháo chính.",
                    craftable = false,
                    ammoSpriteName = "Ammo_Normal",
                    formulaText = "Đạn kim loại tiêu chuẩn",
                    ratioText = "Không tiêu hao nguyên liệu",
                    effectText = "Sát thương cơ bản ổn định\n(vô hạn đạn cho pháo chính)",
                    reactorImpactText = "Không",
                    outputPerBatch = 0,
                    reactionDuration = 1f,
                    requiresCatalyst = false,
                    optimalTempMin = 0.3f,
                    optimalTempMax = 0.7f,
                    ambientTemp = 0.5f,
                    reactionHeatDrift = 0f,
                    liquidColor = new Color(0.65f, 0.72f, 0.82f, 0.6f),
                    mainAnimName = "",
                    secondaryAnimName = "",
                    ingredients = Array.Empty<IngredientRequirement>(),
                    processSteps = Array.Empty<ProcessStepInfo>()
                },
                new AmmoRecipeData
                {
                    ammoType = AmmoType.Acid,
                    displayName = "Đạn Axit",
                    gameplayDescription = "Bật xúc tác và giữ nhiệt tối ưu trong khi chuyển hóa tự động.",
                    craftable = true,
                    ammoSpriteName = "Ammo_Acid",
                    formulaText = "S + O<sub>2</sub> + H<sub>2</sub>O → H<sub>2</sub>SO<sub>4</sub>",
                    ratioText = "1 S : 1 O<sub>2</sub> : 1 H<sub>2</sub>O (cần xúc tác V<sub>2</sub>O<sub>5</sub>)",
                    effectText = "Ăn mòn giáp dần theo thời gian\n(chấm xanh trên đầu quái)",
                    reactorImpactText = "Không",
                    outputPerBatch = 1,
                    reactionDuration = 5f,
                    requiresCatalyst = true,
                    catalystSymbol = "V<sub>2</sub>O<sub>5</sub>",
                    optimalTempMin = 0.60f,
                    optimalTempMax = 0.80f,
                    ambientTemp = 0.60f,
                    reactionHeatDrift = 0.04f,
                    liquidColor = new Color(0.36f, 0.94f, 0.26f, 0.92f),
                    mainAnimName = "Anim_Acid_Bubbling",
                    secondaryAnimName = "Anim_Acid_Vapor",
                    ingredients = new[]
                    {
                        new IngredientRequirement { symbol = "S", displayName = "Lưu huỳnh", resourceType = ResourceType.Sulfur, isLabSupply = false, requiredCount = 1, containerSpriteName = "Container_Sulfur", resourceIconName = "Resource_Sulfur" },
                        new IngredientRequirement { symbol = "O<sub>2</sub>", displayName = "Oxy", resourceType = ResourceType.Iron, isLabSupply = true, usesBaseOxygen = true, oxygenLitersPerUnit = 12f, requiredCount = 1, containerSpriteName = "Container_Oxygen", resourceIconName = "Resource_Oxygen" },
                        new IngredientRequirement { symbol = "H<sub>2</sub>O", displayName = "Nước", resourceType = ResourceType.Water, requiredCount = 1, containerSpriteName = "Container_Water", resourceIconName = "Resource_Water" },
                    },
                    processSteps = new[]
                    {
                        new ProcessStepInfo { label = "S", spriteName = "Resource_Sulfur", isProductIcon = false },
                        new ProcessStepInfo { label = "SO<sub>2</sub>", spriteName = "Product_SO2", isProductIcon = true },
                        new ProcessStepInfo { label = "SO<sub>3</sub>", spriteName = "Product_SO3", isProductIcon = true },
                        new ProcessStepInfo { label = "H<sub>2</sub>SO<sub>4</sub>", spriteName = "Product_H2SO4", isProductIcon = true },
                    }
                },
                new AmmoRecipeData
                {
                    ammoType = AmmoType.Fire,
                    displayName = "Đạn Lửa",
                    gameplayDescription = "Phản ứng tỏa nhiệt.",
                    craftable = true,
                    ammoSpriteName = "Ammo_Fire",
                    formulaText = "2Mg + O<sub>2</sub> → 2MgO + Nhiệt",
                    ratioText = "2 Mg : 1 O<sub>2</sub> (nhiệt phản ứng cao)",
                    effectText = "Sát thương nổ lớn & thiêu đốt\n(gây cháy lan trên mục tiêu)",
                    reactorImpactText = "Tăng nhẹ nhiệt lò khi bắn liên tục",
                    outputPerBatch = 1,
                    reactionDuration = 3f,
                    requiresCatalyst = false,
                    optimalTempMin = 0.70f,
                    optimalTempMax = 0.90f,
                    ambientTemp = 0.70f,
                    reactionHeatDrift = 0.06f,
                    liquidColor = new Color(1.0f, 0.52f, 0.16f, 0.94f),
                    mainAnimName = "Anim_Fire_Reaction",
                    secondaryAnimName = "Anim_Fire_Sparks",
                    ingredients = new[]
                    {
                        new IngredientRequirement { symbol = "Mg", displayName = "Magie", resourceType = ResourceType.Magnesium, isLabSupply = false, requiredCount = 2, containerSpriteName = "Container_Magnesium", resourceIconName = "Resource_Magnesium" },
                        new IngredientRequirement { symbol = "O<sub>2</sub>", displayName = "Oxy", resourceType = ResourceType.Iron, isLabSupply = true, usesBaseOxygen = true, oxygenLitersPerUnit = 12f, requiredCount = 1, containerSpriteName = "Container_Oxygen", resourceIconName = "Resource_Oxygen" },
                    },
                    processSteps = new[]
                    {
                        new ProcessStepInfo { label = "Mg", spriteName = "Resource_Magnesium", isProductIcon = false },
                        new ProcessStepInfo { label = "O<sub>2</sub>", spriteName = "Resource_Oxygen", isProductIcon = false },
                        new ProcessStepInfo { label = "MgO", spriteName = "Product_MgO", isProductIcon = true },
                        new ProcessStepInfo { label = "Nhiệt", spriteName = "Product_Heat", isProductIcon = true },
                    }
                },
                new AmmoRecipeData
                {
                    ammoType = AmmoType.Ice,
                    displayName = "Đạn Băng",
                    gameplayDescription = "Hòa tan thu nhiệt.",
                    craftable = true,
                    ammoSpriteName = "Ammo_Ice",
                    formulaText = "KCl + H<sub>2</sub>O → Dung dịch lạnh",
                    ratioText = "1 KCl : 1 H<sub>2</sub>O (thu nhiệt — giữ nhiệt thấp)",
                    effectText = "Làm chậm mạnh & đóng băng quái\n(khắc chế quái dung nham)",
                    reactorImpactText = "Làm mát nhẹ lò phản ứng",
                    outputPerBatch = 1,
                    reactionDuration = 3f,
                    requiresCatalyst = false,
                    optimalTempMin = 0.10f,
                    optimalTempMax = 0.30f,
                    ambientTemp = 0.30f,
                    reactionHeatDrift = -0.04f,
                    liquidColor = new Color(0.32f, 0.82f, 1.0f, 0.90f),
                    mainAnimName = "Anim_Ice_Reaction",
                    secondaryAnimName = "Anim_Ice_Frost",
                    ingredients = new[]
                    {
                        new IngredientRequirement { symbol = "KCl", displayName = "Muối KCl", resourceType = ResourceType.KCl, isLabSupply = false, requiredCount = 1, containerSpriteName = "Container_KCl", resourceIconName = "Resource_KCl" },
                        new IngredientRequirement { symbol = "H<sub>2</sub>O", displayName = "Nước", resourceType = ResourceType.Water, requiredCount = 1, containerSpriteName = "Container_Water", resourceIconName = "Resource_Water" },
                    },
                    processSteps = new[]
                    {
                        new ProcessStepInfo { label = "KCl", spriteName = "Resource_KCl", isProductIcon = false },
                        new ProcessStepInfo { label = "H<sub>2</sub>O", spriteName = "Resource_Water", isProductIcon = false },
                        new ProcessStepInfo { label = "Lạnh", spriteName = "Product_ColdSolution", isProductIcon = true },
                    }
                }
            };
        }
    }
}
