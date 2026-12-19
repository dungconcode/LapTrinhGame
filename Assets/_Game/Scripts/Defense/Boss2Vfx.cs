using System.Collections;
using UnityEngine;

namespace Underlab.Defense
{
    /// <summary>
    /// Rig lắng nghe Boss2Events.Fx cho từng Boss 2 (gắn làm con của Boss2.prefab).
    /// Tự tìm các Anchor_* trên boss cha, sinh hiệu ứng một lần ngoài world và gắn hiệu ứng lặp/khiên theo boss.
    /// </summary>
    public class Boss2Vfx : MonoBehaviour
    {
        [Header("1. Roar & Gold Aura (sorting 11 / 10)")]
        [SerializeField] private GameObject vfxRoar;
        [SerializeField] private GameObject vfxGoldAuraStart;
        [SerializeField] private GameObject vfxGoldAuraLoop;
        [SerializeField] private GameObject vfxGoldAuraEnd;

        [Header("2. Khiên dưới đất (Back 11 / Front 13 / Crack 14 / Hit & Break 16)")]
        [SerializeField] private GameObject shieldSpawn;
        [SerializeField] private GameObject shieldLoop;
        [SerializeField] private GameObject shieldCrack;
        [SerializeField] private GameObject shieldHit;
        [SerializeField] private GameObject shieldHitAcid;
        [SerializeField] private GameObject shieldBreak;
        [SerializeField] private GameObject shieldExpire;

        [Header("3. Khiên trên không (Back 11 / Front 13 / Hit 16)")]
        [SerializeField] private GameObject shieldAirSpawn;
        [SerializeField] private GameObject shieldAirLoop;
        [SerializeField] private GameObject shieldAirHit;
        [SerializeField] private GameObject shieldAirEnd;

        [Header("4. Tụ lực & Đòn tinh thể (Crystals front attack gốc)")]
        [SerializeField] private GameObject orbCharge;
        [SerializeField] private GameObject crystalSlash;
        [SerializeField] private GameObject crystalsFrontAttack;
        [SerializeField] private Vector3 crystalAttackScale = new Vector3(.88f, .85f, .85f);
        [Tooltip("Tầm mũi tinh thể trên một đơn vị scale X khi đánh sang trái và phải.")]
        [SerializeField] private Vector2 crystalReach = new Vector2(10.5f, 10.5f);
        [SerializeField] private float crystalGroundOffset = .12f;
        [SerializeField, Min(0f)] private float crystalBaseClearance = .45f;

        [Header("5. Cất cánh / Hạ cánh / Lao húc / Chết")]
        [SerializeField] private GameObject vfxWingGust;
        [SerializeField] private GameObject vfxLandDust;
        [SerializeField] private GameObject chargeScrape;
        [SerializeField] private GameObject chargeDust;
        [SerializeField] private GameObject chargeImpact;
        [SerializeField] private GameObject vfxBossDeath;

        [Header("Thời gian chuyển Start -> Loop (giây)")]
        [SerializeField] private float auraStartDuration = 0.30f;
        [SerializeField] private float shieldSpawnDuration = 0.40f;
        [SerializeField] private float airShieldSpawnDuration = 0.40f;
        [SerializeField] private float chargeScrapeAutoStop = 0.55f;

#if UNITY_EDITOR
        [Header("Chỉ dùng trong Showcase_Boss2_VFX.unity")]
        [SerializeField] private bool enableShowcaseGui = false;
        [SerializeField] private SpriteRenderer showcasePurpleBg;
        [SerializeField] private SpriteRenderer showcaseRedBg;
        private bool showcaseRedSky;
        [SerializeField] private Boss2Config showcaseMeteorConfig;
        [SerializeField] private Boss2ProjectileVfxRefs showcaseMeteor;
        [SerializeField] private Transform showcaseBase;
        private Coroutine meteorPreview;
        private GameObject previewEffect;
#endif

        // Các neo tự tìm trên boss cha
        private Transform bossRoot;
        private Transform anchorMouth;
        private Transform anchorHornTip;
        private Transform anchorChest;
        private Transform anchorFrontHoof;
        private Transform anchorGround;

