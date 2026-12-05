using System.Collections;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Underlab.Core;
using Underlab.Defense;
using Underlab.Mining;
using Underlab.Player;

namespace Underlab.EditorTools.Mining
{
    /// <summary>
    /// Test Play Mode: trọng lượng, độ cứng (đo thời gian đào thật bằng phím S giả), oxy, khí độc, ngất xỉu.
    /// Kết quả: Console "[EnvTest] PASS/FAIL" và Logs/EnvironmentTest.txt.
    /// </summary>
    public static class EnvironmentPlayTests
    {
        private static StringBuilder log;
        private static bool ok;

        [MenuItem("Underlab/Mining/Test Environment (Play Mode)", priority = 201)]
        public static void Run()
        {
            if (!EditorApplication.isPlaying) { Debug.LogError("[EnvTest] Phải bấm Play trước."); return; }
            Application.runInBackground = true;
            var vitals = Object.FindFirstObjectByType<PlayerVitals>();
            var terrain = Object.FindFirstObjectByType<TerrainGenerator>();
            if (vitals == null || terrain == null) { Debug.LogError("[EnvTest] Thiếu PlayerVitals / TerrainGenerator."); return; }
            terrain.StartCoroutine(Test(vitals, terrain));
        }

        private static void Check(bool cond, string what)
        {
            ok &= cond;
            log.AppendLine($"  {(cond ? "OK " : "XX ")} {what}");
        }

