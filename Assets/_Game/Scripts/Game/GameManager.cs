using Underlab.Core;
using Underlab.Defense;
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
        internal System.Func<bool> ClosePauseSettings { get; set; }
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
            Time.timeScale = 1;
        }
        private void Start()
        {
            if (!Started) Time.timeScale = 0;
            AudioListener.pause = false;
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetInt("underlab.audio.master", 10) / 10f);
            InitializeSaveFlow();
        }
        public void StartRun()
        {
            if (Started) return;
            Time.timeScale = 1;
            Started = true;
            Wave = 0;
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
            if (!Started || Phase != GamePhase.Mining || Paused) return;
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
            SetPhase(GamePhase.Defense); GameEvents.RaiseWaveStarted(Wave + 1); spawner.Begin(Wave);
        }
        private void Update()
        {
            if (loadingScene || ApplyPendingRun()) return;
            if (Started && !Paused && Phase == GamePhase.Mining && lab &&
                (!tutorialDeposit || !tutorialDeposit.IsDepositing)) lab.TryBeginCraftingTutorial();
            if (lab && lab.TutorialInProgress) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && Started && Phase < GamePhase.Victory &&
                (!Paused || ClosePauseSettings?.Invoke() != true)) TogglePause();
            if (!Started || Paused) return;
            if (Phase == GamePhase.Mining)
            {
                Remaining = Mathf.Max(0, Remaining - Time.deltaTime); GameEvents.RaiseWaveCountdown(Remaining);
                if (!warned && Remaining <= config.warningSeconds) { warned = true; GameEvents.RaiseWaveWarning(Wave + 1); }
                if (Remaining <= 0) BeginWave();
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
        public void TogglePause() { Paused = !Paused; Time.timeScale = Paused ? 0 : 1; AudioListener.pause = Paused; }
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
