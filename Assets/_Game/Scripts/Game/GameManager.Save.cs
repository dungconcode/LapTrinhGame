using Underlab.Core;
using Underlab.Defense;
using Underlab.Lab;
using Underlab.Mining;
using Underlab.Player;
using UnityEngine;

namespace Underlab.Game
{
    public partial class GameManager
    {
        private TerrainGenerator terrain;
        private PlayerController player;
        private Carrier carrier;
        private DepositZone tutorialDeposit;
        private PlayerVitals vitals;
        private MiningUpgrades miningUpgrades;
        private DefenseShop saveShop;
        private Turret turret;
        private LiftSystem lift;
        private BlastMining blast;
        private LabStation lab;
        private GameSaveData defenseCheckpoint;
        private bool persistentRun, loadingScene;

        internal bool IsGameplayScene => SaveManager.IsGameplayScene(gameObject.scene.path);
        public string SaveError { get; private set; }

        private void InitializeSaveFlow()
        {
            if (!IsGameplayScene) return;
            // Điểm ghép scene lấy component, từng module tự đọc/khôi phục state của mình.
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                tutorialDeposit ??= root.GetComponentInChildren<DepositZone>(true);
                terrain ??= root.GetComponentInChildren<TerrainGenerator>(true);
                player ??= root.GetComponentInChildren<PlayerController>(true);
                miningUpgrades ??= root.GetComponentInChildren<MiningUpgrades>(true);
                turret ??= root.GetComponentInChildren<Turret>(true);
                lift ??= root.GetComponentInChildren<LiftSystem>(true);
                blast ??= root.GetComponentInChildren<BlastMining>(true);
                lab ??= root.GetComponentInChildren<LabStation>(true);
            }
            if (player)
            {
                carrier = player.GetComponent<Carrier>();
                vitals = player.GetComponent<PlayerVitals>();
            }
            saveShop = turret ? turret.shop : null;
            if (saveShop) saveShop.PurchaseCompleted += SavePurchase;
            if (lab) lab.TutorialCheckpoint += SaveLabTutorial;
        }

        internal bool ShowLabTutorialHint => lab && lab.TutorialInProgress && !LabStation.IsOpen;

        private void SaveLabTutorial()
        {
            if (persistentRun) SaveCheckpoint();
        }

        private bool SaveBindingsReady => terrain && player && carrier && vitals && miningUpgrades &&
            turret && saveShop && saveShop.bank && baseHealth && config && config.waves != null;

        private bool CanRestore(GameSaveData data) => SaveBindingsReady && data != null &&
            data.wave < config.waves.Length && terrain.CanLoad(data);

        private bool ApplyPendingRun()
        {
            if (!IsGameplayScene || Started) return false;
            var data = SaveManager.PendingLoad;
            bool newRun = SaveManager.PendingNewGame;
            if (data == null && !newRun)
            {
                // Play tr?c ti?p scene gameplay trong Editor ?? ki?m tra t?ng h? th?ng.
                StartRun();
                return true;
            }
            SaveManager.PendingLoad = null;
            SaveManager.PendingNewGame = false;
            if (newRun)
            {
                persistentRun = SaveBindingsReady;
                StartRun();
                SaveCheckpoint();
            }
            else if (CanRestore(data))
            {
                RestoreRun(data);
            }
            else SaveError = "Lượt chơi đã lưu không tương thích với scene hiện tại.";
            return true;
        }