        // Các instance hiệu ứng đang lặp / bám theo boss
        private GameObject activeAura;
        private GameObject activeRoar, activeRoarDust;
        private GameObject activeShield;
        private GameObject activeShieldCrack;
        private GameObject activeAirShield;
        private GameObject activeCastCharge;
        private GameObject activeChargeScrape;
        private GameObject activeChargeDust;

        private Coroutine auraTransitionCo;
        private Coroutine shieldTransitionCo;
        private Coroutine airShieldTransitionCo;
        private Coroutine scrapeAutoStopCo;

        private Boss2Controller controller;

        private void OnEnable()
        {
            CacheAnchors();
            Boss2Events.Fx += OnBoss2Fx;
        }

        private void OnDisable()
        {
            Boss2Events.Fx -= OnBoss2Fx;
#if UNITY_EDITOR
            StopRoutine(ref meteorPreview);
            SafeDestroy(ref previewEffect);
#endif
            CleanupAllLooping();
        }

        private void CacheAnchors()
        {
            controller = GetComponentInParent<Boss2Controller>();
            bossRoot = controller ? controller.transform : transform.root;
            anchorMouth     = FindDeepChild(bossRoot, "Anchor_Mouth");
            anchorHornTip   = FindDeepChild(bossRoot, "Anchor_HornTip");
            anchorChest     = FindDeepChild(bossRoot, "Anchor_Chest");
            anchorFrontHoof = FindDeepChild(bossRoot, "Anchor_FrontHoof");
            anchorGround    = FindDeepChild(bossRoot, "Anchor_Ground");
        }

        private static Transform FindDeepChild(Transform parent, string targetName)
        {
            if (!parent) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                var c = parent.GetChild(i);
                if (c.name == targetName) return c;
                var found = FindDeepChild(c, targetName);
                if (found) return found;
            }
            return null;
        }

        private bool IsFacingRight() => bossRoot && bossRoot.lossyScale.x < 0f;

        private Vector3 ResolvePos(Transform anchor, Vector3 fallbackPoint)
        {
            if (anchor) return anchor.position;
            if (fallbackPoint != Vector3.zero) return fallbackPoint;
            return bossRoot ? bossRoot.position : transform.position;
        }

        private Transform ResolveAttachParent(Transform anchor) => anchor ? anchor : (bossRoot ? bossRoot : transform);

