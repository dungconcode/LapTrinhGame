using System;
using System.Collections.Generic;
using UnityEngine;
using Underlab.Core;

namespace Underlab.Mining
{
    [CreateAssetMenu(menuName = "Underlab/Mining/Carrier Config", fileName = "CarrierConfig")]
    public class CarrierConfig : ScriptableObject
    {
        [Serializable]
        public class ResourceWeight
        {
            public ResourceType type;
            [Min(0.1f)] public float weight = 1f;
            public string displayName;
            public string chemicalSymbol;
        }

        [Header("Sức mang")]
        [Tooltip("Tổng trọng lượng tối đa (nâng cấp cộng thêm qua Carrier.CapacityBonus)")]
        public float maxWeight = 30f;
        public List<ResourceWeight> weights = new List<ResourceWeight>
        {
            new ResourceWeight { type = ResourceType.Iron, weight = 3f },
            new ResourceWeight { type = ResourceType.Sulfur, weight = 2f },
            new ResourceWeight { type = ResourceType.Magnesium, weight = 2f },
            new ResourceWeight { type = ResourceType.KCl, weight = 1f },
            new ResourceWeight { type = ResourceType.Ice, weight = 1f, displayName = "Băng", chemicalSymbol = "H₂O" },
        };

        [Header("Ảnh hưởng của tải (trục X: 0 = rỗng, 1 = đầy)")]
        [Tooltip("Tốc độ thực = tốc độ gốc × (1 − tổng khối lượng / sức chứa tối đa × hệ số này)")]
        [Range(0f, 1f)] public float loadSlowFactor = 0.5f;
        [Tooltip("Hệ số lực jetpack — mang nặng thì bay lên khó")]
        public AnimationCurve thrustByLoad = AnimationCurve.Linear(0f, 1f, 1f, 0.6f);

        [Header("Nhặt quặng")]
        [Tooltip("Bán kính hút quặng về phía người")]
        public float magnetRadius = 1.6f;
        public float magnetSpeed = 5f;
        [Tooltip("Khoảng cách coi như đã nhặt")]
        public float collectRadius = 0.6f;

        [Header("Vứt quặng")]
        [Min(0f)] public float droppedOrePickupDelay = 1.5f;
        [Min(0f)] public float dropOffset = 0.5f;
        public Vector2 dropVelocity = new Vector2(3f, 2f);

        public ResourceWeight GetResource(ResourceType type)
        {
            foreach (var entry in weights)
                if (entry.type == type) return entry;
            return null;
        }
        public float WeightOf(ResourceType type) => GetResource(type)?.weight ?? 1f;
    }
}
