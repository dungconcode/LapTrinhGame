using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Underlab.Core;
using Underlab.Defense;
using Underlab.Mining;
using Underlab.Player;

namespace Underlab.Lab
{
    public interface IChemistryLabView
    {
        void Bind(LabStation station);
    }

    public enum ReactionState
    {
        Idle, InvalidRecipe, Ready, Reacting, TemperatureWarning, Completed, Failed, Cancelled
    }

    public enum ReactionFailure
    {
        UnsafeTemperature, ResourcesChanged
    }

    public partial class LabStation : MonoBehaviour
    {
        [SerializeField] private LabConfig config;
        [SerializeField] private LabHeatConfig heatConfig;
        private readonly Dictionary<AmmoType, Vector2> zones = new();
        public bool UsesHeatConfig => heatConfig;
        private Vector2 ActiveZone => heatConfig && zones.TryGetValue(SelectedAmmoType, out var zone)
            ? zone : new Vector2(CurrentRecipe.optimalTempMin, CurrentRecipe.optimalTempMax);
        public float ActiveOptimalMin => ActiveZone.x;
        public float ActiveOptimalMax => ActiveZone.y;
        [SerializeField] private ChemistryLabRecipeConfig recipeConfig;
        [SerializeField] private ChemistryLabUI chemistryLabUiPrefab;
        [Tooltip("Canvas ChemistryLabUI đặt sẵn trong Hierarchy của scene (ưu tiên dùng trực tiếp, không Instantiate lúc chạy).")]
        [SerializeField] private ChemistryLabUI sceneView;

        public static bool IsOpen { get; private set; }
        public float O2Liters { get; set; }
        internal void FillOxygen() => O2Liters = config.o2Capacity;
        public AmmoType SelectedAmmoType => CurrentRecipe?.ammoType ?? AmmoType.Normal;
        public ChemistryLabRecipeConfig.AmmoRecipeData CurrentRecipe { get; private set; }
        public bool RecipeValid => GetPreviewOutput() > 0;
        public float ReactionTemperature => (float)temperature;
        public bool IsReactionTemperatureReady => CurrentRecipe != null && Optimal &&
            ReactionTemperature >= CurrentRecipe.minTemperature && ReactionTemperature <= CurrentRecipe.maxTemperature;
        public float ReactionProgress { get; private set; }
        public int ReactionStage { get; private set; } = -1;
        public ReactionState State { get; private set; }

        public event Action<AmmoType> OnAmmoTypeChanged;
        public event Action OnIngredientsChanged;
        public event Action<bool> OnRecipeValidityChanged;
        public event Action<float> OnTemperatureChanged;
        public event Action<ReactionState> OnReactionStateChanged;
        public event Action<float> OnReactionProgressChanged;
        public event Action<int> OnReactionStageChanged;
        public event Action<AmmoType, int> OnReactionCompleted;
        public event Action<ReactionFailure> OnReactionFailed;

        private ResourceBank bank;
        private Turret turret;
        private DefenseShop shop;
        private PlayerController player;
        private Drill drill;
        private ChemistryLabUI view;
        private bool playerWasEnabled, drillWasEnabled;
        private bool sessionOpen, committing, changingView, viewWarningShown, advancing;
        private bool ownsRecipes, ownsConfig;
        private int[] amounts = Array.Empty<int>();
        private readonly Dictionary<ResourceType, int> oreCosts = new();
        private double temperature, elapsed, unsafeSeconds;
        private bool Running => State == ReactionState.Reacting || State == ReactionState.TemperatureWarning;
        private bool Available => isActiveAndEnabled && bank && turret && shop && (!player || !player.IsSpawning) && CanUseWorkbench;
        private bool CanUseWorkbench =>
#if UNITY_EDITOR
            editorTutorial ||
#endif
            (shop.Available && !turret.IsMounted);
        private bool CanEdit => sessionOpen && Available && !committing;
        // Tránh sai số 0,6f × 100 vượt 60 khi kéo thanh nhiệt tới đúng mép vùng tối ưu.
        private static float ToDegrees(float normalized) => (float)Math.Round(normalized * 100d, 4);
        private float OptimalMin => ToDegrees(ActiveOptimalMin);
        private float OptimalMax => ToDegrees(ActiveOptimalMax);
        private bool Optimal => ReactionTemperature >= OptimalMin && ReactionTemperature <= OptimalMax;

        // Tương thích biên dịch với các lớp Legacy và UI cũ.
        public int Mastery(string id) => 0;
        public void AddMastery(string id) { }
        public void Flash(bool success) { }