        private void OnBoss2Fx(Transform owner, Boss2Fx fx, Vector3 point, int value)
        {
            if (!bossRoot) CacheAnchors();
            if (owner != bossRoot) return;
#if UNITY_EDITOR
            // Showcase có thêm rig chứa nút thử. Chỉ rig đầu tiên vẽ khiên để alpha không cộng hai lần.
            if (fx >= Boss2Fx.ShieldSpawn && fx <= Boss2Fx.AirShieldEnd &&
                bossRoot.GetComponentInChildren<Boss2Vfx>() != this) return;
            if ((fx == Boss2Fx.CastSlash || fx == Boss2Fx.CrystalAttack) &&
                CastEffectRig() != this) return;
#endif

            switch (fx)
            {
                case Boss2Fx.Roar:
                    PlayRoar(airborne: value != 0);
                    break;

                case Boss2Fx.AuraStart:
                    StopRoutine(ref auraTransitionCo);
                    SafeDestroy(ref activeAura);
                    if (vfxGoldAuraStart)
                        activeAura = SpawnAttached(vfxGoldAuraStart, ResolveAttachParent(anchorGround));
                    if (vfxGoldAuraLoop)
                        auraTransitionCo = StartCoroutine(SwitchAfter(auraStartDuration, () =>
                        {
                            SafeDestroy(ref activeAura);
                            activeAura = SpawnAttached(vfxGoldAuraLoop, ResolveAttachParent(anchorGround));
                        }));
                    break;

                case Boss2Fx.AuraEnd:
                    StopRoutine(ref auraTransitionCo);
                    SafeDestroy(ref activeAura);
                    SpawnOneShotWorld(vfxGoldAuraEnd, ResolvePos(anchorGround, point), flipDirectional: false);
                    break;

                case Boss2Fx.ShieldSpawn:
                    StopRoutine(ref shieldTransitionCo);
                    SafeDestroy(ref activeShield);
                    SafeDestroy(ref activeShieldCrack);
                    if (shieldSpawn)
                        activeShield = SpawnAttached(shieldSpawn, ResolveAttachParent(anchorGround));
                    if (shieldLoop)
                        shieldTransitionCo = StartCoroutine(SwitchAfter(shieldSpawnDuration, () =>
                        {
                            SafeDestroy(ref activeShield);
                            activeShield = SpawnAttached(shieldLoop, ResolveAttachParent(anchorGround));
                        }));
                    break;

                case Boss2Fx.ShieldHit:
                    SpawnOneShotWorld(shieldHit, point != Vector3.zero ? point : ResolvePos(anchorChest, point), flipDirectional: false);
                    break;

                case Boss2Fx.ShieldHitAcid:
                    SpawnOneShotWorld(shieldHitAcid, point != Vector3.zero ? point : ResolvePos(anchorChest, point), flipDirectional: false);
                    break;

                case Boss2Fx.ShieldCrack:
                    ApplyShieldCrack(value);
                    break;

                case Boss2Fx.ShieldBreak:
                    StopRoutine(ref shieldTransitionCo);
                    SafeDestroy(ref activeShield);
                    SafeDestroy(ref activeShieldCrack);
                    SpawnOneShotWorld(shieldBreak, ResolvePos(anchorGround, point), flipDirectional: false);
                    break;

                case Boss2Fx.ShieldExpire:
                    StopRoutine(ref shieldTransitionCo);
                    SafeDestroy(ref activeShield);
                    SafeDestroy(ref activeShieldCrack);
                    SpawnOneShotWorld(shieldExpire, ResolvePos(anchorGround, point), flipDirectional: false);
                    break;

                case Boss2Fx.AirShieldSpawn:
                    StopRoutine(ref airShieldTransitionCo);
                    SafeDestroy(ref activeAirShield);
                    if (shieldAirSpawn)
                        activeAirShield = AttachAirShield(shieldAirSpawn);
                    if (shieldAirLoop)
                        airShieldTransitionCo = StartCoroutine(SwitchAfter(airShieldSpawnDuration, () =>
                        {
                            SafeDestroy(ref activeAirShield);
                            activeAirShield = AttachAirShield(shieldAirLoop);
                        }));
                    break;

                case Boss2Fx.AirShieldHit:
                    SpawnOneShotWorld(shieldAirHit, point != Vector3.zero ? point : ResolvePos(anchorChest, point), flipDirectional: false);
                    break;

                case Boss2Fx.AirShieldEnd:
                    StopRoutine(ref airShieldTransitionCo);
                    SafeDestroy(ref activeAirShield);
                    SpawnOneShotWorld(shieldAirEnd, anchorChest ? anchorChest.TransformPoint(AirCorrection) : point, flipDirectional: false);
                    break;

                case Boss2Fx.CastCharge:
                    SafeDestroy(ref activeCastCharge);
                    if (orbCharge)
                        activeCastCharge = SpawnAttached(orbCharge, ResolveAttachParent(anchorMouth));
                    break;

                case Boss2Fx.CastChargeEnd:
                    SafeDestroy(ref activeCastCharge);
                    break;

                case Boss2Fx.CastSlash:
                    SpawnOneShotWorld(crystalSlash, ResolvePos(anchorMouth, point), flipDirectional: true);
                    break;

                case Boss2Fx.CrystalAttack:
                    SpawnCrystalAttack(point, value);
                    break;

                case Boss2Fx.WingGust:
                    SpawnOneShotWorld(vfxWingGust, ResolvePos(anchorGround, point), flipDirectional: false);
                    break;

                case Boss2Fx.LandDust:
                    SpawnOneShotWorld(vfxLandDust, ResolvePos(anchorGround, point), flipDirectional: false);
                    break;

                case Boss2Fx.ChargeScrape:
                    StopRoutine(ref scrapeAutoStopCo);
                    if (!activeChargeScrape && chargeScrape)
                        activeChargeScrape = SpawnAttached(chargeScrape, ResolveAttachParent(anchorFrontHoof));
                    scrapeAutoStopCo = StartCoroutine(SwitchAfter(chargeScrapeAutoStop, () => SafeDestroy(ref activeChargeScrape)));
                    break;

                case Boss2Fx.ChargeDust:
                    StopRoutine(ref scrapeAutoStopCo);
                    SafeDestroy(ref activeChargeScrape);
                    if (!activeChargeDust && chargeDust)
                        activeChargeDust = SpawnAttached(chargeDust, ResolveAttachParent(anchorGround));
                    break;

                case Boss2Fx.ChargeDustEnd:
                    SafeDestroy(ref activeChargeDust);
                    break;

                case Boss2Fx.ChargeImpact:
                    StopRoutine(ref scrapeAutoStopCo);
                    SafeDestroy(ref activeChargeScrape);
                    SafeDestroy(ref activeChargeDust);
                    SpawnOneShotWorld(chargeImpact, ResolvePos(anchorHornTip, point), flipDirectional: true);
                    break;

                case Boss2Fx.Death:
                    CleanupAllLooping();
                    SpawnOneShotWorld(vfxBossDeath, ResolvePos(anchorChest, point), flipDirectional: false);
                    break;
            }
        }

