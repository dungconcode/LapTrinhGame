using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Underlab.Core;
using Underlab.UI;

namespace Underlab.Lab
{
    /// <summary>
    /// Giao diện chính Trạm Trộn (ChemistryLabUI.prefab).
    /// Kết hợp bố cục ý tưởng gốc + phong cách Kim loại HP & Sổ công thức giấy + logic LabStation.
    /// Triển khai IChemistryLabView theo ChemistryLab_API_Contract.md:
    /// KHÔNG tự tính công thức, KHÔNG tự trừ tài nguyên, KHÔNG tự chạy logic nhiệt.
    /// Giữ nguyên FormulaTarget, RatioTarget, IngredientTarget, CraftTarget, CloseTarget cho phần hướng dẫn.
    /// </summary>
    public class ChemistryLabUI : MonoBehaviour, IChemistryLabView
    {
        [Header("Visual Controller")]
        [SerializeField] private ChemistryLabVisualController visualController;

        [Header("Top Resource Bar & Mining Timer")]
        [SerializeField] private TextMeshProUGUI sulfurCountText;
        [SerializeField] private TextMeshProUGUI oxygenCountText;
        [SerializeField] private TextMeshProUGUI waterCountText;
        [SerializeField] private TextMeshProUGUI magnesiumCountText;
        [SerializeField] private TextMeshProUGUI kclCountText;
        [SerializeField] private TextMeshProUGUI catalystCountText;
        [SerializeField] private TextMeshProUGUI miningTimerText;
        [SerializeField] private Button closeButton;

        [Header("Left Ammo Tabs (4 loại đạn)")]
        [SerializeField] private LabAmmoTab[] ammoTabs = new LabAmmoTab[4];

        [Header("Center Workbench Ingredients")]
        [SerializeField] private LabIngredientSlot[] ingredientSlots = new LabIngredientSlot[3];
        [SerializeField] private GameObject normalAmmoNotice;

        [Header("Right Dossier Info Panel (Nền giấy)")]
        [SerializeField] private Image infoAmmoIcon;
        [SerializeField] private TextMeshProUGUI infoAmmoName;
        [SerializeField] private TextMeshProUGUI infoFormulaText;
        [SerializeField] private TextMeshProUGUI infoRatioText;
        [SerializeField] private TextMeshProUGUI infoEffectText;
        [SerializeField] private TextMeshProUGUI infoReactorImpactText;
        [SerializeField] private TextMeshProUGUI infoCurrentAmmoText;

        [Header("Lower Process & Result Panels")]
        [SerializeField] private LabReactionProcess reactionProcess;
        [SerializeField] private LabResultPanel resultPanel;
        [SerializeField] private Image flashOverlay;

        private LabStation station;
        private bool subscribed;
        private float heaterPulseUntil;
        private float coolerPulseUntil;
        private float flashUntil;
        private string transientStatus;
        private Color transientColor = Color.white;
        private float transientUntil;

        private static readonly AmmoType[] TabOrder = { AmmoType.Normal, AmmoType.Acid, AmmoType.Fire, AmmoType.Ice };
        private static readonly string[] TabLabels = { "Đạn thường", "Đạn Axit", "Đạn Lửa", "Đạn Băng" };
        private static readonly string[] TabIcons = { "Ammo_Normal", "Ammo_Acid", "Ammo_Fire", "Ammo_Ice" };

        private void Awake()
        {
            // Đảm bảo mọi TMP trong prefab dùng GameFonts.MainTMP (đủ dấu tiếng Việt & mũi tên →)
            var font = GameFonts.MainTMP;
            if (font != null)
                foreach (var tmp in GetComponentsInChildren<TextMeshProUGUI>(true))
                    tmp.font = font;
        }

        public void Bind(LabStation owner)
        {
            if (station == owner && station != null) return;
            UnsubscribeStation();
            station = owner;

            if (closeButton)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(() => station?.SetOpen(false));
            }