        private void Awake()
        {
            ownsConfig = !config;
            if (ownsConfig) config = ScriptableObject.CreateInstance<LabConfig>();
            if (!recipeConfig) recipeConfig = Resources.Load<ChemistryLabRecipeConfig>("ChemistryLabRecipes");
            ownsRecipes = !recipeConfig;
            if (ownsRecipes) recipeConfig = ChemistryLabRecipeConfig.CreateDefaults();
            O2Liters = config.o2Capacity * 0.5f;
            LoadRecipe(AmmoType.Acid);
        }

        private void Start()
        {
            bank = FindFirstObjectByType<ResourceBank>();
            turret = FindFirstObjectByType<Turret>();
            shop = FindFirstObjectByType<DefenseShop>();
            player = FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
            if (player) drill = player.GetComponent<Drill>();
            BindExistingSceneView();
        }

        private void BindExistingSceneView()
        {
            if (view) return;
            var existing = sceneView ? sceneView : GetComponentInChildren<ChemistryLabUI>(true);
            if (!existing)
            {
                foreach (var candidate in FindObjectsByType<ChemistryLabUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (candidate && candidate.gameObject.scene == gameObject.scene)
                    {
                        existing = candidate;
                        break;
                    }
                }
            }
            if (!existing || existing is not IChemistryLabView) return;

            view = existing;
            if (!sessionOpen) view.gameObject.SetActive(false);
            ((IChemistryLabView)view).Bind(this);
        }

        private void OnEnable()
        {
            GameEvents.PhaseChanged += OnPhaseChanged;
            GameEvents.PlayerAtBaseChanged += OnBaseChanged;
            GameEvents.BankChanged += OnBankChanged;
        }

        private void OnDisable()
        {
            GameEvents.PhaseChanged -= OnPhaseChanged;
            GameEvents.PlayerAtBaseChanged -= OnBaseChanged;
            GameEvents.BankChanged -= OnBankChanged;
            StopTutorialOverlay();
            SetOpen(false);
        }

        private void OnDestroy()
        {
            if (ownsRecipes) Destroy(recipeConfig);
            if (ownsConfig) Destroy(config);
        }

        private void OnPhaseChanged(GamePhase phase)
        {
            if (phase != GamePhase.Mining) SetOpen(false);
        }

        private void OnBaseChanged(bool atBase)
        {
            if (!atBase) SetOpen(false);
        }

        private void OnBankChanged(ResourceType type, int balance)
        {
            if (sessionOpen && !committing) InventoryChanged();
        }

        private void InventoryChanged()
        {
            RefreshState();
            OnIngredientsChanged?.Invoke();
        }

        private void Update()
        {
            if (TutorialInProgress)
            {
                if (Keyboard.current?.tKey.wasPressedThisFrame == true)
                {
                    if (TutorialStage == LabTutorialStage.OpenLab) SetOpen(true);
                    else if (TutorialStage == LabTutorialStage.Close) SetOpen(false);
                }
                if (Running) AdvanceReaction(Time.unscaledDeltaTime);
                return;
            }
            if (Time.timeScale == 0f) return;
            int before = GetOxygenUnits();
            O2Liters = Mathf.Min(config.o2Capacity, O2Liters + config.o2RegenPerSecond * Time.deltaTime);
            if (sessionOpen && !Available) SetOpen(false);
            if (Keyboard.current?.tKey.wasPressedThisFrame == true && (Available || sessionOpen))
                SetOpen(!sessionOpen);
            if (!sessionOpen) return;
            if (before != GetOxygenUnits()) InventoryChanged();
            AdvanceReaction(Time.deltaTime);
        }