        private void ApplyShieldCrack(int level)
        {
            if (level <= 0 || !shieldCrack)
            {
                SafeDestroy(ref activeShieldCrack);
                return;
            }
            if (!activeShieldCrack)
                activeShieldCrack = SpawnAttached(shieldCrack, ResolveAttachParent(anchorGround));

            var vfx = activeShieldCrack.GetComponent<TurretVfxSprite>();
            var sr = activeShieldCrack.GetComponent<SpriteRenderer>();
            if (vfx && sr && vfx.frames != null && vfx.frames.Length > 0)
            {
                int idx = Mathf.Clamp(level - 1, 0, vfx.frames.Length - 1);
                sr.sprite = vfx.frames[idx];
            }
        }

        private void SpawnCrystalAttack(Vector3 point, int value)
        {
            if (!crystalsFrontAttack) return;
            Vector3 pos = ResolvePos(anchorGround, point) + Vector3.up * crystalGroundOffset;
            if (anchorFrontHoof) pos.x = anchorFrontHoof.position.x;
            // Hướng: value < 0 là TRÁI (xoay Y = 180°), value > 0 là PHẢI (xoay Y = 0°); mặc định theo hướng boss
            int dir = value != 0 ? value : (IsFacingRight() ? 1 : -1);
            Quaternion rot = dir < 0 ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            var size = crystalAttackScale;
            float distance = controller ? controller.CrystalDistance(pos, dir) : float.PositiveInfinity;
#if UNITY_EDITOR
            if (float.IsPositiveInfinity(distance) && showcaseBase &&
                (showcaseBase.position.x - pos.x) * dir > 0 &&
                showcaseBase.TryGetComponent<SpriteRenderer>(out var baseSprite))
            {
                var bounds = baseSprite.bounds;
                distance = ((dir < 0 ? bounds.max.x : bounds.min.x) - pos.x) * dir;
            }
#endif
            float reach = dir < 0 ? crystalReach.x : crystalReach.y;
            if (reach > 0f && !float.IsPositiveInfinity(distance))
            {
                float usableDistance = distance - crystalBaseClearance;
                if (usableDistance <= 0f) return;
                // Scale ??u ?? c? ???ng bay l?n b? r?ng billboard tinh th? c?ng thu l?i.
                size = Vector3.one * (usableDistance / reach);
            }

            var go = Instantiate(crystalsFrontAttack, pos, rot);
            go.transform.localScale = size;
            if (go.TryGetComponent<ParticleSystem>(out var particles))
                StartCoroutine(AdvanceCrystals(particles));
        }

        // Hạt mẹ phát tinh thể theo quãng đường. Cố định bước mô phỏng để mũi cuối
        // chạm kính cùng lúc trên máy có FPS khác nhau, chỉ áp dụng cho bản sinh ra.
        private static IEnumerator AdvanceCrystals(ParticleSystem particles)
        {
            const float step = .01f;
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            // Simulate tạm dừng hệ sau mỗi bước nên StopAction không tự dọn khi hết hạt.
            var main = particles.main;
            main.stopAction = ParticleSystemStopAction.None;
            Destroy(particles.gameObject, main.duration);
            foreach (var system in particles.GetComponentsInChildren<ParticleSystem>())
                system.randomSeed = 123;
            particles.Simulate(0, true, true, false);
            float start = Time.time;
            int tick = 0;
            while (particles)
            {
                yield return null;
                if (!particles) yield break;
                int target = Mathf.RoundToInt((Time.time - start) / step);
                while (tick < target)
                {
                    particles.Simulate(step, true, false, false);
                    tick++;
                }
            }
        }

