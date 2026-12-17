using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Underlab.Core;
using Underlab.Defense;
using Underlab.Lab;

namespace Underlab.EditorTools.Lab
{
    public static class ChemistryCraftingTests
    {
        [MenuItem("Underlab/Lab/Test Chemistry Crafting")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Chạy kiểm tra trong Edit Mode.");

            var scene = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Chemistry crafting tests") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var config = ScriptableObject.CreateInstance<LabConfig>();
            var bank = root.AddComponent<ResourceBank>();
            var shop = root.AddComponent<DefenseShop>();
            var turret = root.AddComponent<Turret>();
            var lab = root.AddComponent<LabStation>();
            try
            {
                Set(lab, "config", config);
                Call(lab, "Awake");
                Set(lab, "bank", bank);
                Set(lab, "shop", shop);
                Set(lab, "turret", turret);
                Call(bank, "OnEnable");
                Call(shop, "OnEnable");
                Call(lab, "OnEnable");
                GameEvents.RaisePhaseChanged(GamePhase.Mining);
                GameEvents.RaisePlayerAtBaseChanged(true);
                // Mở phiên backend trong fixture để chạy độc lập với prefab Gemini.
                Set(lab, "sessionOpen", true);

                int passed = 0;
                void Check(bool condition, string name)
                {
                    if (!condition) throw new InvalidOperationException($"[ChemistryCrafting] FAIL {name}");
                    passed++;
                }
                void Tick(float seconds) => Call(lab, "AdvanceReaction", seconds);
                void Fill(params int[] quantities)
                {
                    for (int i = 0; i < quantities.Length; i++)
                        lab.SetIngredientAmount(i, quantities[i]);
                }

                GameEvents.RaiseResourcesDeposited(ResourceType.Magnesium, 8);
                GameEvents.RaiseResourcesDeposited(ResourceType.Sulfur, 3);
                GameEvents.RaiseResourcesDeposited(ResourceType.KCl, 3);
                GameEvents.RaiseResourcesDeposited(ResourceType.Ice, 5);
                float fullOxygen = lab.O2Liters;
                int completions = 0;
                int lastOutput = 0;
                ReactionFailure? failure = null;
                lab.OnReactionCompleted += (_, count) => { completions++; lastOutput = count; };
                lab.OnReactionFailed += reason => failure = reason;
                Check(bank.Balance(ResourceType.Ice) == 0 && bank.Balance(ResourceType.Water) == 5, "five ice deposit as five water");

                lab.SelectAmmoType(AmmoType.Normal);
                Check(!lab.CanStartReaction() && lab.GetAmmoCount(AmmoType.Normal) == int.MaxValue, "normal ammo");
                lab.SelectAmmoType(AmmoType.Acid);
                Check(lab.GetPreviewOutput() == 0 && !lab.StartReaction(), "zero ingredients");
                Fill(2, 1, 2);
                Check(!lab.RecipeValid && !lab.StartReaction(), "invalid ratio");
                // Mọi loại đạn: N mẻ cho N × 5 viên.
                foreach (var type in new[] { AmmoType.Fire, AmmoType.Ice, AmmoType.Acid })
                {
                    lab.SelectAmmoType(type);
                    for (int batch = 1; batch <= 3; batch++)
                    {
                        Fill(batch, batch, batch);
                        Check(lab.GetPreviewOutput() == batch * 5, $"{type} preview for {batch} batches");
                    }
                }
                lab.SelectAmmoType(AmmoType.Fire);
                Fill(2, 1);
                Check(!lab.RecipeValid, "old 2:1 fire ratio is rejected");
                lab.SelectAmmoType(AmmoType.Acid);
                Fill(2, 2, 2);
                Check(lab.GetPreviewOutput() == 10, "exact ratio and multi-round preview");
                lab.SetReactionTemperature(55f);
                Check(lab.State == ReactionState.InvalidRecipe && !lab.CanStartReaction(), "acid below optimal range");
                lab.SetReactionTemperature(60f);
                Check(lab.State == ReactionState.Ready && lab.CanStartReaction(), "acid ready at 60 without catalyst");
                lab.DecreaseTemperature();
                Check(!lab.StartReaction(), "too cold to start");
                for (int i = 0; i < 6; i++) lab.IncreaseTemperature();
                Check(!lab.StartReaction(), "too hot to start");
                lab.SelectAmmoType(AmmoType.Acid);
                Fill(6, 6, 6);
                Check(!lab.StartReaction(), "insufficient inventory");
                Fill(2, 2, 2);
                lab.O2Liters = 0f;
                Check(!lab.StartReaction(), "insufficient oxygen");
                lab.O2Liters = fullOxygen;

                Check(lab.StartReaction() && !lab.StartReaction(), "start spam");
                lab.DecreaseTemperature();
                Tick(0.5f);
                Check(lab.State == ReactionState.TemperatureWarning && lab.ReactionProgress == 0f, "progress paused");
                lab.IncreaseTemperature();
                Tick(0.5f);
                Check(lab.State == ReactionState.Reacting && lab.ReactionProgress > 0f, "progress resumed");
                Check(lab.CancelReaction() && lab.State == ReactionState.Cancelled &&
                    bank.Balance(ResourceType.Sulfur) == 3 && lab.O2Liters == fullOxygen &&
                    lab.GetAmmoCount(AmmoType.Acid) == 0, "manual cancellation");

                lab.SelectAmmoType(AmmoType.Acid);
                Fill(2, 2, 2);
                bool atomicNotification = false;
                void Observe(ResourceType type, int balance)
                {
                    if (type != ResourceType.Sulfur) return;
                    atomicNotification = balance == 1 && bank.Balance(ResourceType.Water) == 3 && lab.O2Liters == fullOxygen - 24f &&
                        lab.GetAmmoCount(AmmoType.Acid) == 10 && lab.State == ReactionState.Completed &&
                        !lab.StartReaction();
                }

                GameEvents.BankChanged += Observe;
                try
                {
                    Check(lab.StartReaction(), "valid acid batch starts");
                    for (int i = 0; i < 300; i++) Tick(1f / 60f);
                }
                finally { GameEvents.BankChanged -= Observe; }
                Check(atomicNotification, "atomic inventory notification");
                Check(lab.ReactionStage == 3 && lab.ReactionProgress == 1f &&
                    completions == 1 && lastOutput == 10, "acid success and final stage");
                Tick(5f);
                Check(!lab.StartReaction() && completions == 1 && lab.GetAmmoCount(AmmoType.Acid) == 10, "no duplicate ammo");

                lab.SelectAmmoType(AmmoType.Fire);
                Fill(2, 2);
                Check(lab.State == ReactionState.Ready && lab.StartReaction(), "valid fire batch starts");
                Tick(3f);
                Check(lastOutput == 10 && lab.GetAmmoCount(AmmoType.Fire) == 10 &&
                    bank.Balance(ResourceType.Magnesium) == 6 && lab.ReactionTemperature == 88f, "fire craft and heating");

                lab.SelectAmmoType(AmmoType.Ice);
                Fill(2, 2);
                Check(lab.State == ReactionState.Ready && lab.StartReaction(), "valid ice batch starts");
                Tick(3f);
                Check(lastOutput == 10 && lab.GetAmmoCount(AmmoType.Ice) == 10 &&
                    bank.Balance(ResourceType.KCl) == 1 && bank.Balance(ResourceType.Water) == 1 &&
                    Mathf.Approximately(lab.ReactionTemperature, 18f), "ice craft consumes water and cools");

                lab.SelectAmmoType(AmmoType.Ice);
                Fill(1, 1);
                Check(lab.StartReaction(), "start with inventory available");
                bank.Spend(ResourceType.Water, 1);
                Tick(3f);
                Check(lab.State == ReactionState.Failed && failure == ReactionFailure.ResourcesChanged &&
                    bank.Balance(ResourceType.KCl) == 1 && lab.GetAmmoCount(AmmoType.Ice) == 10, "revalidate water at completion");
                Check(!lab.CanStartReaction() && lab.GetAvailableIngredientUnits(1) == 0, "missing water blocks ice ammo");
                lab.SelectAmmoType(AmmoType.Acid);
                Fill(1, 1, 1);
                Check(!lab.CanStartReaction() && lab.GetAvailableIngredientUnits(2) == 0, "missing water blocks acid ammo");

                lab.SelectAmmoType(AmmoType.Fire);
                Fill(1, 1);
                Check(lab.StartReaction(), "batch for overheat test");
                for (int i = 0; i < 6; i++) lab.IncreaseTemperature();
                Tick(1f);
                Check(lab.State == ReactionState.TemperatureWarning, "overheat grace");
                Tick(1f);
                Check(lab.State == ReactionState.Failed && failure == ReactionFailure.UnsafeTemperature &&
                    bank.Balance(ResourceType.Magnesium) == 6, "overheat fails without consuming ore");

                lab.SelectAmmoType(AmmoType.Fire);
                Fill(1, 1);
                Check(lab.StartReaction(), "batch for close test");
                lab.SetOpen(false);
                Tick(5f);
                Check(lab.State == ReactionState.Cancelled && lab.GetAmmoCount(AmmoType.Fire) == 10, "closing cancels");
                Set(lab, "sessionOpen", true);
                Check(lab.StartReaction(), "batch for phase transition");
                GameEvents.RaisePhaseChanged(GamePhase.Defense);
                Tick(5f);
                Check(lab.State == ReactionState.Cancelled && !lab.StartReaction() && completions == 3 &&
                    bank.Balance(ResourceType.Magnesium) == 6 && lab.O2Liters == fullOxygen - 48f, "defense cancels without spending");

                GameEvents.RaisePhaseChanged(GamePhase.Mining);
                GameEvents.RaisePlayerAtBaseChanged(true);
                Call(lab, "BeginTutorial");
                Call(lab, "TryBeginCraftingTutorial");
                Check(lab.TutorialStage == LabTutorialStage.WaitForIngredients, "sulfur alone waits");
                GameEvents.RaisePlayerAtBaseChanged(false);
                GameEvents.RaiseResourcesDeposited(ResourceType.Ice, 3);
                Call(lab, "TryBeginCraftingTutorial");
                Check(lab.TutorialStage == LabTutorialStage.WaitForIngredients, "stock available away from base waits");
                GameEvents.RaisePlayerAtBaseChanged(true);
                Call(lab, "TryBeginCraftingTutorial");
                Check(lab.TutorialStage == LabTutorialStage.OpenLab && Time.timeScale == 0, "tutorial freezes world");
                var tutorial = lab.GetComponentInChildren<TutorialOverlayController>();
                var gate = tutorial.GetComponentInChildren<UnityEngine.UI.Image>(true);
                var filter = Array.Find(tutorial.GetComponentsInChildren<MonoBehaviour>(true),
                    entry => entry is ICanvasRaycastFilter && entry.GetType().Name == "TutorialRaycastGate") as ICanvasRaycastFilter;
                Check(gate && filter != null && filter.IsRaycastLocationValid(Vector2.zero, null),
                    "opening step blocks mouse");
                lab.SetOpen(true);
                Call(tutorial, "LateUpdate");
                Check(lab.TutorialStage == LabTutorialStage.ReadFormula && !lab.StartReaction() &&
                    !lab.SelectAmmoType(AmmoType.Fire), "formula locks other actions");
                lab.SetOpen(false);
                Check(LabStation.IsOpen, "cannot close before finishing");
                Call(lab, "AcknowledgeTutorialFormula");
                Call(tutorial, "LateUpdate");
                var plus = (RectTransform)tutorial.GetType().GetMethod("AllowedTarget", PrivateInstance).Invoke(tutorial, null);
                var plusCenter = RectTransformUtility.WorldToScreenPoint(null, plus.TransformPoint(plus.rect.center));
                Check(!filter.IsRaycastLocationValid(plusCenter, null) &&
                    filter.IsRaycastLocationValid(plusCenter + new Vector2(Screen.width, Screen.height), null),
                    "only highlighted ingredient button passes raycasts");
                Check(!lab.IncreaseIngredient(2) && lab.IncreaseIngredient(0) &&
                    !lab.IncreaseIngredient(0) && lab.IncreaseIngredient(2), "ordered manual inputs");
                Check(lab.TutorialStage == LabTutorialStage.Craft && lab.GetPreviewOutput() == 5 &&
                    lab.StartReaction() && !lab.CancelReaction(), "max batch and mandatory craft");
                Tick(5);
                Check(lab.TutorialStage == LabTutorialStage.Close && lab.GetAmmoCount(AmmoType.Acid) == 15,
                    "reward committed before close");
                lab.SetOpen(false);
                Call(lab, "TryBeginCraftingTutorial");
                Check(lab.TutorialStage == LabTutorialStage.Done && Time.timeScale == 1, "close resumes and cannot repeat");
                Call(lab, "RestoreTutorial", 1, true);
                Check(lab.TutorialStage == LabTutorialStage.Done, "completed flag survives load");
                Call(lab, "BeginTutorial");
                Check(lab.TutorialStage == LabTutorialStage.WaitForIngredients, "new game resets tutorial");

                Debug.Log($"[ChemistryCrafting] PASS {passed}/{passed}");
            }
            finally
            {
                Call(lab, "OnDisable");
                Call(shop, "OnDisable");
                Call(bank, "OnDisable");
                EditorSceneManager.ClosePreviewScene(scene);
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, PrivateInstance).SetValue(target, value);
        private static void Call(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, PrivateInstance).Invoke(target, args);
    }
}
