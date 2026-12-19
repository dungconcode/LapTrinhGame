using System;
using Underlab.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using Underlab.Mining;

namespace Underlab.Lab
{
    // Giữ giá trị 0–5 để đọc các bản lưu trước đây.
    public enum LabTutorialStage { Disabled, WaitForIngredients, OpenLab, ReadFormula, Mix, Done, Craft, Close, Pending, Heat }

    public partial class LabStation
    {
        public LabTutorialStage TutorialStage { get; private set; }
        public bool TutorialInProgress => TutorialStage is LabTutorialStage.OpenLab or LabTutorialStage.ReadFormula
            or LabTutorialStage.Mix or LabTutorialStage.Craft or LabTutorialStage.Close or LabTutorialStage.Heat;
        internal bool TutorialHeatEnabled => heatConfig && (TutorialStage == LabTutorialStage.Heat ||
            (TutorialStage == LabTutorialStage.Craft && Running));
        internal bool HasCompletedCraftingTutorial => TutorialInProgress || TutorialStage == LabTutorialStage.Done;
        internal event Action TutorialCheckpoint;
        private TutorialOverlayController overlay;
        private int batches, sulfurSlot, waterSlot;
        internal int MixSlot => amounts[sulfurSlot] < Required(sulfurSlot) ? sulfurSlot : waterSlot;
        internal int Required(int slot) => batches * CurrentRecipe.ingredients[slot].requiredCount;
        internal ChemistryLabUI TutorialView => view;

#if UNITY_EDITOR
        private bool editorTutorial;

        public bool StartTutorialFromEditor()
        {
            if (!Application.isPlaying || !bank || !turret || !shop) return false;
            StopTutorialOverlay();
            SetOpen(false);
            turret.Dismount();
            shop.Open = false;
            GameEvents.RaiseResourcesDeposited(ResourceType.Sulfur, 2);
            GameEvents.RaiseResourcesDeposited(ResourceType.Water, 2);
            O2Liters = Mathf.Max(O2Liters, 2 * recipeConfig.oxygenLitersPerUnit);
            BeginTutorial();
            editorTutorial = true;
            TryBeginCraftingTutorial();
            editorTutorial = TutorialInProgress;
            return editorTutorial;
        }
#endif

        internal void BeginTutorial() => TutorialStage = LabTutorialStage.WaitForIngredients;

        internal void RestoreTutorial(int saved, bool completed)
        {
            TutorialStage = completed || saved == (int)LabTutorialStage.Done ? LabTutorialStage.Done :
                saved == 0 ? LabTutorialStage.Disabled :
                saved == (int)LabTutorialStage.WaitForIngredients ? LabTutorialStage.WaitForIngredients : LabTutorialStage.Pending;
        }

        internal void TryBeginCraftingTutorial()
        {
            if (TutorialStage is not (LabTutorialStage.WaitForIngredients or LabTutorialStage.Pending)
                || !Available || Running || shop.Open) return;
            if (GetOreBalance(ResourceType.Sulfur) == 0 || GetOreBalance(ResourceType.Water) == 0) return;
            var recipe = recipeConfig.GetRecipe(AmmoType.Acid);
            if (recipe == null || recipe.outputPerBatch <= 0) return;
            batches = (int.MaxValue - GetAmmoCount(AmmoType.Acid)) / recipe.outputPerBatch;
            sulfurSlot = waterSlot = -1;
            for (int i = 0; i < recipe.ingredients.Length; i++)
            {
                var item = recipe.ingredients[i];
                if (item.requiredCount <= 0) return;
                int stock = item.UsesOxygen ? GetOxygenUnits() : GetOreBalance(item.BankResource);
                batches = Math.Min(batches, stock / item.requiredCount);
                if (!item.UsesOxygen && item.BankResource == ResourceType.Sulfur) sulfurSlot = i;
                if (!item.UsesOxygen && item.BankResource == ResourceType.Water) waterSlot = i;
            }
            if (batches < 1 || sulfurSlot < 0 || waterSlot < 0) return;
            if (sessionOpen) SetOpen(false);
            TutorialStage = LabTutorialStage.OpenLab;
            overlay = TutorialOverlayController.Create(this);
            if (player && player.TryGetComponent<MiningAudio>(out var audio)) audio.StopLoops();
            Time.timeScale = 0f;
            TutorialCheckpoint?.Invoke();
        }

        private void OpenTutorialRecipe()
        {
            TutorialStage = LabTutorialStage.ReadFormula;
            if (heatConfig) zones[AmmoType.Acid] = heatConfig.tutorialZone;
            LoadRecipe(AmmoType.Acid);
            for (int i = 0; i < amounts.Length; i++)
                if (i != sulfurSlot && i != waterSlot) amounts[i] = Required(i);
            if (!heatConfig) temperature = CurrentRecipe.reactionHeatDrift >= 0 ? OptimalMin : OptimalMax;
            RefreshState(true);
        }

        internal void AcknowledgeTutorialFormula()
        {
            if (TutorialStage == LabTutorialStage.ReadFormula) TutorialStage = LabTutorialStage.Mix;
        }

        private void CheckTutorialMix()
        {
            if (TutorialStage == LabTutorialStage.Mix && amounts[sulfurSlot] == Required(sulfurSlot)
                && amounts[waterSlot] == Required(waterSlot))
                TutorialStage = heatConfig ? LabTutorialStage.Heat : LabTutorialStage.Craft;
        }

        private void LateUpdate()
        {
            if (TutorialStage == LabTutorialStage.Heat)
                CheckTutorialHeat(Mouse.current?.leftButton.isPressed == true);
        }

        private void CheckTutorialHeat(bool held)
        {
            // Chờ EventSystem xử lý xong lần kéo cuối trước khi đổi spotlight.
            if (held || !IsReactionTemperatureReady) return;
            TutorialStage = LabTutorialStage.Craft;
            OnRecipeValidityChanged?.Invoke(RecipeValid);
        }

        private void StopTutorialOverlay()
        {
#if UNITY_EDITOR
            editorTutorial = false;
#endif
            if (!overlay) return;
            overlay.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(overlay.gameObject);
            else DestroyImmediate(overlay.gameObject);
            overlay = null;
            Time.timeScale = 1f;
            if (TutorialInProgress) TutorialStage = LabTutorialStage.Done;
        }

        private void FinishTutorial()
        {
            TutorialStage = LabTutorialStage.Done;
            StopTutorialOverlay();
            TutorialCheckpoint?.Invoke();
        }
    }
}