        // Cả ba prefab khiên bay đều có tâm hình lệch so với pivot gốc.
        private Vector2 AirCorrection => controller
            ? controller.AirShieldOffset - new Vector2(-.1635f, .06f) : Vector2.zero;

        private GameObject AttachAirShield(GameObject prefab)
        {
            var shield = SpawnAttached(prefab, ResolveAttachParent(anchorChest));
            shield.transform.localPosition += (Vector3)AirCorrection;
            return shield;
        }

        private void PlayRoar(bool airborne)
        {
            // Showcase có thể có cả rig thử và rig của prefab cùng nghe một sự kiện.
            if (!vfxRoar || !anchorMouth || anchorMouth.Find(vfxRoar.name + "(Clone)")) return;
            activeRoar = SpawnAttached(vfxRoar, anchorMouth);
            var dust = activeRoar.transform.Find("GroundDust");
            if (!dust) return;
            if (airborne || !anchorGround)
            {
                dust.gameObject.SetActive(false);
                return;
            }
            dust.SetParent(anchorGround, false);
            activeRoarDust = dust.gameObject;
        }

        private GameObject SpawnAttached(GameObject prefab, Transform parent)
        {
            if (!prefab) return null;
            var go = Instantiate(prefab, parent);
            // Giữ nguyên localPosition & localScale gốc của prefab (vd: Shield_Crack có offset/scale căn sẵn)
            go.transform.localPosition = prefab.transform.localPosition;
            go.transform.localRotation = prefab.transform.localRotation;
            go.transform.localScale = prefab.transform.localScale;
            return go;
        }

        private void SpawnOneShotWorld(GameObject prefab, Vector3 worldPos, bool flipDirectional)
        {
            if (!prefab) return;
            bool facingRight = flipDirectional && IsFacingRight();
            bool hasParticles = prefab.GetComponentInChildren<ParticleSystem>(true) != null;

            Quaternion rot = prefab.transform.localRotation;
            Vector3 scl = prefab.transform.localScale * Mathf.Abs(bossRoot.lossyScale.x);

            if (facingRight)
            {
                // ParticleSystem không dùng scale âm — xoay Y = 180° để lật an toàn
                if (hasParticles)
                    rot = Quaternion.Euler(0f, 180f, 0f) * rot;
                else
                    scl.x = -Mathf.Abs(scl.x);
            }

            var go = Instantiate(prefab, worldPos, rot);
            go.transform.localScale = scl;
        }

        private IEnumerator SwitchAfter(float delay, System.Action action)
        {
            yield return new WaitForSeconds(delay);
            action?.Invoke();
        }

        private void StopRoutine(ref Coroutine co)
        {
            if (co != null)
            {
                StopCoroutine(co);
                co = null;
            }
        }

        private static void SafeDestroy(ref GameObject go)
        {
            if (go)
            {
                Destroy(go);
                go = null;
            }
        }

        private void CleanupAllLooping()
        {
            SafeDestroy(ref activeRoar);
            SafeDestroy(ref activeRoarDust);
            StopRoutine(ref auraTransitionCo);
            StopRoutine(ref shieldTransitionCo);
            StopRoutine(ref airShieldTransitionCo);
            StopRoutine(ref scrapeAutoStopCo);

            SafeDestroy(ref activeAura);
            SafeDestroy(ref activeShield);
            SafeDestroy(ref activeShieldCrack);
            SafeDestroy(ref activeAirShield);
            SafeDestroy(ref activeCastCharge);
            SafeDestroy(ref activeChargeScrape);
            SafeDestroy(ref activeChargeDust);
        }

#if UNITY_EDITOR
        /// <summary>Gọi từ Showcase_Boss2_VFX.unity để test từng nhóm sự kiện kèm animation Boss 2.</summary>
        public void ShowcaseTrigger(Boss2Fx fx, string animState = null, int value = 0)
        {
            if (!bossRoot) CacheAnchors();
            if (!string.IsNullOrEmpty(animState))
            {
                var anim = bossRoot.GetComponentInChildren<Animator>();
                if (anim) anim.Play(animState, 0, 0f);
                // RoarPeak / SummonMeteor trong clip phát sóng đúng lúc mở miệng.
                if (anim && fx == Boss2Fx.Roar) return;
            }
            Vector3 pt = anchorGround ? anchorGround.position : bossRoot.position;
            if (fx == Boss2Fx.ShieldHit || fx == Boss2Fx.ShieldHitAcid || fx == Boss2Fx.AirShieldHit)
                pt = (anchorChest ? anchorChest.position : bossRoot.position) + new Vector3(IsFacingRight() ? 1.2f : -1.2f, 0.2f, 0f);
            else if (fx == Boss2Fx.ChargeImpact && anchorHornTip)
                pt = anchorHornTip.position;
            else if (fx == Boss2Fx.CrystalAttack && anchorGround)
                pt = anchorGround.position;
            Boss2Events.RaiseFx(bossRoot, fx, pt, value);
        }

