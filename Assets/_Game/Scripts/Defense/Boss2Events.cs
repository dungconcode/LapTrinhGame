using System;
using UnityEngine;
namespace Underlab.Defense
{
    // Hợp đồng giữa logic Boss 2 (Người 1), wave cuối (Người 2) và VFX (Người 3). Chỉ thêm ở cuối, không đổi tên.
    public enum Boss2Fx
    {
        Roar, AuraStart, AuraEnd,
        ShieldSpawn, ShieldHit, ShieldHitAcid, ShieldCrack, ShieldBreak, ShieldExpire,
        AirShieldSpawn, AirShieldHit, AirShieldEnd,
        CastCharge, CastChargeEnd, CrystalAttack,
        WingGust, LandDust,
        ChargeScrape, ChargeDust, ChargeDustEnd, ChargeImpact,
        Death, CastSlash
    }
    public static class Boss2Events
    {
        // owner = transform gốc của Boss 2; point = vị trí thế giới; value: ShieldCrack = mức 1-3, CrystalAttack = hướng -1 trái / +1 phải
        public static event Action<Transform, Boss2Fx, Vector3, int> Fx;
        // true = chuyển nền trời sang cam đỏ (Người 2 nghe)
        public static event Action<bool> SkyBurning;
        public static void RaiseFx(Transform owner, Boss2Fx fx, Vector3 point, int value = 0) => Fx?.Invoke(owner, fx, point, value);
        public static void RaiseSkyBurning(bool on) => SkyBurning?.Invoke(on);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAll()
        {
            Fx = null;
            SkyBurning = null;
            CinematicChanged = null;
            InCinematic = false;
        }

        public static event Action<bool> CinematicChanged;
        public static bool InCinematic { get; private set; }
        public static void RaiseCinematic(bool on)
        {
            if (InCinematic == on) return;
            InCinematic = on;
            CinematicChanged?.Invoke(on);
        }
    }
}
