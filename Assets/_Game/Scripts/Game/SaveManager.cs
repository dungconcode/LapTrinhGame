using System;
using System.IO;
using Underlab.Core;
using Underlab.Mining;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlab.Game
{
    public static class SaveManager
    {
        private static string SavePath => Path.Combine(Application.persistentDataPath, "savegame.json");
        private static string TempPath => SavePath + ".tmp";
        internal static GameSaveData PendingLoad { get; set; }
        internal static bool PendingNewGame { get; set; }
        public const string MenuScene = "Assets/_Game/Scenes/Main_Menu.unity";
        public const string IntroScene = "Assets/_Game/Scenes/IntroScene.unity";
        public const string GameplayScene = "Assets/_Game/Scenes/Main_Scene.unity";
        // Bản v1: cùng luồng chơi với Main_Scene nhưng boss cuối là Boss1 (config _v1 riêng).
        public const string GameplaySceneV1 = "Assets/_Game/Scenes/Main_Scene_v1.unity";
        public static bool IsGameplayScene(string path) => path == GameplayScene || path == GameplaySceneV1;
        private const string PreviousGameplayScene = "Assets/_Game/Scenes/Game.unity";

        internal static void LoadScene(string path)
        {
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(path, LoadSceneMode.Single);
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            PendingLoad = null;
            PendingNewGame = false;
        }

        public static bool SaveGame(GameSaveData data)
        {
            if (!IsValid(data)) return false;
            try
            {
                Directory.CreateDirectory(Application.persistentDataPath);
                File.WriteAllText(TempPath, JsonUtility.ToJson(data));
                if (File.Exists(SavePath)) File.Replace(TempPath, SavePath, null);
                else File.Move(TempPath, SavePath);
                return true;
            }
            catch (IOException e) { return Report(e); }
            catch (UnauthorizedAccessException e) { return Report(e); }
        }

        public static GameSaveData LoadGame()
        {
            try
            {
                if (!File.Exists(SavePath)) return null;
                var data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(SavePath));
                if (data != null && data.scene == PreviousGameplayScene) data.scene = GameplayScene;
                return IsValid(data) ? data : null;
            }
            catch (IOException e) { Report(e); }
            catch (UnauthorizedAccessException e) { Report(e); }
            catch (ArgumentException) { return null; }
            return null;
        }

        public static bool HasSaveFile() => LoadGame() != null;

        public static bool DeleteSave()
        {
            try
            {
                File.Delete(TempPath);
                File.Delete(SavePath);
                return true;
            }
            catch (IOException e) { return Report(e); }
            catch (UnauthorizedAccessException e) { return Report(e); }
        }

        private static bool Report(Exception error)
        {
            Debug.LogError($"[Save] {error.Message}");
            return false;
        }

        internal static bool IsValid(GameSaveData data)
        {
            if (data == null || data.version != GameSaveData.CurrentVersion || !IsGameplayScene(data.scene) ||
                data.width <= 0 || data.depth <= 0 || data.terrain == null ||
                (data.width + 2L) * (data.depth + 1L) != data.terrain.Length ||
                data.wave < 0 || !NonNegative(data.remaining) ||
                (data.phase != GamePhase.Mining && data.phase != GamePhase.Defense) ||
                data.domeHp <= 0 || data.domeHp > data.domeMaxHp ||
                !Finite(data.playerPosition) || !Finite(data.playerVelocity) || !Finite(data.liftPosition) ||
                !float.IsFinite(data.terrainSurfaceY) ||
                !NonNegative(data.playerHp) || !NonNegative(data.playerOxygen) ||
                !NonNegative(data.faintTime) || !NonNegative(data.labOxygen) ||
                data.bombs < 0 || data.turretDamageLevel < 0 || data.turretRotationLevel < 0 ||
                !Enum.IsDefined(typeof(AmmoType), data.selectedAmmo) ||
                !CountsValid(data.bank, Enum.GetValues(typeof(ResourceType)).Length) ||
                !CountsValid(data.carried, data.bank.Length) ||
                !CountsValid(data.ammunition, Enum.GetValues(typeof(AmmoType)).Length) ||
                !LevelsValid(data.shopLevels) || !LevelsValid(data.miningLevels) || data.drops == null)
                return false;

            int rows = data.depth + 1;
            for (int i = 0; i < data.terrain.Length; i++)
            {
                var cell = data.terrain[i];
                var tile = cell.tile;
                if (cell.x != i / rows - data.width / 2 - 1 || cell.y != -(i % rows) - 1 ||
                    (uint)tile.kind > (uint)TileKind.Bedrock ||
                    (uint)tile.ore >= (uint)data.bank.Length || !NonNegative(tile.hp) ||
                    tile.hp > tile.maxHp || tile.oreAmount < 0 || tile.requiredDrillLevel < 0)
                    return false;
            }
            foreach (var drop in data.drops)
                if (!Finite(drop.position) || !Finite(drop.velocity) || drop.amount <= 0 ||
                    (uint)drop.resource >= (uint)data.bank.Length ||
                    !NonNegative(drop.pickupDelay) || !NonNegative(drop.leaveDistance))
                    return false;
            return true;
        }

        private static bool NonNegative(float value) => value >= 0f && !float.IsInfinity(value);
        private static bool Finite(Vector2 value) => float.IsFinite(value.x) && float.IsFinite(value.y);
        private static bool CountsValid(int[] counts, int length) =>
            counts != null && counts.Length == length && Array.TrueForAll(counts, count => count >= 0);
        private static bool LevelsValid(GameSaveData.Upgrade[] levels) =>
            levels != null && Array.TrueForAll(levels, entry => !string.IsNullOrEmpty(entry.id) && entry.level >= 0);
    }
}