        public void ShowcaseFlipDirection()
        {
            if (!bossRoot) CacheAnchors();
            var s = bossRoot.localScale;
            s.x = -s.x;
            bossRoot.localScale = s;
        }

        public void ShowcaseToggleSky()
        {
            showcaseRedSky = !showcaseRedSky;
            if (showcasePurpleBg) showcasePurpleBg.enabled = !showcaseRedSky;
            if (showcaseRedBg) showcaseRedBg.enabled = showcaseRedSky;
            Boss2Events.RaiseSkyBurning(showcaseRedSky);
        }

        private Boss2Vfx CastEffectRig()
        {
            // Rig test c? tham chi?u v?m m?u ?? gi?i h?n t?m b?ng theo m?p base.
            var rigs = bossRoot.GetComponentsInChildren<Boss2Vfx>();
            foreach (var rig in rigs)
            {
                if (rig.isActiveAndEnabled && rig.enableShowcaseGui && rig.showcaseBase) return rig;
            }

            foreach (var rig in rigs)
            {
                if (rig.isActiveAndEnabled) return rig;
            }

            return null;
        }

        private IEnumerator ShowcaseMeteorImpact()
        {
            var contact = showcaseBase.TransformPoint(DomeVisual.ArcCenter +
                new Vector2(.6f * DomeVisual.DomeRadiusX, .8f * DomeVisual.DomeRadiusY));
            var direction = new Vector3(-.8f, -.6f);
            var start = contact - direction * 10f;
            previewEffect = Instantiate(showcaseMeteor.warnPrefab, start, Quaternion.identity);
            yield return new WaitForSeconds(showcaseMeteorConfig.warnSeconds);
            SafeDestroy(ref previewEffect);

            var angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            previewEffect = Instantiate(showcaseMeteor.gameObject, start, Quaternion.Euler(0, 0, angle));
            var end = contact - Boss2Meteor.LeadingEdgeOffset(
                previewEffect.GetComponent<CircleCollider2D>(), direction);
            while (previewEffect.transform.position != end)
            {
                previewEffect.transform.position = Vector3.MoveTowards(previewEffect.transform.position,
                    end, showcaseMeteorConfig.meteorSpeed * Time.deltaTime);
                yield return null;
            }
            yield return new WaitForSeconds(Boss2Meteor.ImpactHoldSeconds);
            SafeDestroy(ref previewEffect);
            previewEffect = Instantiate(showcaseMeteor.impactPrefab, contact, Quaternion.identity);
            Underlab.Art.Fx.Shake(showcaseMeteorConfig.impactShake, showcaseMeteorConfig.impactSeconds);
            meteorPreview = null;
        }

        private IEnumerator ShowcaseCrystalTwoHits()
        {
            int dir = IsFacingRight() ? 1 : -1;
            ShowcaseTrigger(Boss2Fx.CastCharge, "Boss2_CastHold");
            yield return new WaitForSeconds(0.45f);
            ShowcaseTrigger(Boss2Fx.CastChargeEnd);
            float lead = showcaseMeteorConfig ? showcaseMeteorConfig.crystalSlashLead : .15f;
            for (int shot = 0; shot < 2; shot++)
            {
                ShowcaseTrigger(Boss2Fx.CastSlash, "Boss2_CastFire", dir);
                yield return new WaitForSeconds(lead);
                ShowcaseTrigger(Boss2Fx.CrystalAttack, null, dir);
                if (shot == 0) yield return new WaitForSeconds(Mathf.Max(0f, .6f - lead));
            }
        }

