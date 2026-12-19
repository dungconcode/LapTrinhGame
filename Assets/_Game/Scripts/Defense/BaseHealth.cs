using Underlab.Art;
using Underlab.Core;
using UnityEngine;

namespace Underlab.Defense
{
    public class BaseHealth : MonoBehaviour
    {
        public DefenseConfig config;
        public ArtSprite art;
        public int Current { get; private set; }
        public int Maximum { get; private set; }
        /// <summary>Cấp Nâng cấp khiên đã mua (0 = chưa mua).</summary>
        public int ShieldLevel { get; private set; }
        /// <summary>Số phát khiên còn chặn được trước khi base mất máu.</summary>
        public int ShieldCharges { get; private set; }
        public int ShieldMax => config ? config.ShieldHits(ShieldLevel) : 0;
        public bool ShieldFull => ShieldCharges >= ShieldMax;
        private DomeVisual dome;
        private void Awake()
        {
            dome = GetComponent<DomeVisual>();
            Maximum = config.baseHealth;
            Current = Maximum;
            ShieldCharges = ShieldMax;
        }
        private void OnEnable() => FinalWaveEvents.FinalBossSpawned += OnFinalBoss;
        private void OnDisable() => FinalWaveEvents.FinalBossSpawned -= OnFinalBoss;
        private void Start() { if (!art) art = GetComponent<ArtSprite>(); Publish(); PublishShield(true); }

        public void Damage(int damage)
        {
            if (Current > 0 && damage > 0 && dome)
                DamageAtGlass(damage, dome.RandomGlassPoint());
            else
                Hit(damage, transform.position + Vector3.up);
        }

        internal float MeleeStopDistance => dome
            ? dome.transform.TransformVector(Vector3.right * dome.HalfWidth).magnitude + config.hitRadius
            : 0f;

        internal float GroundEnemyY => dome
            ? Mathf.Max(0f, dome.transform.TransformPoint(DomeVisual.ArcCenter).y)
            : 0f;

        public Vector3 DamageFromEnemy(int damage, Vector3 source)
        {
            if (!dome)
            {
                Hit(damage, transform.position + Vector3.up);
                return transform.position;
            }

            Vector3 contact = dome.GlassContact(source);
            DamageAtGlass(damage, contact);
            return contact;
        }

        public bool TryTraceHit(Vector3 from, Vector3 to, out Vector3 contact)
        {
            if (dome) return dome.TryTraceGlass(from, to, out contact);
            contact = to;
            Vector3 delta = to - from;
            Vector3 center = transform.position + Vector3.up;
            Vector3 nearest = from + delta * Mathf.Clamp01(Vector3.Dot(center - from, delta) /
                Mathf.Max(delta.sqrMagnitude, .00001f));
            return Vector3.Distance(nearest, center) <= config.hitRadius;
        }

        public void DamageAtGlass(int damage, Vector3 contact) => Hit(damage, contact);

        // Điểm vào chung của mọi sát thương lên base (Damage, DamageFromEnemy, DamageAtGlass).
        // 1 lần đánh có sát thương > 0 = 1 phát khiên, bất kể lớn nhỏ.
        private void Hit(int damage, Vector3 contact)
        {
            if (Current <= 0 || damage <= 0) return;
            if (ShieldCharges > 0)
            {
                ShieldCharges--;
                // Khiên chặn hết: không trừ máu, không nứt kính, chỉ loé nhỏ tại điểm chạm.
                ArtFx.Spawn("fx_hit_ice", contact, DomeVisual.CrackSortingOrder, .4f);
                Fx.GlassHit(contact);
                PublishShield(false);
                return;
            }
            if (dome)
            {
                dome.AddImpactCrack(contact, damage);
                ArtFx.Spawn("fx_drill_spark", contact, DomeVisual.CrackSortingOrder, .75f);
                ArtFx.Spawn("fx_hit_ice", contact, DomeVisual.CrackSortingOrder, .55f);
                Fx.GlassHit(contact);
                dome.FlashShield(config);
            }
            ApplyDamage(damage);
        }

        private void ApplyDamage(int damage)
        {
            if (Current <= 0 || damage <= 0) return;
            Current = Mathf.Max(0, Current - damage);
            Publish();
        }
        public void Repair() { if (Current <= 0) return; Current = Mathf.Min(Maximum, Current + config.repairAmount); Publish(); }
        public int UpgradeRepairAmount => Mathf.CeilToInt(Maximum * config.upgradeRepairFraction);
        public void RepairUpgrade() { if (Current <= 0) return; Current = Mathf.Min(Maximum, Current + UpgradeRepairAmount); Publish(); }
        public void Upgrade() { Maximum += config.baseHealthBonus; Current += config.baseHealthBonus; Publish(); }
        internal void RestoreHealth(int current, int maximum)
        {
            Maximum = maximum;
            Current = current;
            Publish();
        }

        public void Restore() { Current = Maximum; Publish(); }

        /// <summary>Mua thêm 1 cấp khiên: tăng số phát tối đa và cộng phần chênh lệch vào số phát còn lại.</summary>
        public void UpgradeShield()
        {
            int before = ShieldMax;
            ShieldLevel++;
            ShieldCharges = Mathf.Clamp(ShieldCharges + ShieldMax - before, 0, ShieldMax);
            PublishShield(false);
        }

        /// <summary>Hồi đầy khiên (Sửa khiên, boss cuối xuất hiện).</summary>
        public void RefillShield()
        {
            ShieldCharges = ShieldMax;
            PublishShield(false);
        }

        /// <summary>Đặt thẳng cấp và số phát khiên (load save, test). charges &lt; 0 => đầy. Alpha khớp ngay, không chuyển mượt.</summary>
        public void RestoreShield(int level, int charges)
        {
            ShieldLevel = Mathf.Max(0, level);
            ShieldCharges = charges < 0 ? ShieldMax : Mathf.Clamp(charges, 0, ShieldMax);
            PublishShield(true);
        }

        private void OnFinalBoss(EnemyKind kind) { if (Current > 0) RefillShield(); }

        private void PublishShield(bool instant)
        {
            if (dome) dome.SetShield(ShieldCharges, ShieldMax, config, instant);
        }

        private void Publish()
        {
            // Đã mua thêm máu base và còn khoẻ => hiện bản nâng cấp
            string healthy = Maximum > config.baseHealth ? "bld_base_upgraded" : "bld_base_normal";
            if (dome) dome.SetCondition(Current, Maximum, Maximum > config.baseHealth);
            else if (art) art.Play(Current == 0 ? "bld_base_destroyed" : Current * 2 < Maximum ? "bld_base_damaged" : healthy);
            GameEvents.RaiseBaseHpChanged(Current, Maximum);
        }
    }
}