        private void RestoreRun(GameSaveData data)
        {
            miningUpgrades.RestoreLevels(data.miningLevels);
            carrier.RestoreItems(data.carried);
            saveShop.RestoreLevels(data.shopLevels);
            saveShop.bank.RestoreBalances(data.bank);
            baseHealth.RestoreHealth(data.domeHp, data.domeMaxHp);
            // Cấp khiên lấy từ shopLevels, số phát còn lại lưu riêng; alpha khớp ngay.
            baseHealth.RestoreShield(saveShop.Level(UpgradeTreeIds.DomeShield), data.shieldCharges);
            turret.RestoreBuild(data.turretDamageLevel, data.turretRotationLevel, data.ammunition, data.selectedAmmo);
            // Save cũ không có terrainSurfaceY nên mặc định là mốc mặt đất cũ (Y = 0).
            Vector2 terrainShift = Vector2.up * (terrain.SurfaceY - data.terrainSurfaceY);
            if (lift) lift.RestoreStation(data.liftUnlocked, data.hasLift, data.liftPosition + terrainShift);
            if (blast) blast.RestoreCharges(data.bombs);
            if (lab)
            {
                lab.O2Liters = data.labOxygen;
                lab.RestoreTutorial(data.labTutorialStage, data.hasCompletedCraftingTutorial);
            }
            var position = player.transform.position;
            Vector2 restoredPosition = data.playerPosition;
            if (restoredPosition.y < data.terrainSurfaceY - .01f) restoredPosition += terrainShift;
            player.transform.position = new Vector3(restoredPosition.x, restoredPosition.y, position.z);
            player.Body.position = restoredPosition;
            player.Body.linearVelocity = data.playerVelocity;
            vitals.RestoreVitals(data.playerHp, data.playerOxygen, data.faintTime);
            var collider = player.GetComponent<Collider2D>();
            foreach (var savedDrop in data.drops)
            {
                var drop = savedDrop;
                if (drop.position.y < data.terrainSurfaceY) drop.position += terrainShift;
                OrePickup.Restore(drop, collider);
            }
            Physics2D.SyncTransforms();
            player.RefreshRestoredPose();
            if (Camera.main && Camera.main.TryGetComponent<CameraFollow>(out var cameraFollow))
                cameraFollow.SnapToTarget();

            Started = persistentRun = true;
            Wave = data.wave;
            Remaining = data.remaining;
            warned = false;
            Time.timeScale = EntryInProgress ? 0f : 1f;
            if (data.phase == GamePhase.Defense)
            {
                defenseCheckpoint = data;
                StartDefense();
            }
            else
            {
                SetPhase(GamePhase.Mining);
                GameEvents.RaiseWaveCountdown(Remaining);
            }
        }

        private GameSaveData CaptureRun(GamePhase phase)
        {
            var data = new GameSaveData
            {
                version = GameSaveData.CurrentVersion,
                scene = gameObject.scene.path,
                phase = phase,
                wave = Wave,
                remaining = Remaining,
                terrainSurfaceY = terrain.SurfaceY,
                playerPosition = player.transform.position,
                playerVelocity = player.Body.linearVelocity,
                playerHp = vitals.Hp,
                playerOxygen = vitals.Oxygen,
                faintTime = vitals.FaintTime,
                domeHp = baseHealth.Current,
                domeMaxHp = baseHealth.Maximum,
                shieldCharges = baseHealth.ShieldCharges,
                bank = saveShop.bank.CaptureBalances(),
                drops = OrePickup.Capture(gameObject.scene),
                shopLevels = saveShop.CaptureLevels(),
                miningLevels = miningUpgrades.CaptureLevels(),
                ammunition = (int[])turret.Ammunition.Clone(),
                selectedAmmo = turret.Selected,
                turretDamageLevel = turret.DamageLevel,
                turretRotationLevel = turret.RotationLevel,
                liftUnlocked = lift && lift.Unlocked,
                hasLift = lift && lift.HasStation,
                liftPosition = lift ? lift.StationPosition : Vector2.zero,
                bombs = blast ? blast.SaveCharges : 0,
                labOxygen = lab ? lab.O2Liters : 0f,
                hasCompletedCraftingTutorial = lab && lab.HasCompletedCraftingTutorial,
                labTutorialStage = lab ? (int)lab.TutorialStage : 0
            };
            data.carried = new int[data.bank.Length];
            for (int i = 0; i < data.carried.Length; i++) data.carried[i] = carrier.Get((ResourceType)i);
            if (lift) lift.IncludeTransitInSave(data.bank);
            terrain.CaptureMap(data);
            return data;
        }

        private bool SaveCheckpoint()
        {
            if (!persistentRun || !Started || Phase >= GamePhase.Victory) return false;
            var data = Phase == GamePhase.Defense ? defenseCheckpoint : CaptureRun(GamePhase.Mining);
            bool success = SaveManager.SaveGame(data);
            SaveError = success ? null : "Không thể lưu lượt chơi.";
            return success;
        }

        private void SavePurchase() => SaveCheckpoint();

        public bool CanSaveAndQuit => persistentRun && Paused && Phase < GamePhase.Victory;

        public void SaveAndQuit()
        {
            if (!CanSaveAndQuit || loadingScene || !SaveCheckpoint()) return;
            LoadMenu();
        }

        private void OnApplicationQuit()
        {
            // Save & Quit đã ghi xong. Không ghi lại từ scene đang được tháo.
            if (!loadingScene && persistentRun && Phase < GamePhase.Victory) SaveCheckpoint();
        }
    }
}