        private static IEnumerator Test(PlayerVitals vitals, TerrainGenerator terrain)
        {
            log = new StringBuilder("[EnvTest]\n");
            ok = true;
            var player = vitals.GetComponent<PlayerController>();
            var carrier = vitals.GetComponent<Carrier>();
            var drill = vitals.GetComponent<Drill>();
            Vector3 home = vitals.transform.position;
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (mb.GetType().Name == "GameManager") mb.GetType().GetMethod("StartRun")?.Invoke(mb, null);
            yield return new WaitForSecondsRealtime(0.3f);

            // ---------- 1) Trọng lượng
            carrier.TakeAll();
            Check(Mathf.Approximately(player.SpeedMultiplier, 1f), "túi rỗng: tốc độ x1");
            carrier.Add(ResourceType.Iron, 5);      // 15
            Check(Mathf.Approximately(carrier.Weight, 15f), $"5 sắt = 15 (được {carrier.Weight})");
            Check(Mathf.Approximately(player.SpeedMultiplier, 1f - 15f / carrier.MaxWeight * carrier.Config.loadSlowFactor), $"5 sắt: tốc độ x{player.SpeedMultiplier:0.###}");
            carrier.Add(ResourceType.Sulfur, 1);
            carrier.Add(ResourceType.Magnesium, 1);
            carrier.Add(ResourceType.KCl, 1);
            Check(Mathf.Approximately(carrier.Weight, 20f), $"+ S 2 + Mg 2 + KCl 1 = 20 (được {carrier.Weight})");
            carrier.Add(ResourceType.Iron, 100);
            Check(carrier.IsFull && Mathf.Approximately(player.SpeedMultiplier, 1f - carrier.Config.loadSlowFactor), $"túi đầy: tốc độ x{player.SpeedMultiplier:0.###}");
            carrier.TakeAll();

            // ---------- 2) Bản đồ
            int hard = 0, plain = 0, gas = 0, gasWrong = 0, levelWrong = 0;
            Vector3Int softCell = default, hardCell = default, layer2Cell = default, layer3Cell = default, gasCell = default;
            Vector3Int iceCell = default;
            for (int d = 9; d < terrain.Depth - 2; d++)
            for (int x = terrain.MinX + 2; x < terrain.MaxX - 1; x++)
            {
                var cell = new Vector3Int(x, -d - 1, 0);
                terrain.TryGetCell(cell, out var c);
                if (!c.IsBreakable) continue;
                var cfg = terrain.Config;
                int want = c.layer == 1 ? cfg.layer1DrillLevel : c.layer == 2 ? cfg.layer2DrillLevel : cfg.layer3DrillLevel;
                if (c.layer < 1 || c.requiredDrillLevel != want) levelWrong++;
                if (c.kind == TileKind.Ore && c.ore == ResourceType.Ice && c.layer == 1)
                    iceCell = cell;
                if (c.gas) { gas++; if (c.layer < 2) gasWrong++; if (gasCell == default) gasCell = cell; }
                if (c.hardRock)
                {
                    hard++;
                    if (c.layer == 1 && hardCell == default) hardCell = cell;
                }
                else if (c.kind != TileKind.Ore)
                {
                    plain++;
                    if (c.layer == 1 && softCell == default) softCell = cell;
                    if (c.layer == 2 && !c.gas && layer2Cell == default) layer2Cell = cell;
                    if (c.layer == 3 && !c.gas && layer3Cell == default) layer3Cell = cell;
                }
            }
            log.AppendLine($"  -- đá cứng {100f * hard / Mathf.Max(1, hard + plain):0.0}% · túi khí {gas} ô");
            Check(hard > 20 && hardCell != default, $"có vùng đá cứng ({hard} ô)");
            Check(gas > 5 && gasWrong == 0, $"túi khí chỉ từ tầng 2 trở xuống (sai {gasWrong})");
            Check(levelWrong == 0, $"mọi ô (kể cả quặng) có cấp khoan đúng tầng (sai {levelWrong})");

            // ---------- 3) Đào thật bằng phím S
            var kb = InputSystem.AddDevice<Keyboard>();
            var bg = InputSystem.settings.backgroundBehavior;
            var ed = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            float[] t = new float[1];
            bool blocked = false;
            bool sawCrack = false;
            var crack = new SerializedObject(drill).FindProperty("crackOverlay").objectReferenceValue as Component;

            var bank = Object.FindFirstObjectByType<ResourceBank>();
            var deposit = Object.FindFirstObjectByType<DepositZone>();
            Check(iceCell != default && terrain.Tilemap.HasTile(iceCell), "có tile Băng ở tầng nông");
            if (iceCell != default)
            {
                yield return Dig(iceCell, 6f);
                Check(sawCrack, "khoan Băng có hiển thị nứt");
                Check(t[0] > 0f && !terrain.Tilemap.HasTile(iceCell) && !terrain.Damage(iceCell, float.MaxValue),
                    "ô Băng chỉ vỡ một lần và đã xóa tile");

                int total = carrier.Get(ResourceType.Ice);
                foreach (var pickup in Object.FindObjectsByType<OrePickup>(FindObjectsSortMode.None))
                {
                    if (pickup.Type != ResourceType.Ice) continue;
                    total += pickup.Amount;
                    pickup.GetComponent<Rigidbody2D>().position = player.Body.position + Vector2.up * 0.4f;
                }
                Check(total == 1, $"ô Băng rơi đúng 1 đơn vị (được {total})");
                yield return new WaitForSeconds(1f);
                Check(carrier.Get(ResourceType.Ice) == 1, "nhặt Băng vào Carrier");
                carrier.Add(ResourceType.Ice, 4);
                Check(Mathf.Approximately(carrier.Weight, 5f) &&
                      Mathf.Approximately(player.SpeedMultiplier, 1f - 5f / carrier.MaxWeight * carrier.Config.loadSlowFactor),
                    "5 Băng = 5 tải và giảm tốc theo công thức chung");

                if (bank && deposit)
                {
                    int beforeWater = bank.Balance(ResourceType.Water);
                    var baseCenter = deposit.GetComponent<Collider2D>().bounds.center;
                    vitals.transform.position = baseCenter;
                    player.Body.position = baseCenter;
                    player.Body.linearVelocity = Vector2.zero;
                    yield return new WaitForSeconds(0.5f);
                    Check(carrier.Get(ResourceType.Ice) == 0 && bank.Balance(ResourceType.Ice) == 0 &&
                          bank.Balance(ResourceType.Water) == beforeWater + 5, "gửi 5 Băng tại Base nhận đúng 5 H2O");
                }
                else log.AppendLine("  -- kiểm tra kho Water cần chạy trong Game.unity");
                carrier.TakeAll();
            }

            yield return Dig(softCell, 6f);
            float soft = t[0];
            yield return Dig(hardCell, 8f);
            float hardTime = t[0];
            Check(soft > 0f && hardTime > 0f && hardTime / soft > 2.3f && hardTime / soft < 3.7f,
                $"đất tầng 1: {soft:0.00}s · đá cứng tầng 1: {hardTime:0.00}s (gấp {hardTime / Mathf.Max(0.01f, soft):0.0})");

            yield return Dig(layer2Cell, 1.5f);
            Check(t[0] < 0f && blocked && terrain.HpRatio(layer2Cell) > 0.999f, "khoan cấp 0 KHÔNG đào được tầng 2");
            GameEvents.RaiseUpgradePurchased(UpgradeIds.Drill);
            Check(drill.Level == 1, $"mua khoan: cấp {drill.Level}");
            yield return Dig(layer2Cell, 6f);
            float l2 = t[0];
            Check(l2 > 0f, $"khoan cấp 1 đào được tầng 2 ({l2:0.00}s)");
            yield return Dig(layer3Cell, 1.5f);
            Check(t[0] < 0f && blocked, "khoan cấp 1 KHÔNG đào được tầng 3");
            GameEvents.RaiseUpgradePurchased(UpgradeIds.Drill);
            yield return Dig(layer3Cell, 6f);
            Check(t[0] > 0f, $"khoan cấp 2 đào được tầng 3 ({t[0]:0.00}s)");

            // ---------- 4) Oxy + nhiệt theo độ sâu
            float shallow = 0f, deep = 0f;
            yield return Drain(10, v => shallow = v);
            yield return Drain(100, v => deep = v);
            Check(shallow > 0.8f && deep > shallow * 2f, $"oxy hao: sâu 10 = {shallow:0.00}/s · sâu 100 = {deep:0.00}/s");
            Check(vitals.Temperature > 70f && vitals.HeatDrainMultiplier > 1.2f, $"sâu 100: {vitals.Temperature:0}°C, hao x{vitals.HeatDrainMultiplier:0.00}");

            // ---------- 5) Khí độc
            Room(gasCell);
            Place(gasCell);
            yield return new WaitForSeconds(0.1f);
            vitals.SetOxygenCapacity(1000f);
            vitals.SetOxygenCapacity(100f); // đầy bình 100
            float before = vitals.Oxygen;
            terrain.Damage(gasCell, float.MaxValue);
            Check(before - vitals.Oxygen > 29f, $"vỡ túi khí: oxy {before:0} -> {vitals.Oxygen:0}");

            // ---------- 6) Hết oxy -> mất máu -> ngất -> về base, mất quặng
            carrier.Add(ResourceType.Iron, 3);
            vitals.LoseOxygen(9999f);
            float hp0 = vitals.Hp;
            yield return new WaitForSeconds(1f);
            Check(vitals.IsSuffocating && hp0 - vitals.Hp > 5f, $"hết oxy: máu {hp0:0} -> {vitals.Hp:0} sau 1s");
            ScreenCapture.CaptureScreenshot("Logs/EnvTest_suffocate.png");
            yield return null;
            yield return null;
            vitals.Damage(9999f);
            Check(vitals.IsFainted && !player.enabled, "hết máu: ngất, khoá điều khiển");
            yield return new WaitForSeconds(2.5f);
            Check(!vitals.IsFainted && player.enabled && drill.enabled, "tỉnh lại, điều khiển được");
            Check(Vector2.Distance(vitals.transform.position, home) < 1.5f, $"được kéo về base ({vitals.transform.position})");
            Check(carrier.IsEmpty, "mất quặng đang mang");
            Check(vitals.Oxygen01 > 0.95f && vitals.IsSafe, "oxy đầy lại");

            // ---------- 7) Nâng cấp bình
            float cap = vitals.MaxOxygen;
            GameEvents.RaiseUpgradePurchased(PlayerVitals.OxygenUpgradeId);
            Check(vitals.MaxOxygen > cap, $"nâng cấp bình oxy: {cap:0} -> {vitals.MaxOxygen:0}");

            InputSystem.RemoveDevice(kb);
            InputSystem.settings.backgroundBehavior = bg;
            InputSystem.settings.editorInputBehaviorInPlayMode = ed;
            log.Insert(0, ok ? "PASS " : "FAIL ");
            System.IO.File.WriteAllText("Logs/EnvironmentTest.txt", log.ToString());
            if (ok) Debug.Log(log.ToString()); else Debug.LogError(log.ToString());

            // Đứng trên 'cell' rồi giữ S; t[0] = số giây tới khi vỡ, -1 nếu quá hạn.
            IEnumerator Dig(Vector3Int cell, float timeout)
            {
                Room(cell);
                Place(cell);
                yield return new WaitForSeconds(0.35f);
                float start = Time.time;
                t[0] = -1f;
                blocked = false;
                sawCrack = false;
                while (Time.time - start < timeout)
                {
                    InputSystem.QueueStateEvent(kb, new KeyboardState(Key.S)); // gửi lại mỗi frame: phím thật / đổi cửa sổ có thể xoá trạng thái
                    yield return null;
                    blocked |= drill.IsBlocked && drill.TargetCell == cell;
                    sawCrack |= crack && crack.gameObject.activeSelf && drill.TargetCell == cell;
                    if (!terrain.IsSolid(cell)) { t[0] = Time.time - start; break; }
                }
                if (t[0] < 0f)
                    log.AppendLine($"  -- chưa vỡ {cell}: player {vitals.transform.position}, chạm đất {player.IsGrounded}, " +
                                   $"khoan {drill.IsDrilling} ô {drill.TargetCell}, bị chặn {blocked}, input {player.MoveInput}, ngất {vitals.IsFainted}");
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                yield return new WaitForSeconds(0.1f);
                vitals.SetOxygenCapacity(100000f); // tránh hết oxy giữa lúc đo
                vitals.SetOxygenCapacity(100f);
            }

            void Room(Vector3Int cell)
            {
                for (int up = 1; up <= 2; up++) terrain.Damage(cell + Vector3Int.up * up, float.MaxValue);
            }

            void Place(Vector3Int cell)
            {
                var p = terrain.CellCenter(cell) + Vector3.up * 0.52f;
                vitals.transform.position = p;
                player.Body.position = p;
                player.Body.linearVelocity = Vector2.zero;
            }

            IEnumerator Drain(int depth, System.Action<float> result)
            {
                var cell = new Vector3Int(terrain.MinX + 5, -depth - 1, 0);
                Room(cell);
                Place(cell);
                yield return new WaitForSeconds(0.2f);
                vitals.SetOxygenCapacity(1000f);
                float o = vitals.Oxygen, s = Time.time;
                yield return new WaitForSeconds(1f);
                result((o - vitals.Oxygen) / (Time.time - s));
                vitals.SetOxygenCapacity(100f);
            }
        }
    }
}