            if (reactionProcess)
            {
                reactionProcess.BindCatalystToggle(OnCatalystToggleClicked);
                if (reactionProcess.TemperatureBar)
                    reactionProcess.TemperatureBar.BindControls(OnHeatUpClicked, OnCoolDownClicked,
                        temperature => station?.SetReactionTemperature(temperature));
            }

            if (resultPanel)
            {
                resultPanel.BindAction(OnActionButtonClicked);
                resultPanel.BindClear(OnClearIngredientsClicked);
            }

            BindTabs();

            if (isActiveAndEnabled && station != null)
            {
                SubscribeStation();
                RefreshAllFromSnapshot();
            }
        }

        private void OnEnable()
        {
            GameEvents.WaveCountdown += OnWaveCountdown;
            GameEvents.BankChanged += OnBankChanged;
            if (station != null)
            {
                SubscribeStation();
                RefreshAllFromSnapshot();
            }
        }

        private void OnDisable()
        {
            GameEvents.WaveCountdown -= OnWaveCountdown;
            GameEvents.BankChanged -= OnBankChanged;
            UnsubscribeStation();
            if (visualController) visualController.StopAllVisuals();
        }

        private void SubscribeStation()
        {
            if (subscribed || station == null) return;
            station.OnAmmoTypeChanged += HandleAmmoTypeChanged;
            station.OnIngredientsChanged += HandleIngredientsChanged;
            station.OnRecipeValidityChanged += HandleRecipeValidityChanged;
            station.OnTemperatureChanged += HandleTemperatureChanged;
            station.OnCatalystChanged += HandleCatalystChanged;
            station.OnReactionStateChanged += HandleReactionStateChanged;
            station.OnReactionProgressChanged += HandleReactionProgressChanged;
            station.OnReactionStageChanged += HandleReactionStageChanged;
            station.OnReactionCompleted += HandleReactionCompleted;
            station.OnReactionFailed += HandleReactionFailed;
            subscribed = true;
        }

        private void UnsubscribeStation()
        {
            if (!subscribed || station == null) return;
            station.OnAmmoTypeChanged -= HandleAmmoTypeChanged;
            station.OnIngredientsChanged -= HandleIngredientsChanged;
            station.OnRecipeValidityChanged -= HandleRecipeValidityChanged;
            station.OnTemperatureChanged -= HandleTemperatureChanged;
            station.OnCatalystChanged -= HandleCatalystChanged;
            station.OnReactionStateChanged -= HandleReactionStateChanged;
            station.OnReactionProgressChanged -= HandleReactionProgressChanged;
            station.OnReactionStageChanged -= HandleReactionStageChanged;
            station.OnReactionCompleted -= HandleReactionCompleted;
            station.OnReactionFailed -= HandleReactionFailed;
            subscribed = false;
        }

        private void BindTabs()
        {
            for (int i = 0; i < ammoTabs.Length; i++)
            {
                var tab = ammoTabs[i];
                if (!tab) continue;
                tab.gameObject.SetActive(i < TabOrder.Length);
                if (i >= TabOrder.Length) continue;
                Sprite icon = visualController ? visualController.GetSprite(TabIcons[i]) : null;
                tab.Bind(TabOrder[i], TabLabels[i], icon, OnAmmoTabClicked);
            }
        }

        // --- UI Commands -> Backend API ---

        private void OnAmmoTabClicked(AmmoType type)
        {
            station?.SelectAmmoType(type);
        }

        private void OnHeatUpClicked()
        {
            if (station != null && station.IncreaseTemperature())
                heaterPulseUntil = Time.time + 0.5f;
        }

        private void OnCoolDownClicked()
        {
            if (station != null && station.DecreaseTemperature())
                coolerPulseUntil = Time.time + 0.5f;
        }

        private void OnCatalystToggleClicked()
        {
            if (station == null) return;
            station.SetCatalystEnabled(!station.CatalystEnabled);
        }

        private void OnClearIngredientsClicked()
        {
            if (station == null || station.CurrentRecipe == null || IsRunningState(station.State)) return;
            int count = station.CurrentRecipe.ingredients != null ? station.CurrentRecipe.ingredients.Length : 0;
            for (int i = 0; i < count; i++)
                station.SetIngredientAmount(i, 0);
        }

