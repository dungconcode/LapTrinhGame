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

                CheckHeat(lab, bank, Check);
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

        private static void CheckHeat(LabStation lab, ResourceBank bank, Action<bool, string> check)
        {
            var heat = AssetDatabase.LoadAssetAtPath<LabHeatConfig>("Assets/_Game/Data/Lab/LabHeatConfig.asset");
            var recipes = Resources.Load<ChemistryLabRecipeConfig>("ChemistryLabRecipes");
            string original = EditorJsonUtility.ToJson(recipes);
            check(heat, "heat config asset");
            Set(lab, "heatConfig", heat);
            Call(lab, "RestoreTutorial", 6, false);
            check(lab.TutorialStage == LabTutorialStage.Pending, "old unfinished craft resumes");
            Call(lab, "RestoreTutorial", 5, false);
            check(lab.TutorialStage == LabTutorialStage.Done, "old done stays done");

            var types = new[] { AmmoType.Acid, AmmoType.Fire, AmmoType.Ice };
            var last = new Vector2[types.Length];
            const float eps = .00001f;
            for (int i = 0; i < 200; i++)
            {
                lab.SetOpen(true);
                check(LabStation.IsOpen && !lab.IsReactionTemperatureReady, "open outside zone");
                for (int k = 0; k < types.Length; k++)
                {
                    var type = types[k];
                    check(lab.SelectAmmoType(type), "select tab");
                    float lo = lab.ActiveOptimalMin, hi = lab.ActiveOptimalMax;
                    float center = (lo + hi) / 2, width = hi - lo;
                    float t = lab.ReactionTemperature / 100f;
                    var centers = k == 0 ? heat.acidCenter : k == 1 ? heat.fireCenter : heat.iceCenter;
                    var widths = k == 0 ? heat.acidWidth : k == 1 ? heat.fireWidth : heat.iceWidth;
                    check(lo >= .08f - eps && hi <= .92f + eps && center >= centers.x - eps &&
                        center <= centers.y + eps && width >= widths.x - eps && width <= widths.y + eps, "zone bounds");
                    check(t >= .10f - eps && t <= .90f + eps && Mathf.Max(lo - t, t - hi) >= .15f - eps, "initial gap");
                    check(Mathf.Abs(center - last[k].x) >= .12f - eps ||
                        Mathf.Abs(width - last[k].y) >= .06f - eps, "new session changes zone");
                    last[k] = new Vector2(center, width);
                }
                lab.SelectAmmoType(AmmoType.Acid);
                check(Mathf.Approximately(lab.ActiveOptimalMin, last[0].x - last[0].y / 2), "stable tab");
                lab.SetOpen(false);
            }

            lab.O2Liters = recipes.oxygenLitersPerUnit * 2;
            GameEvents.RaiseResourcesDeposited(ResourceType.Sulfur, 1);
            GameEvents.RaiseResourcesDeposited(ResourceType.Water, 1);
            Call(lab, "BeginTutorial");
            Call(lab, "TryBeginCraftingTutorial");
            check(lab.TutorialStage == LabTutorialStage.OpenLab && Time.timeScale == 0, "step 1");
            lab.SetOpen(true);
            check(lab.TutorialStage == LabTutorialStage.ReadFormula && !lab.IncreaseTemperature(), "step 2");
            Call(lab, "AcknowledgeTutorialFormula");
            check(lab.TutorialStage == LabTutorialStage.Mix, "step 3");
            check(lab.IncreaseIngredient(0) && lab.IncreaseIngredient(2), "mix one acid batch");
            check(lab.TutorialStage == LabTutorialStage.Heat && lab.ActiveOptimalMin == .55f &&
                lab.ActiveOptimalMax == .8f && lab.ReactionTemperature == 30 && !lab.StartReaction(), "step 4");
            int sulfur = bank.Balance(ResourceType.Sulfur);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                check(lab.SetReactionTemperature(60), "adjust tutorial heat");
                Call(lab, "CheckTutorialHeat", true);
                check(lab.TutorialStage == LabTutorialStage.Heat && !lab.StartReaction(), "drag must end");
                Call(lab, "CheckTutorialHeat", false);
                check(lab.TutorialStage == LabTutorialStage.Craft && lab.StartReaction(), "step 5");
                if (attempt == 0)
                {
                    lab.SetReactionTemperature(85);
                    Call(lab, "AdvanceReaction", .5f);
                    check(lab.State == ReactionState.TemperatureWarning && lab.ReactionProgress == 0, "outside pauses");
                    lab.SetReactionTemperature(60);
                    Call(lab, "AdvanceReaction", .5f);
                    check(lab.State == ReactionState.Reacting && lab.ReactionProgress > 0, "adjust resumes");
                    lab.SetReactionTemperature(100);
                    Call(lab, "AdvanceReaction", lab.CurrentRecipe.overheatGraceTime + .1f);
                    check(lab.TutorialStage == LabTutorialStage.Heat && lab.ReactionTemperature == 30 &&
                        bank.Balance(ResourceType.Sulfur) == sulfur, "failure resets heat without spending");
                }
            }
            Call(lab, "AdvanceReaction", 5f);
            check(lab.TutorialStage == LabTutorialStage.Close, "step 6");
            lab.SetOpen(false);
            check(lab.TutorialStage == LabTutorialStage.Done && Time.timeScale == 1, "resume");
            check(original == EditorJsonUtility.ToJson(recipes), "recipes unchanged");
        }

        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, PrivateInstance).SetValue(target, value);
        private static void Call(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, PrivateInstance).Invoke(target, args);
    }
}