        public void SetOpen(bool open)
        {
            if (!open && TutorialInProgress && TutorialStage != LabTutorialStage.Close) return;
            if (open == sessionOpen || (open && (IsOpen || !Available || changingView))) return;
            if (!open)
            {
                sessionOpen = IsOpen = false;
                if (player) player.enabled = playerWasEnabled;
                if (drill) drill.enabled = drillWasEnabled;
                if (view) view.gameObject.SetActive(false);
                if (Running) SetState(ReactionState.Cancelled);
                if (TutorialStage == LabTutorialStage.Close) FinishTutorial();
                return;
            }

            if (!view) BindExistingSceneView();
            if (!view)
            {
                var prefab = chemistryLabUiPrefab ? chemistryLabUiPrefab : Resources.Load<ChemistryLabUI>("ChemistryLabUI");
                if (!prefab || prefab is not IChemistryLabView)
                {
                    if (!viewWarningShown)
                        Debug.LogWarning("[Lab] Cần prefab ChemistryLabUI có IChemistryLabView.", this);
                    viewWarningShown = true;
                    return;
                }

                changingView = true;
                try
                {
                    view = Instantiate(prefab, transform);
                    view.gameObject.SetActive(false);
                    ((IChemistryLabView)view).Bind(this);
                }
                finally { changingView = false; }
                if (!Available) return;
            }

            sessionOpen = IsOpen = true;
            if (TutorialStage == LabTutorialStage.OpenLab) OpenTutorialRecipe();
            else if (heatConfig)
            {
                foreach (var type in new[] { AmmoType.Acid, AmmoType.Fire, AmmoType.Ice })
                {
                    zones.TryGetValue(type, out var previous);
                    zones[type] = heatConfig.Roll(type, previous);
                }
                ResetHeat();
                RefreshState(true);
            }
            shop.Open = false;
            if (player)
            {
                playerWasEnabled = player.enabled;
                player.enabled = false;
                if (player.Body) player.Body.linearVelocity = Vector2.zero;
            }
            if (drill)
            {
                drillWasEnabled = drill.enabled;
                drill.enabled = false;
            }
            RefreshState();
            if (sessionOpen) view.gameObject.SetActive(true);
        }

        public bool SelectAmmoType(AmmoType type)
        {
            if (TutorialInProgress || !CanEdit || Running || !LoadRecipe(type)) return false;
            RefreshState(true);
            OnAmmoTypeChanged?.Invoke(type);
            OnIngredientsChanged?.Invoke();
            OnRecipeValidityChanged?.Invoke(RecipeValid);
            OnTemperatureChanged?.Invoke(ReactionTemperature);
            OnReactionProgressChanged?.Invoke(ReactionProgress);
            OnReactionStageChanged?.Invoke(ReactionStage);
            return true;
        }

        private bool LoadRecipe(AmmoType type)
        {
            var recipe = recipeConfig.GetRecipe(type);
            if (recipe == null) return false;
            CurrentRecipe = recipe;
            amounts = new int[recipe.ingredients.Length];
            ResetHeat();
            ReactionProgress = 0f;
            ReactionStage = -1;
            return true;
        }

        private bool ValidIndex(int index) => index >= 0 && index < amounts.Length;
        public int GetIngredientAmount(int index) => ValidIndex(index) ? amounts[index] : 0;
        public int GetOreBalance(ResourceType type) => bank ? bank.Balance(type) : 0;
        public int GetAmmoCount(AmmoType type) => type == AmmoType.Normal ? int.MaxValue :
            turret && (uint)type < turret.Ammunition.Length ? turret.Ammunition[(int)type] : 0;

        public int GetAvailableIngredientUnits(int index)
        {
            if (!ValidIndex(index)) return 0;
            var ingredient = CurrentRecipe.ingredients[index];
            return ingredient.UsesOxygen ? GetOxygenUnits() : GetOreBalance(ingredient.BankResource);
        }

        public int GetOxygenUnits()
        {
            float litersPerUnit = recipeConfig ? recipeConfig.oxygenLitersPerUnit : 0f;
            return litersPerUnit > 0f
                ? (int)Math.Clamp(Math.Floor(O2Liters / (double)litersPerUnit), 0d, int.MaxValue)
                : 0;
        }

        public bool IncreaseIngredient(int index) =>
            ValidIndex(index) && amounts[index] < int.MaxValue && SetIngredientAmount(index, amounts[index] + 1);
        public bool DecreaseIngredient(int index) =>
            ValidIndex(index) && SetIngredientAmount(index, amounts[index] - 1);

        public bool SetIngredientAmount(int index, int amount)
        {
            if (!CanEdit || Running || !ValidIndex(index) || amount < 0 || amounts[index] == amount) return false;
            if (TutorialInProgress && (TutorialStage != LabTutorialStage.Mix || index != MixSlot ||
                amount != amounts[index] + 1 || amount > Required(index))) return false;
            bool wasValid = RecipeValid;
            amounts[index] = amount;
            CheckTutorialMix();
            RefreshState(true);
            OnIngredientsChanged?.Invoke();
            if (wasValid != RecipeValid) OnRecipeValidityChanged?.Invoke(RecipeValid);
            return true;
        }

        public int GetPreviewOutput()
        {
            if (CurrentRecipe == null || SelectedAmmoType == AmmoType.Normal || !CurrentRecipe.craftable || amounts.Length == 0)
                return 0;

            int batches = 0;
            for (int i = 0; i < amounts.Length; i++)
            {
                int required = CurrentRecipe.ingredients[i].requiredCount;
                if (required <= 0 || amounts[i] <= 0 || amounts[i] % required != 0) return 0;
                int count = amounts[i] / required;
                if (i == 0) batches = count;
                else if (count != batches) return 0;
            }

            int output = CurrentRecipe.outputPerBatch;
            return output > 0 && batches <= int.MaxValue / output ? batches * output : 0;
        }

