using Underlab.Core;
using Underlab.Defense;
using Underlab.Lab;
using Underlab.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Underlab.Game
{
    public partial class GameManager : MonoBehaviour
    {
        public WaveConfig config;
        public WaveSpawner spawner;
        public BaseHealth baseHealth;
        public GamePhase Phase { get; private set; }
        public int Wave { get; private set; }
        public float Remaining { get; private set; }
        public bool Started { get; private set; }
        public bool Paused { get; private set; }
        /// <summary>Đồng hồ wave đứng yên khi đang mở cây nâng cấp (E), phòng lab (T) hoặc tạm dừng.</summary>
        public bool WaveTimerFrozen => EntryInProgress || Paused || LabStation.IsOpen || (shop && shop.Open);
        internal System.Func<bool> ClosePauseSettings { get; set; }
        private DefenseShop shop;
        private PlayerSpawnIntro playerIntro;
        internal bool PlayerSpawning => playerIntro && playerIntro.Playing;
        private bool warned;
        private void OnEnable()
        {
            GameEvents.BaseHpChanged += OnHealth;
        }
        private void OnDisable()
        {
            GameEvents.BaseHpChanged -= OnHealth;
            if (lab) lab.TutorialCheckpoint -= SaveLabTutorial;
            if (saveShop) saveShop.PurchaseCompleted -= SavePurchase;
            if (EntryInProgress && playerIntro) playerIntro.Cancel();
            ReleaseEntryUi();
            Time.timeScale = 1;
        }
        private void Start()
        {
            shop = GetComponent<DefenseShop>();
            if (!Started) Time.timeScale = 0;
            AudioListener.pause = false;
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetInt("underlab.audio.master", 10) / 10f);
            InitializeSaveFlow();
            LockEntryUi();
        }
        public void StartRun()
        {
            if (Started) return;
            Time.timeScale = EntryInProgress ? 0f : 1f;
            Started = true;
            Wave = 0;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                playerIntro = root.GetComponentInChildren<PlayerSpawnIntro>();
                if (!playerIntro) continue;
                if (EntryInProgress) playerIntro.Prepare();
                else playerIntro.Play();
                break;
            }
            if (IsGameplayScene && lab) lab.BeginTutorial();
            Mining();
        }
        private void Mining()
        {
            Remaining = config.waves[Wave].miningSeconds; warned = false;
            SetPhase(GamePhase.Mining); GameEvents.RaiseWaveCountdown(Remaining);
        }
        public void BeginWave()
        {
            if (!Started || Phase != GamePhase.Mining || Paused || EntryInProgress || PlayerSpawning) return;
            Remaining = 0; GameEvents.RaiseWaveCountdown(0);
            if (persistentRun)
            {
                defenseCheckpoint = CaptureRun(GamePhase.Defense);
                if (!SaveManager.SaveGame(defenseCheckpoint)) SaveError = "Không thể lưu mốc đầu wave.";
            }
            StartDefense();
        }
        private void StartDefense()
        {
            SetPhase(GamePhase.Defense); GameEvents.RaiseWaveStarted(Wave + 1); spawner.Begin(Wave, IsGameplayScene);
        }
        private void Update()
        {
            if (loadingScene || ApplyPendingRun() || EntryInProgress) return;
            if (Started && !Paused && !PlayerSpawning && Phase == GamePhase.Mining && lab &&
                (!tutorialDeposit || !tutorialDeposit.IsDepositing)) lab.TryBeginCraftingTutorial();
            if (lab && lab.TutorialInProgress) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && Started && Phase < GamePhase.Victory &&
                (!Paused || ClosePauseSettings?.Invoke() != true)) TogglePause();
            if (!Started || Paused || PlayerSpawning) return;
            if (Phase == GamePhase.Mining)
            {
                // Chỉ dừng đồng hồ, không đụng timeScale để phản ứng trong lab vẫn chạy.
                // Vẫn phát WaveCountdown để HUD và bảng lab hiện đúng số giây đang dừng.
                bool frozen = WaveTimerFrozen;
                if (!frozen) Remaining = Mathf.Max(0, Remaining - Time.deltaTime);
                GameEvents.RaiseWaveCountdown(Remaining);
                if (!frozen)
                {
                    if (!warned && Remaining <= config.warningSeconds) { warned = true; GameEvents.RaiseWaveWarning(Wave + 1); }
                    if (Remaining <= 0) BeginWave();
                }
            }
            else if (Phase == GamePhase.Defense && !spawner.Spawning && spawner.pool.Alive == 0)
            {
                GameEvents.RaiseWaveCleared(Wave + 1);
                if (++Wave >= config.waves.Length) Finish(GamePhase.Victory);
                else
                {
                    Mining();
                    defenseCheckpoint = null;
                    if (persistentRun) SaveCheckpoint();
                }
            }
#if UNITY_EDITOR
            var k = Keyboard.current;
            if (k == null) return;
            if (k.f1Key.wasPressedThisFrame)
                foreach (ResourceType t in System.Enum.GetValues(typeof(ResourceType)))
                    if (t != ResourceType.Ice) GameEvents.RaiseResourcesDeposited(t, 10);
            if (k.f2Key.wasPressedThisFrame) BeginWave();
            if (k.f3Key.wasPressedThisFrame) baseHealth.Restore();
            if (k.f4Key.wasPressedThisFrame && Phase < GamePhase.Victory) { spawner.Stop(); Wave = config.waves.Length - 1; Mining(); BeginWave(); }
            // F5: ở wave cuối bỏ qua mini boss (vẫn nhận thưởng) và sinh Boss 2 ngay.
            if (k.f5Key.wasPressedThisFrame && Wave == config.waves.Length - 1 && Phase < GamePhase.Victory)
            {
                if (Phase == GamePhase.Mining) BeginWave();
                if (Phase == GamePhase.Defense) spawner.DebugSkipToBoss2(Wave);
            }
#endif
        }
        private void OnHealth(int hp, int max)
        {
            if (!loadingScene && Started && hp <= 0 && Phase < GamePhase.Victory)
                Finish(GamePhase.GameOver);
        }
        private void Finish(GamePhase result)
        {
            if (persistentRun && !SaveManager.DeleteSave()) SaveError = "Không thể xóa lượt chơi đã kết thúc.";
            persistentRun = false;
            defenseCheckpoint = null;
            spawner.Stop();
            SetPhase(result);
            Time.timeScale = 0;
        }
        private void SetPhase(GamePhase phase) { Phase = phase; GameEvents.RaisePhaseChanged(phase); }
        public void TogglePause()
        {
            if (EntryInProgress || PlayerSpawning) return;
            Paused = !Paused;
            Time.timeScale = Paused ? 0f : 1f;
            AudioListener.pause = Paused;
        }
        internal void ReturnToMenu()
        {
            if (loadingScene) return;
            if (CanSaveAndQuit) { SaveAndQuit(); return; }
            LoadMenu();
        }

        private void LoadMenu()
        {
            loadingScene = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SaveManager.LoadScene(SaveManager.MenuScene);
        }
        public void Restart()
        {
            loadingScene = true;
            SaveManager.LoadScene(IsGameplayScene ? SaveManager.MenuScene : gameObject.scene.path);
        }
    }
}
