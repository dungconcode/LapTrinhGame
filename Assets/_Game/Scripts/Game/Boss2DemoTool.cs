using System;
using TMPro;
using Underlab.Core;
using Underlab.Defense;
using Underlab.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Underlab.Game
{
    /// <summary>
    /// Panel test Boss 2 trong Demo_Scene: gọi Boss 2 (hoặc mini boss → thưởng → Boss 2),
    /// đặt máu theo mốc để kích skill (bay 50%, lao húc 25%, choáng 12%, chết), phá khiên,
    /// phát từng hiệu ứng Boss2Fx và chuyển nền trời. Cần DemoWaveController (dùng bản sao WaveConfig).
    /// </summary>
    public class Boss2DemoTool : MonoBehaviour
    {
        public GameManager game;
        [Tooltip("Gán cho WaveSpawner nếu scene chưa trỏ (luồng mini boss → Boss 2)")]
        public FinalWaveConfig finalWave;
        [Tooltip("Đọc mốc máu flight/charge/stun để đặt máu đúng ngưỡng")]
        public Boss2Config boss2Config;
        public bool startCollapsed;

        private static readonly Boss2Fx[] AllFx = (Boss2Fx[])Enum.GetValues(typeof(Boss2Fx));
        private static readonly Boss2Fx[] LoopEnds =
            { Boss2Fx.AuraEnd, Boss2Fx.ShieldExpire, Boss2Fx.AirShieldEnd, Boss2Fx.CastChargeEnd, Boss2Fx.ChargeDustEnd };

        private WaveSpawner spawner;
        private DemoWaveController demo;
        private Canvas canvas;
        private GameObject body;
        private TextMeshProUGUI statusText, fxText, messageText;
        private Button[] needBoss = new Button[0];
        private Button spawnButton, chainButton;
        private int fxIndex, crackLevel, crystalSide = 1;
        private float messageUntil, stunArmedUntil;
        private const float StunArmSeconds = 20f;

        private float FlightRatio => boss2Config ? boss2Config.flightThreshold : .5f;
        private float ChargeRatio => boss2Config ? boss2Config.chargeThreshold : .25f;
        private float StunRatio => boss2Config ? boss2Config.stunThreshold : .12f;

        private void Awake()
        {
            if (!game) game = FindFirstObjectByType<GameManager>();
            demo = FindFirstObjectByType<DemoWaveController>();
            if (!game || !game.spawner)
            {
                Debug.LogError("[Boss2DemoTool] Thiếu GameManager / WaveSpawner trong scene.", this);
                enabled = false;
                return;
            }
            spawner = game.spawner;
            if (!spawner.finalWave) spawner.finalWave = finalWave;
            BuildPanel();
            body.SetActive(!startCollapsed);
        }

        // ============================== Boss ==================================

        private Enemy FindBoss()
        {
            foreach (var e in spawner.pool.Enemies)
                if (e && e.gameObject.activeSelf && e.Kind == EnemyKind.Boss2) return e;
            return null;
        }

        // Đang ở pha đào => mở một wave rỗng của bản demo để GameManager theo dõi boss như wave thật.
        private bool EnsureDefense()
        {
            if (!game.Started || game.Paused) return false;
            if (game.Phase == GamePhase.Defense) return true;
            if (game.Phase != GamePhase.Mining) return false;
            if (!demo)
            {
                Message("Chỉ gọi được khi đang trong wave (scene không có DemoWaveController).");
                return false;
            }
            // game.config là bản sao lúc chạy của DemoWaveController, không phải asset.
            var w = game.config.waves[game.Wave];
            w.melee = w.flying = w.ranged = w.bosses = 0;
            game.BeginWave();
            return game.Phase == GamePhase.Defense;
        }

        private void CallBoss(bool withMiniBoss)
        {
            if (FindBoss()) { Message("Boss 2 đang có trên sân."); return; }
            if (!spawner.finalWave) { Message("Chưa gán FinalWaveConfig."); return; }
            if (!EnsureDefense()) return;
            if (!spawner.BeginBossTest(withMiniBoss)) Message("Wave đang sinh quái, chờ xong rồi gọi lại.");
            else Message(withMiniBoss ? "Mini boss ra sân. Hạ nó để nhận thưởng và gọi Boss 2." : "Boss 2 đang vào sân (bất tử tới khi gầm xong).");
        }

        private void SetHealth(float ratio, string skill)
        {
            var boss = FindBoss();
            if (!boss || !boss.Boss2) return;
            BreakShield(boss, silent: true);
#if UNITY_EDITOR
            // LimitHealth của Boss2Controller khóa mốc và chuyển pha giống như bị bắn tới đó.
            boss.DebugBossHealth(ratio);
#else
            boss.Hit(Mathf.Max(0f, boss.Health - boss.Maximum * ratio));
#endif
            Message($"Máu → {ratio:P0}. {skill}");
        }

        // Choáng chỉ kích khi boss đang lấy đà/lao húc => đặt máu dưới mốc rồi chờ tới lúc lao để "bắn" một phát nhỏ.
        private void ArmStun()
        {
            var boss = FindBoss();
            if (!boss || !boss.Boss2) return;
            if (boss.Boss2.CurrentPhase != Boss2Controller.Phase.Charge)
            {
                Message("Cần pha Charge: bấm 25% HÚC trước (khi boss ở pha Left).");
                return;
            }
            if (boss.Health > boss.Maximum * StunRatio) SetHealth(StunRatio - .01f, "");
            stunArmedUntil = Time.unscaledTime + StunArmSeconds;
            Message("Chờ boss lao húc để kích choáng…");
        }

        private void TickStun()
        {
            if (stunArmedUntil <= 0f) return;
            var boss = FindBoss();
            var anim = boss ? boss.GetComponent<Animator>() : null;
            if (!anim || boss.Boss2.CurrentPhase != Boss2Controller.Phase.Charge || Time.unscaledTime > stunArmedUntil)
            {
                stunArmedUntil = 0f;
                return;
            }
            var clips = anim.GetCurrentAnimatorClipInfo(0);
            string clip = clips.Length > 0 && clips[0].clip ? clips[0].clip.name : "";
            if (clip.Contains("Stun")) { stunArmedUntil = 0f; Message("Boss bị choáng."); return; }
            // Trúng đạn rất nhỏ trong lúc lao => LimitHealth bật choáng (chỉ một lần mỗi trận).
            if (clip.Contains("ChargeRun") || clip.Contains("ChargeWindup") || clip.Contains("ChargeScrape")) boss.Hit(.01f);
        }

        // Bắn axit vào khiên đất tới khi vỡ (phát ShieldHitAcid / ShieldCrack / ShieldBreak, boss bị choáng).
        private void BreakShield(Enemy boss, bool silent = false)
        {
            var ctrl = boss.Boss2;
            if (!ctrl || ctrl.ShieldRemaining <= 0)
            {
                if (!silent) Message(ctrl && ctrl.Shielded ? "Khiên trên không không phá được (hết giờ bay mới tắt)." : "Boss không có khiên đất.");
                return;
            }
            var acid = spawner.pool.config.ammo[(int)AmmoType.Acid];
            for (int i = 0; i < 100 && ctrl.ShieldRemaining > 0; i++)
                boss.Hit(0f, acid, (int)AmmoType.Acid, boss.HitCenter);
            if (!silent) Message("Khiên vỡ → boss choáng.");
        }

        private void PlayFx()
        {
            var boss = FindBoss();
            if (!boss) { Message("Gọi Boss 2 trước để có chỗ phát hiệu ứng."); return; }
            var fx = AllFx[fxIndex];
            int value = 0;
            if (fx == Boss2Fx.ShieldCrack) value = crackLevel = crackLevel % 3 + 1;
            if (fx == Boss2Fx.CrystalAttack) value = crystalSide = -crystalSide;
            Boss2Events.RaiseFx(boss.transform, fx, boss.HitCenter, value);
            Message(value != 0 ? $"Phát {fx} ({value})" : $"Phát {fx}");
        }

        private void StopLoops()
        {
            var boss = FindBoss();
            if (!boss) return;
            foreach (var fx in LoopEnds) Boss2Events.RaiseFx(boss.transform, fx, boss.HitCenter);
            Message("Đã gửi các sự kiện tắt hiệu ứng lặp.");
        }

        private void ResetSky()
        {
            foreach (var sky in FindObjectsByType<SkyPhaseBlend>(FindObjectsSortMode.None)) sky.ResetSky();
        }

        private void Message(string text)
        {
            if (!messageText) return;
            messageText.text = text;
            messageUntil = Time.unscaledTime + 4f;
        }

        // ============================== UI ====================================

        private void LateUpdate()
        {
            TickStun();
            if (!canvas) return;
            // Không che menu tạm dừng và phòng lab.
            canvas.enabled = !game.Paused && !Underlab.Lab.LabStation.IsOpen;
            if (!body.activeSelf) return;

            var boss = FindBoss();
            bool idle = game.Started && !game.Paused && !boss && !spawner.Spawning &&
                        (game.Phase == GamePhase.Defense || (game.Phase == GamePhase.Mining && demo));
            spawnButton.interactable = chainButton.interactable = idle;
            foreach (var b in needBoss) b.interactable = boss;

            if (boss && boss.Boss2)
            {
                var c = boss.Boss2;
                string state = !c.Targetable ? " · <color=#F5909A>BẤT TỬ</color>" : c.ShieldRemaining > 0 ? $" · khiên {c.ShieldRemaining}" : c.Shielded ? " · khiên bay" : "";
                statusText.text = $"Pha <color=#46D8E6>{c.CurrentPhase}</color> · {boss.Health:0}/{boss.Maximum:0} ({boss.Health / boss.Maximum:P0}){state}";
            }
            else statusText.text = spawner.Spawning ? "Đang chờ luồng boss (mini boss / đếm giờ)…" : "Chưa có Boss 2 trên sân.";
            fxText.text = AllFx[fxIndex].ToString();
            if (Time.unscaledTime > messageUntil) messageText.text = "";
        }

        private void BuildPanel()
        {
            var canvasGo = new GameObject("Boss2 Tool Panel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 35; // ngang panel DEMO WAVE: trên DefenseHud, dưới phòng lab
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            var root = canvasGo.transform;

            var cyan = new Color32(70, 216, 230, 255);
            var amber = new Color32(224, 158, 56, 255);
            var text = new Color32(240, 237, 230, 255);
            var anchor = new Vector2(0, .5f);
            Small(root, "Toggle", "BOSS 2 ẨN/HIỆN", anchor, new Vector2(12, 222), new Vector2(150, 30), () => body.SetActive(!body.activeSelf), new Vector2(0, 0));

            var panel = DefenseHud.Img(root, "Body", "ui_panel_metal", anchor, new Vector2(12, 216), new Vector2(304, 420), new Vector2(0, 1));
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 1.6f;
            panel.raycastTarget = true;
            body = panel.gameObject;
            var p = panel.transform;
            var top = new Vector2(0, 1);

            DefenseHud.Txt(p, "Title", "BOSS 2 TOOL", 18, cyan, TextAlignmentOptions.Left, top, new Vector2(18, -12), new Vector2(270, 24));
            spawnButton = Small(p, "Spawn", "GỌI BOSS 2", top, new Vector2(18, -40), new Vector2(130, 30), () => CallBoss(false));
            chainButton = Small(p, "Chain", "MINI → BOSS 2", top, new Vector2(156, -40), new Vector2(130, 30), () => CallBoss(true));
            statusText = DefenseHud.Txt(p, "Status", "", 13, text, TextAlignmentOptions.TopLeft, top, new Vector2(18, -76), new Vector2(270, 36));

            DefenseHud.Txt(p, "HpHeader", "ĐẶT MÁU → KÍCH SKILL", 13, amber, TextAlignmentOptions.Left, top, new Vector2(18, -114), new Vector2(270, 20));
            var hp = new[]
            {
                Small(p, "Hp75", "75%", top, new Vector2(18, -138), new Vector2(84, 28), () => SetHealth(.75f, "Không đổi pha.")),
                Small(p, "Hp50", "50% BAY", top, new Vector2(110, -138), new Vector2(84, 28),
                    () => SetHealth(FlightRatio - .01f, "Pha phải → bay, thiên thạch, trời cháy.")),
                Small(p, "Hp25", "25% HÚC", top, new Vector2(202, -138), new Vector2(84, 28),
                    () => SetHealth(ChargeRatio - .01f, "Pha trái → lao húc liên tục.")),
                Small(p, "Hp12", "12% CHOÁNG", top, new Vector2(18, -172), new Vector2(84, 28), ArmStun),
                Small(p, "Hp0", "0 CHẾT", top, new Vector2(110, -172), new Vector2(84, 28), () => SetHealth(0f, "Boss chết.")),
                Small(p, "Shield", "PHÁ KHIÊN", top, new Vector2(202, -172), new Vector2(84, 28), () => { var b = FindBoss(); if (b) BreakShield(b); }),
            };
            DefenseHud.Txt(p, "HpHint", "Mốc chỉ chuyển pha khi boss đúng pha (phải→bay, trái→húc).", 11,
                new Color32(174, 184, 207, 255), TextAlignmentOptions.Left, top, new Vector2(18, -202), new Vector2(270, 18));

            DefenseHud.Txt(p, "FxHeader", "HIỆU ỨNG (Boss2Fx)", 13, amber, TextAlignmentOptions.Left, top, new Vector2(18, -226), new Vector2(270, 20));
            Small(p, "FxPrev", "<", top, new Vector2(18, -250), new Vector2(32, 28), () => fxIndex = (fxIndex + AllFx.Length - 1) % AllFx.Length);
            fxText = DefenseHud.Txt(p, "Fx", "", 14, text, TextAlignmentOptions.Center, top, new Vector2(54, -250), new Vector2(196, 28));
            Small(p, "FxNext", ">", top, new Vector2(254, -250), new Vector2(32, 28), () => fxIndex = (fxIndex + 1) % AllFx.Length);
            var play = Small(p, "FxPlay", "PHÁT", top, new Vector2(18, -284), new Vector2(130, 28), PlayFx);
            var stop = Small(p, "FxStop", "TẮT HIỆU ỨNG LẶP", top, new Vector2(156, -284), new Vector2(130, 28), StopLoops);

            DefenseHud.Txt(p, "SkyHeader", "NỀN TRỜI", 13, amber, TextAlignmentOptions.Left, top, new Vector2(18, -322), new Vector2(270, 20));
            Small(p, "SkyOn", "TRỜI CHÁY", top, new Vector2(18, -346), new Vector2(130, 28), () => Boss2Events.RaiseSkyBurning(true));
            Small(p, "SkyReset", "RESET TRỜI", top, new Vector2(156, -346), new Vector2(130, 28), ResetSky);
            messageText = DefenseHud.Txt(p, "Message", "", 12, cyan, TextAlignmentOptions.TopLeft, top, new Vector2(18, -380), new Vector2(270, 32));

            needBoss = new Button[hp.Length + 2];
            hp.CopyTo(needBoss, 0);
            needBoss[hp.Length] = play;
            needBoss[hp.Length + 1] = stop;
        }

        private static Button Small(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size,
                                    UnityEngine.Events.UnityAction onClick, Vector2? pivot = null)
        {
            var img = DefenseHud.Img(parent, name, "ui_button", anchor, pos, size, pivot);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 3.2f;
            var b = DefenseHud.MakeButton(img);
            b.onClick.AddListener(onClick);
            DefenseHud.Txt(img.transform, "Label", label, size.y >= 30 ? 14 : 12, new Color32(240, 237, 230, 255), TextAlignmentOptions.Center,
                new Vector2(.5f, .5f), Vector2.zero, size, new Vector2(.5f, .5f));
            return b;
        }
    }
}