        private void OnGUI()
        {
            if (!enableShowcaseGui) return;
            GUILayout.BeginArea(new Rect(12, 12, 340, 560), GUI.skin.box);
            GUILayout.Label($"BOSS 2 VFX RIG TESTER (Hướng: {(IsFacingRight() ? "PHẢI (+1)" : "TRÁI (-1)")})");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Lật hướng (Trái/Phải)")) ShowcaseFlipDirection();
            if (GUILayout.Button(showcaseRedSky ? "Nền: CAM ĐỎ" : "Nền: TÍM")) ShowcaseToggleSky();
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Roar")) ShowcaseTrigger(Boss2Fx.Roar, "Boss2_Roar");
            if (GUILayout.Button("FlyRoar")) ShowcaseTrigger(Boss2Fx.Roar, "Boss2_FlyRoar");
            if (GUILayout.Button("AuraStart")) ShowcaseTrigger(Boss2Fx.AuraStart, "Boss2_Roar");
            if (GUILayout.Button("AuraEnd")) ShowcaseTrigger(Boss2Fx.AuraEnd, "Boss2_Idle");
            GUILayout.EndHorizontal();

            GUILayout.Label("Khiên dưới đất:");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Spawn")) ShowcaseTrigger(Boss2Fx.ShieldSpawn, "Boss2_Idle");
            if (GUILayout.Button("Hit")) ShowcaseTrigger(Boss2Fx.ShieldHit);
            if (GUILayout.Button("Acid")) ShowcaseTrigger(Boss2Fx.ShieldHitAcid);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Crack 1")) ShowcaseTrigger(Boss2Fx.ShieldCrack, null, 1);
            if (GUILayout.Button("Crack 2")) ShowcaseTrigger(Boss2Fx.ShieldCrack, null, 2);
            if (GUILayout.Button("Crack 3")) ShowcaseTrigger(Boss2Fx.ShieldCrack, null, 3);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Break")) ShowcaseTrigger(Boss2Fx.ShieldBreak, "Boss2_StunIn");
            if (GUILayout.Button("Expire")) ShowcaseTrigger(Boss2Fx.ShieldExpire, "Boss2_Idle");
            GUILayout.EndHorizontal();

            GUILayout.Label("Khiên trên không:");
            if (GUILayout.Button("Cầu lửa → Base") && showcaseBase && showcaseMeteor && showcaseMeteorConfig)
            {
                StopRoutine(ref meteorPreview);
                SafeDestroy(ref previewEffect);
                meteorPreview = StartCoroutine(ShowcaseMeteorImpact());
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("AirSpawn")) ShowcaseTrigger(Boss2Fx.AirShieldSpawn, "Boss2_Fly");
            if (GUILayout.Button("AirHit")) ShowcaseTrigger(Boss2Fx.AirShieldHit);
            if (GUILayout.Button("AirEnd")) ShowcaseTrigger(Boss2Fx.AirShieldEnd, "Boss2_Idle");
            GUILayout.EndHorizontal();

            GUILayout.Label("Đòn tinh thể & Bay:");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Cast 2 nhát (0.6s)")) StartCoroutine(ShowcaseCrystalTwoHits());
            if (GUILayout.Button("WingGust")) ShowcaseTrigger(Boss2Fx.WingGust, "Boss2_FlyUp");
            if (GUILayout.Button("LandDust")) ShowcaseTrigger(Boss2Fx.LandDust, "Boss2_Land");
            GUILayout.EndHorizontal();

            GUILayout.Label("Lao húc & Chết:");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Scrape")) ShowcaseTrigger(Boss2Fx.ChargeScrape, "Boss2_ChargeScrapeLoop");
            if (GUILayout.Button("Dust")) ShowcaseTrigger(Boss2Fx.ChargeDust, "Boss2_ChargeRun");
            if (GUILayout.Button("DustEnd")) ShowcaseTrigger(Boss2Fx.ChargeDustEnd);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("ChargeImpact")) ShowcaseTrigger(Boss2Fx.ChargeImpact, "Boss2_ChargeImpact");
            if (GUILayout.Button("Death")) ShowcaseTrigger(Boss2Fx.Death, "Boss2_Death");
            if (GUILayout.Button("Reset Idle")) { CleanupAllLooping(); ShowcaseTrigger(Boss2Fx.AuraEnd, "Boss2_Idle"); }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
#endif
    }
}