        private void OnActionButtonClicked()
        {
            if (station == null) return;
            if (IsRunningState(station.State))
                station.CancelReaction();
            else
                station.StartReaction();
        }

        // --- Backend Events -> UI Updates ---

        private void OnWaveCountdown(float remainingSeconds)
        {
            if (!miningTimerText) return;
            int total = Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds));
            int mins = total / 60;
            int secs = total % 60;
            miningTimerText.text = $"{mins:00}:{secs:00}";
            miningTimerText.color = remainingSeconds <= 15f
                ? new Color32(245, 144, 154, 255)
                : new Color32(70, 216, 230, 255);
        }

        private void OnBankChanged(ResourceType type, int balance)
        {
            RefreshResourceBar();
        }

        private void HandleAmmoTypeChanged(AmmoType type)
        {
            transientUntil = 0f;
            RefreshAllFromSnapshot();
        }

        private void HandleIngredientsChanged()
        {
            RefreshResourceBar();
            RefreshIngredientSlots();
            RefreshResultAndVisuals();
        }

        private void HandleRecipeValidityChanged(bool valid)
        {
            RefreshResultAndVisuals();
        }

        private void HandleTemperatureChanged(float temp0To100)
        {
            if (reactionProcess && reactionProcess.TemperatureBar)
                reactionProcess.TemperatureBar.SetTemperature(temp0To100);
            RefreshResultAndVisuals();
        }

        private void HandleCatalystChanged(bool enabled)
        {
            if (reactionProcess)
                reactionProcess.SetCatalystState(enabled, !IsRunningState(station.State));
            RefreshResultAndVisuals();
        }

        private void HandleReactionStateChanged(ReactionState state)
        {
            bool running = IsRunningState(state);
            SetEditingInteractable(!running);

            if (state == ReactionState.Cancelled)
                ShowTransientStatus("Đã dừng phản ứng.", new Color32(247, 202, 114, 255));

            RefreshResultAndVisuals();
        }

        private void HandleReactionProgressChanged(float progress01)
        {
            RefreshResultPanel();
        }

        private void HandleReactionStageChanged(int stageIndex)
        {
            if (reactionProcess && station != null)
                reactionProcess.SetActiveStage(stageIndex, IsRunningState(station.State));
        }

        private void HandleReactionCompleted(AmmoType type, int addedCount)
        {
            if (visualController) visualController.PlaySuccessVisual();
            TriggerFlash(true);
            string ammoName = station?.CurrentRecipe?.displayName ?? type.ToString();
            ShowTransientStatus($"Hoàn thành! +{addedCount} {ammoName}", new Color32(105, 224, 96, 255));
            RefreshResourceBar();
            RefreshInfoAmmoStock();
            RefreshResultPanel();
        }

        private void HandleReactionFailed(ReactionFailure failure)
        {
            if (visualController) visualController.PlayFailVisual();
            TriggerFlash(false);
            string msg = failure == ReactionFailure.UnsafeTemperature
                ? "Nhiệt độ vượt giới hạn an toàn! Phản ứng thất bại."
                : "Tài nguyên thay đổi khi đang phản ứng! Phản ứng thất bại.";
            ShowTransientStatus(msg, new Color32(245, 144, 154, 255));
            RefreshResultAndVisuals();
        }

        // --- Snapshot Rendering ---

        private void RefreshAllFromSnapshot()
        {
            if (station == null || station.CurrentRecipe == null) return;
            var recipe = station.CurrentRecipe;
            bool running = IsRunningState(station.State);

            // Left sidebar 4 tabs
            for (int i = 0; i < ammoTabs.Length; i++)
            {
                if (!ammoTabs[i]) continue;
                ammoTabs[i].SetSelected(ammoTabs[i].AmmoType == station.SelectedAmmoType);
                ammoTabs[i].SetInteractable(!running);
            }

            // Workbench ingredient slots
            int ingCount = recipe.ingredients != null ? recipe.ingredients.Length : 0;
            if (normalAmmoNotice) normalAmmoNotice.SetActive(ingCount == 0);
            for (int i = 0; i < ingredientSlots.Length; i++)
            {
                var slot = ingredientSlots[i];
                if (!slot) continue;
                bool active = i < ingCount;
                slot.gameObject.SetActive(active);
                if (!active) continue;

                var ing = recipe.ingredients[i];
                int capturedIdx = i;
                Sprite jarSpr = visualController ? visualController.GetSprite(ing.containerSpriteName) : null;
                slot.Bind(
                    ing.symbol,
                    jarSpr,
                    () => station?.IncreaseIngredient(capturedIdx),
                    () => station?.DecreaseIngredient(capturedIdx));
            }

            // Right Dossier Panel (Sổ công thức nền giấy)
            if (infoAmmoIcon)
            {
                infoAmmoIcon.sprite = visualController ? visualController.GetSprite(recipe.ammoSpriteName) : null;
                infoAmmoIcon.enabled = infoAmmoIcon.sprite != null;
            }
            if (infoAmmoName) infoAmmoName.text = recipe.displayName;
            if (infoFormulaText) infoFormulaText.text = recipe.formulaText;
            if (infoRatioText) infoRatioText.text = recipe.ratioText;
            if (infoEffectText) infoEffectText.text = recipe.effectText;
            if (infoReactorImpactText) infoReactorImpactText.text = recipe.reactorImpactText;
            RefreshInfoAmmoStock();

            // Reaction Process & Temperature Bar
            if (reactionProcess)
            {
                Sprite catSpr = visualController ? visualController.GetSprite("Resource_Catalyst") : null;
                Sprite[] catAnim = visualController ? visualController.GetAnim("Anim_Catalyst_Glow") : null;
                reactionProcess.DisplayRecipe(recipe, k => visualController ? visualController.GetSprite(k) : null, catSpr, catAnim);
                reactionProcess.SetCatalystState(station.CatalystEnabled, !running);
                reactionProcess.SetActiveStage(station.ReactionStage, running);
                if (reactionProcess.TemperatureBar)
                {
                    reactionProcess.TemperatureBar.SetTemperature(station.ReactionTemperature);
                    reactionProcess.TemperatureBar.SetInteractable(recipe.craftable);
                }
            }

            RefreshResourceBar();
            RefreshIngredientSlots();
            RefreshResultAndVisuals();
        }

        private void RefreshResourceBar()
        {
            if (station == null) return;
            if (sulfurCountText) sulfurCountText.text = station.GetOreBalance(ResourceType.Sulfur).ToString();
            if (oxygenCountText) oxygenCountText.text = $"{station.GetOxygenUnits()}";
            if (waterCountText) waterCountText.text = station.GetOreBalance(ResourceType.Water).ToString();
            if (magnesiumCountText) magnesiumCountText.text = station.GetOreBalance(ResourceType.Magnesium).ToString();
            if (kclCountText) kclCountText.text = station.GetOreBalance(ResourceType.KCl).ToString();
            if (catalystCountText) catalystCountText.text = "V<sub>2</sub>O<sub>5</sub>";
        }

        private void RefreshIngredientSlots()
        {
            if (station == null || station.CurrentRecipe == null) return;
            var recipe = station.CurrentRecipe;
            int ingCount = recipe.ingredients != null ? recipe.ingredients.Length : 0;
            bool canEdit = !IsRunningState(station.State);

            for (int i = 0; i < ingredientSlots.Length && i < ingCount; i++)
            {
                if (!ingredientSlots[i]) continue;
                ingredientSlots[i].SetAmounts(
                    station.GetIngredientAmount(i),
                    station.GetAvailableIngredientUnits(i),
                    canEdit);
            }
        }

        private void RefreshInfoAmmoStock()
        {
            if (!infoCurrentAmmoText || station == null || station.CurrentRecipe == null) return;
            var recipe = station.CurrentRecipe;
            // Màu mực tối dễ đọc trên nền giấy Sổ công thức (#E4D7BC)
            infoCurrentAmmoText.text = recipe.craftable
                ? $"Đang có trong pháo: <color=#8A4B08><b>{station.GetAmmoCount(recipe.ammoType)} viên</b></color>"
                : "Đạn pháo mặc định: <color=#135A6B><b>Vô hạn</b></color>";
        }

        private void RefreshResultAndVisuals()
        {
            RefreshResultPanel();
            RefreshReactorVisual();
        }

        private void RefreshResultPanel()
        {
            if (!resultPanel || station == null || station.CurrentRecipe == null) return;
            var recipe = station.CurrentRecipe;
            bool running = IsRunningState(station.State);
            int previewOutput = station.GetPreviewOutput();

            bool hasAnySelected = false;
            int ingCount = recipe.ingredients != null ? recipe.ingredients.Length : 0;
            for (int i = 0; i < ingCount; i++)
                if (station.GetIngredientAmount(i) > 0) { hasAnySelected = true; break; }
            resultPanel.SetClearInteractable(!running && recipe.craftable && hasAnySelected && !station.TutorialInProgress);

            Sprite ammoSpr = visualController ? visualController.GetSprite(recipe.ammoSpriteName) : null;
            resultPanel.SetOutput(ammoSpr, recipe.displayName, previewOutput, recipe.craftable);

            var tempState = reactionProcess && reactionProcess.TemperatureBar
                ? reactionProcess.TemperatureBar.CurrentState
                : ReactionTempState.Valid;

            string statusMsg;
            Color statusCol;

            if (station.State == ReactionState.TemperatureWarning)
            {
                statusMsg = tempState == ReactionTempState.Overheat
                    ? "Cảnh báo: Quá nhiệt! Giảm nhiệt ngay!"
                    : "Cảnh báo: Nhiệt quá thấp! Tăng nhiệt ngay!";
                statusCol = tempState == ReactionTempState.Overheat ? new Color32(245, 144, 154, 255) : new Color32(70, 216, 230, 255);
            }
            else if (station.State == ReactionState.Reacting)
            {
                statusMsg = "Đang phản ứng...";
                statusCol = new Color32(105, 224, 96, 255);
            }
            else if (station.State >= ReactionState.Completed && Time.time < transientUntil)
            {
                statusMsg = transientStatus;
                statusCol = transientColor;
            }
            else if (!recipe.craftable)
            {
                statusMsg = "Đạn tiêu chuẩn luôn sẵn sàng (vô hạn)";
                statusCol = new Color32(70, 216, 230, 255);
            }
            else if (station.State == ReactionState.Completed)
            {
                statusMsg = "Phản ứng hoàn thành. Chọn nguyên liệu cho mẻ mới.";
                statusCol = new Color32(105, 224, 96, 255);
            }
            else if (station.TutorialStage == LabTutorialStage.ReadFormula && station.SelectedAmmoType == AmmoType.Acid)
            {
                statusMsg = "Đọc tỷ lệ trong Sổ công thức và xác nhận trước khi pha.";
                statusCol = new Color32(247, 202, 114, 255);
            }
            else if (station.CanStartReaction())
            {
                statusMsg = "Sẵn sàng phản ứng!";
                statusCol = new Color32(105, 224, 96, 255);
            }
            else if (!station.RecipeValid)
            {
                statusMsg = "Chọn đúng tỉ lệ nguyên liệu để chế tạo";
                statusCol = new Color32(247, 202, 114, 255);
            }
            else if (recipe.requiresCatalyst && !station.CatalystEnabled)
            {
                statusMsg = "Cần gắn xúc tác V<sub>2</sub>O<sub>5</sub> để phản ứng";
                statusCol = new Color(0.84f, 0.65f, 1f);
            }
            else if (!station.IsReactionTemperatureReady)
            {
                bool tooHot = station.ReactionTemperature > Mathf.Min(recipe.optimalTempMax * 100f, recipe.maxTemperature);
                statusMsg = tooHot
                    ? "Nhiệt quá cao — giảm nhiệt vào vùng Tối ưu"
                    : "Nhiệt quá thấp — tăng nhiệt vào vùng Tối ưu";
                statusCol = tooHot ? new Color32(245, 144, 154, 255) : new Color32(70, 216, 230, 255);
            }
            else
            {
                statusMsg = "Chưa thể bắt đầu phản ứng";
                for (int i = 0; i < recipe.ingredients.Length; i++)
                {
                    int selected = station.GetIngredientAmount(i);
                    int available = station.GetAvailableIngredientUnits(i);
                    if (selected <= available) continue;
                    statusMsg = $"Thiếu {recipe.ingredients[i].displayName}: có {available}, cần {selected}";
                    break;
                }
                statusCol = new Color32(245, 144, 154, 255);
            }

            resultPanel.SetProgress(station.ReactionProgress, recipe.craftable ? recipe.reactionDuration : 0f, statusMsg, statusCol);
            resultPanel.SetButtonState(running, station.CanStartReaction(), recipe.craftable ? null : "VÔ HẠN");
        }

        // Giữ nguyên 5 target cho TutorialOverlayController
        internal RectTransform FormulaTarget => infoFormulaText.rectTransform;
        internal RectTransform RatioTarget => infoRatioText.rectTransform;
        internal RectTransform IngredientTarget(int index) => ingredientSlots[index].PlusTarget;
        internal RectTransform CraftTarget => resultPanel.CraftTarget;
        internal RectTransform CloseTarget => (RectTransform)closeButton.transform;

        private void RefreshReactorVisual()
        {
            if (!visualController || station == null || station.CurrentRecipe == null) return;
            var tempState = reactionProcess && reactionProcess.TemperatureBar
                ? reactionProcess.TemperatureBar.CurrentState
                : ReactionTempState.Valid;

            bool hasAnyIngredient = false;
            int ingCount = station.CurrentRecipe.ingredients != null ? station.CurrentRecipe.ingredients.Length : 0;
            for (int i = 0; i < ingCount; i++)
            {
                if (station.GetIngredientAmount(i) > 0) { hasAnyIngredient = true; break; }
            }

            visualController.ApplyVisualState(
                station.State,
                station.CurrentRecipe,
                tempState,
                hasAnyIngredient,
                Time.time < heaterPulseUntil,
                Time.time < coolerPulseUntil);
        }

        private void SetEditingInteractable(bool canEdit)
        {
            for (int i = 0; i < ammoTabs.Length; i++)
                if (ammoTabs[i]) ammoTabs[i].SetInteractable(canEdit);
            for (int i = 0; i < ingredientSlots.Length; i++)
                if (ingredientSlots[i]) ingredientSlots[i].SetInteractable(canEdit);
            if (reactionProcess && station != null)
                reactionProcess.SetCatalystState(station.CatalystEnabled, canEdit);
        }

        private void Update()
        {
            if (flashOverlay)
            {
                bool showFlash = Time.time < flashUntil;
                flashOverlay.enabled = showFlash;
                if (showFlash)
                {
                    var c = flashOverlay.color;
                    c.a = Mathf.Clamp01((flashUntil - Time.time) / 0.35f) * 0.28f;
                    flashOverlay.color = c;
                }
            }

            if (station != null)
            {
                if (oxygenCountText) oxygenCountText.text = $"{station.GetOxygenUnits()}";
                if (heaterPulseUntil > 0f && Time.time >= heaterPulseUntil)
                {
                    heaterPulseUntil = 0f;
                    RefreshReactorVisual();
                }
                if (coolerPulseUntil > 0f && Time.time >= coolerPulseUntil)
                {
                    coolerPulseUntil = 0f;
                    RefreshReactorVisual();
                }
            }
        }

        private static bool IsRunningState(ReactionState state)
            => state == ReactionState.Reacting || state == ReactionState.TemperatureWarning;

        private void ShowTransientStatus(string msg, Color color)
        {
            transientStatus = msg;
            transientColor = color;
            transientUntil = Time.time + 2.5f;
        }

        private void TriggerFlash(bool success)
        {
            if (!flashOverlay) return;
            flashOverlay.color = success ? new Color(0.35f, 0.92f, 0.55f, 0.28f) : new Color(0.88f, 0.26f, 0.32f, 0.28f);
            flashUntil = Time.time + 0.35f;
        }
    }
}