        private bool CanPay(int output, out float oxygen)
        {
            oreCosts.Clear();
            oxygen = 0f;
            if (!bank || !turret || output <= 0 || turret.Ammunition[(int)SelectedAmmoType] > int.MaxValue - output)
                return false;

            for (int i = 0; i < amounts.Length; i++)
            {
                var ingredient = CurrentRecipe.ingredients[i];
                if (ingredient.UsesOxygen)
                {
                    if (!(recipeConfig.oxygenLitersPerUnit > 0f)) return false;
                    oxygen += amounts[i] * recipeConfig.oxygenLitersPerUnit;
                    continue;
                }

                var resource = ingredient.BankResource;
                oreCosts.TryGetValue(resource, out int previous);
                if (amounts[i] > bank.Balance(resource) - previous) return false;
                oreCosts[resource] = previous + amounts[i];
            }

            return oxygen <= O2Liters;
        }

        public bool CanStartReaction() => CanEdit && !Running && !advancing
            && (!TutorialInProgress || TutorialStage == LabTutorialStage.Craft)
            && State != ReactionState.Completed && MeetsStartConditions(GetPreviewOutput());

        private bool MeetsStartConditions(int output) =>
            output > 0 && IsReactionTemperatureReady
            && CurrentRecipe.reactionDuration > 0f && CanPay(output, out _);

        public bool IncreaseTemperature() => ChangeTemperature(CurrentRecipe?.heatIncreasePerClick ?? 0f);
        public bool DecreaseTemperature() => ChangeTemperature(-(CurrentRecipe?.heatDecreasePerClick ?? 0f));

        private bool ChangeTemperature(float delta) => SetReactionTemperature(ReactionTemperature + delta);

        private void ResetHeat()
        {
            temperature = ToDegrees(heatConfig && sessionOpen && CurrentRecipe.craftable
                ? TutorialInProgress ? heatConfig.tutorialStart : heatConfig.Initial(ActiveZone)
                : Mathf.Clamp01(CurrentRecipe.ambientTemp));
        }

        public bool SetReactionTemperature(float value)
        {
            if ((TutorialInProgress && !TutorialHeatEnabled) || !CanEdit ||
                CurrentRecipe == null || !CurrentRecipe.craftable || !float.IsFinite(value)) return false;
            float next = Mathf.Clamp(value, 0f, 100f);
            if (next == ReactionTemperature) return false;
            temperature = next;
            if (next >= CurrentRecipe.minTemperature && next <= CurrentRecipe.maxTemperature) unsafeSeconds = 0f;
            RefreshState(true);
            OnTemperatureChanged?.Invoke(ReactionTemperature);
            return true;
        }

        public bool StartReaction()
        {
            if (!CanStartReaction()) return false;
            elapsed = unsafeSeconds = ReactionProgress = 0f;
            ReactionStage = CurrentRecipe.processSteps.Length > 0 ? 0 : -1;
            SetState(ReactionState.Reacting);
            OnReactionProgressChanged?.Invoke(ReactionProgress);
            OnReactionStageChanged?.Invoke(ReactionStage);
            return true;
        }

        public bool CancelReaction()
        {
            if (TutorialInProgress || !Running || committing) return false;
            SetState(ReactionState.Cancelled);
            return true;
        }

        private void AdvanceReaction(float deltaTime)
        {
            if (!Running || deltaTime <= 0f) return;
            advancing = true;
            try { TickReaction(deltaTime); }
            finally { advancing = false; }
        }

        private void TickReaction(float deltaTime)
        {
            var recipe = CurrentRecipe;
            double before = temperature;
            double speed = recipe.reactionHeatDrift * 100f;
            temperature = Math.Clamp(before + speed * deltaTime, 0d, 100d);

            // Chỉ cộng phần thời gian thực sự nằm trong vùng tối ưu, kể cả khi nhiệt vượt ngưỡng giữa hai frame.
            double optimalTime = TimeInRange(before, speed, deltaTime, OptimalMin, OptimalMax);
            elapsed += optimalTime;
            if (recipe.reactionDuration - elapsed < 0.0001f) elapsed = recipe.reactionDuration;
            float progress = (float)(elapsed / recipe.reactionDuration);
            int stage = recipe.processSteps.Length == 0 ? -1 :
                Mathf.Min(Mathf.FloorToInt(progress * recipe.processSteps.Length), recipe.processSteps.Length - 1);
            bool progressChanged = progress != ReactionProgress;
            bool stageChanged = stage != ReactionStage;
            ReactionProgress = progress;
            ReactionStage = stage;

            if ((float)before != ReactionTemperature) OnTemperatureChanged?.Invoke(ReactionTemperature);
            if (!Running) return;
            if (progressChanged) OnReactionProgressChanged?.Invoke(ReactionProgress);
            if (!Running) return;
            if (stageChanged) OnReactionStageChanged?.Invoke(ReactionStage);
            if (!Running) return;
            if (progress >= 1f)
            {
                CompleteReaction();
                return;
            }

            bool safe = ReactionTemperature >= recipe.minTemperature && ReactionTemperature <= recipe.maxTemperature;
            if (safe) unsafeSeconds = 0f;
            else
            {
                double safeTime = TimeInRange(before, speed, deltaTime, recipe.minTemperature, recipe.maxTemperature);
                unsafeSeconds = safeTime > 0f ? deltaTime - safeTime : unsafeSeconds + deltaTime;
                if (unsafeSeconds >= Mathf.Max(0f, recipe.overheatGraceTime))
                {
                    FailReaction(ReactionFailure.UnsafeTemperature);
                    return;
                }
            }
            RefreshState();
        }

        private static double TimeInRange(double start, double speed, double delta, double min, double max)
        {
            if (speed == 0f) return start >= min && start <= max ? delta : 0f;
            // Nhiệt chạm 0 hoặc 100 sẽ dừng ở biên hiển thị.
            double enter = Math.Min((min - start) / speed, (max - start) / speed);
            double exit = (speed > 0f && max >= 100f) || (speed < 0f && min <= 0f)
                ? delta : Math.Max((min - start) / speed, (max - start) / speed);
            return Math.Max(0f, Math.Min(delta, exit) - Math.Max(0f, enter));
        }

        private void CompleteReaction()
        {
            if (!CanEdit) { CancelReaction(); return; }
            var type = SelectedAmmoType;
            int output = GetPreviewOutput();
            if (!CanPay(output, out float oxygen))
            {
                FailReaction(ReactionFailure.ResourcesChanged);
                return;
            }

            committing = true;
            try
            {
                // Công bố BankChanged sau khi cả quặng, bình oxy, đạn và trạng thái đã cập nhật.
                if (!bank.TrySpendBatch(oreCosts, () =>
                {
                    O2Liters -= oxygen;
                    turret.Ammunition[(int)type] += output;
                    Array.Clear(amounts, 0, amounts.Length);
                    State = ReactionState.Completed;
                }))
                {
                    FailReaction(ReactionFailure.ResourcesChanged);
                    return;
                }
                OnReactionStateChanged?.Invoke(State);
                OnIngredientsChanged?.Invoke();
                OnRecipeValidityChanged?.Invoke(false);
                OnReactionCompleted?.Invoke(type, output);
                if (TutorialStage == LabTutorialStage.Craft) TutorialStage = LabTutorialStage.Close;
            }
            finally { committing = false; }
        }

        private void FailReaction(ReactionFailure failure)
        {
            SetState(ReactionState.Failed);
            OnReactionFailed?.Invoke(failure);
            if (heatConfig && TutorialStage == LabTutorialStage.Craft)
            {
                TutorialStage = LabTutorialStage.Heat;
                ResetHeat();
                RefreshState(true);
                OnTemperatureChanged?.Invoke(ReactionTemperature);
            }
        }

        private void RefreshState(bool clearResult = false)
        {
            bool resetProgress = clearResult && State >= ReactionState.Completed;
            if (resetProgress)
            {
                elapsed = unsafeSeconds = ReactionProgress = 0f;
                ReactionStage = -1;
            }
            if (Running) SetState(Optimal ? ReactionState.Reacting : ReactionState.TemperatureWarning);
            else if (clearResult || State < ReactionState.Completed)
            {
                int output = GetPreviewOutput();
                SetState(CurrentRecipe == null || !CurrentRecipe.craftable ? ReactionState.Idle :
                    CanEdit && MeetsStartConditions(output) ? ReactionState.Ready : ReactionState.InvalidRecipe);
            }
            if (resetProgress)
            {
                OnReactionProgressChanged?.Invoke(ReactionProgress);
                OnReactionStageChanged?.Invoke(ReactionStage);
            }
        }

        private void SetState(ReactionState state)
        {
            if (State == state) return;
            State = state;
            OnReactionStateChanged?.Invoke(state);
        }
    }
}
