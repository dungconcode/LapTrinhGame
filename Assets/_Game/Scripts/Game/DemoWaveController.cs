using TMPro;
using Underlab.Core;
using Underlab.Defense;
using Underlab.Lab;
using Underlab.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Underlab.Game
{
    /// <summary>
    /// Điều khiển scene demo (Demo_Scene): vào chơi ngay, đạn đặc biệt và tài nguyên vô hạn,
    /// panel chọn đội hình quái và nút bắt đầu wave tức thì.
    /// Không sửa asset: làm việc trên bản sao WaveConfig tạo lúc chạy.
    /// Scene khác Main_Scene => GameManager không ghi save.
    /// </summary>
    public class DemoWaveController : MonoBehaviour
    {
        public GameManager game;
        public Turret turret;
        [Tooltip("Số đạn mỗi loại luôn được nạp lại")]
        [Min(1)] public int ammoRefill = 999;
        [Tooltip("Mỗi loại tài nguyên trong kho luôn được bù về ít nhất số này")]
        [Min(1)] public int resourceRefill = 999;
        [Tooltip("Máu base tụt dưới tỉ lệ này thì tự hồi đầy (khi bật Base bất tử)")]
        [Range(0f, 1f)] public float immortalThreshold = 0.3f;
        public bool immortalBase = true;

        // Thứ tự khớp WaveSpawner.Spawn: melee, flying, ranged, bosses
        private static readonly EnemyKind[] Kinds = { EnemyKind.Melee, EnemyKind.Flying, EnemyKind.Ranged, EnemyKind.Boss };
        private static readonly string[] KindNames = { "Cận chiến", "Bay", "Bắn xa", "Mini boss" };
        private static readonly int[] KindMax = { 40, 40, 40, 5 };
        private const int DemoWaveCount = 999;           // wave vô tận (hết mảng => Victory)
        private const float IdleSeconds = 3599f;         // pha đào gần như không tự hết giờ

        private WaveConfig source, demo;
        private WaveSpawner spawner;
        private ResourceBank bank;
        private LabStation lab;
        private readonly int[] counts = new int[4];
        private readonly int[] alive = new int[4];
        private int template;                            // wave mẫu (0-based) lấy đội hình + độ khó

        private Canvas canvas;
        private GameObject body;
        private TextMeshProUGUI templateText, totalText, statusText, mainLabel, immortalLabel;
        private readonly TextMeshProUGUI[] countTexts = new TextMeshProUGUI[4];
        private Button mainButton, bossButton;
        private bool collapsed;

        private void Awake()
        {
            if (!game) game = FindFirstObjectByType<GameManager>();
            if (!turret) turret = FindFirstObjectByType<Turret>();
            if (!game || !game.config || !game.spawner)
            {
                Debug.LogError("[Demo] Thiếu GameManager / WaveConfig / WaveSpawner trong scene.", this);
                enabled = false;
                return;
            }
            spawner = game.spawner;
            bank = FindFirstObjectByType<ResourceBank>();
            lab = FindFirstObjectByType<LabStation>();
            source = game.config;
            demo = Instantiate(source);
            demo.name = source.name + " (Demo)";
            // Độ khó lấy từ wave mẫu => tắt hệ số tăng dần theo số thứ tự wave.
            demo.healthPercentPerWave = 0;
            demo.speedPercentPerWave = 0;
            demo.waves = new WaveConfig.Wave[DemoWaveCount];
            for (int i = 0; i < demo.waves.Length; i++) demo.waves[i] = new WaveConfig.Wave { miningSeconds = IdleSeconds, melee = 0 };
            game.config = demo;
            spawner.config = demo;
            LoadTemplate(0);
            BuildPanel();
        }

        private void Start()
        {
            if (enabled) game.StartRun();
        }

        private void OnDestroy()
        {
            if (demo) Destroy(demo);
        }

        private void Update()
        {
            // Đạn vô hạn: nạp lại mọi loại đạn đặc biệt mỗi frame.
            if (turret)
                for (int i = 1; i < turret.Ammunition.Length; i++)
                    turret.Ammunition[i] = ammoRefill;
            RefillResources();

            var hp = game.baseHealth;
            if (immortalBase && hp && game.Started && hp.Current > 0 && hp.Current < hp.Maximum * immortalThreshold) hp.Restore();
        }

        // Tài nguyên vô hạn: vừa tiêu là bù lại ngay. Băng gửi về base thành Nước nên không cần bù Băng.
        private void RefillResources()
        {
            if (lab) lab.FillOxygen();
            if (!bank) return;
            int[] balances = null;
            foreach (ResourceType type in System.Enum.GetValues(typeof(ResourceType)))
            {
                if (type == ResourceType.Ice || bank.Balance(type) >= resourceRefill) continue;
                balances ??= bank.CaptureBalances();
                balances[(int)type] = resourceRefill;
            }
            if (balances != null) bank.RestoreBalances(balances);
        }

        private void LateUpdate() => Refresh();

        // ============================== Wave ==================================

        private void LoadTemplate(int index)
        {
            template = Mathf.Clamp(index, 0, source.waves.Length - 1);
            var w = source.waves[template];
            counts[0] = w.melee; counts[1] = w.flying; counts[2] = w.ranged; counts[3] = w.bosses;
        }

        private int Total => counts[0] + counts[1] + counts[2] + counts[3];

        private void StartWave() => StartDemoWave(bossOnly: false);

        private void StartDemoWave(bool bossOnly)
        {
            if (!game.Started || game.Paused || game.Phase != GamePhase.Mining || (!bossOnly && Total == 0)) return;
            // Gọi riêng boss theo wave gốc, giữ đội hình người chơi đang chỉnh.
            int index = bossOnly ? System.Array.FindIndex(source.waves, wave => wave.bosses > 0) : template;
            if (index < 0) return;
            var src = source.waves[index];
            var w = demo.waves[game.Wave];
            w.melee = bossOnly ? 0 : counts[0];
            w.flying = bossOnly ? 0 : counts[1];
            w.ranged = bossOnly ? 0 : counts[2];
            w.bosses = bossOnly ? 1 : counts[3];
            w.spawnDelay = src.spawnDelay;
            // Máu/tốc độ quái giống wave mẫu trong game gốc.
            w.healthScale = source.GetHealthScale(index);
            w.speedScale = source.GetSpeedScale(index);
            game.BeginWave();
        }

        // Dừng wave: dọn quái => GameManager tự kết thúc wave và về pha đào.
        private void StopWave()
        {
            if (game.Phase == GamePhase.Defense) spawner.Stop();
        }

        private void MainClicked()
        {
            if (game.Phase == GamePhase.Defense) StopWave();
            else StartWave();
        }

        // ============================== UI (Kim loại HP) ======================

        private void BuildPanel()
        {
            var canvasGo = new GameObject("Demo Panel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 35; // trên DefenseHud (30), dưới phòng lab (40)
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasGo.transform;

            var corner = new Vector2(1, 0);
            Small(root, "Toggle", "DEMO ẨN/HIỆN", corner, new Vector2(-130, 420), new Vector2(144, 30), () =>
            {
                collapsed = !collapsed;
                body.SetActive(!collapsed);
            }, new Vector2(1, 0));

            var panel = DefenseHud.Img(root, "Body", "ui_panel_metal", corner, new Vector2(-12, 12), new Vector2(304, 404), new Vector2(1, 0));
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 1.6f;
            panel.raycastTarget = true; // chặn click xuyên panel
            body = panel.gameObject;
            var p = panel.transform;
            var top = new Vector2(0, 1);

            var cyan = new Color32(70, 216, 230, 255);
            var amber = new Color32(224, 158, 56, 255);
            var textPrimary = new Color32(240, 237, 230, 255);
            var textMuted = new Color32(174, 184, 207, 255);

            DefenseHud.Txt(p, "Title", "DEMO WAVE", 18, cyan, TextAlignmentOptions.Left, top, new Vector2(18, -12), new Vector2(132, 24));
            bossButton = Small(p, "SpawnBoss", "GỌI MINI BOSS", top, new Vector2(152, -9), new Vector2(132, 28),
                () => StartDemoWave(bossOnly: true));
            DefenseHud.Txt(p, "Ammo", "Đạn (phím 1–4) + tài nguyên: <color=#F7CA72>VÔ HẠN</color>", 13, textPrimary, TextAlignmentOptions.Left, top, new Vector2(18, -38), new Vector2(270, 20));

            DefenseHud.Txt(p, "TemplateLabel", "Wave mẫu", 14, textPrimary, TextAlignmentOptions.Left, top, new Vector2(18, -66), new Vector2(110, 28));
            Small(p, "TplPrev", "<", top, new Vector2(152, -66), new Vector2(32, 28), () => LoadTemplate(template - 1));
            templateText = DefenseHud.Txt(p, "Template", "", 15, textPrimary, TextAlignmentOptions.Center, top, new Vector2(186, -66), new Vector2(64, 28));
            Small(p, "TplNext", ">", top, new Vector2(252, -66), new Vector2(32, 28), () => LoadTemplate(template + 1));

            DefenseHud.Txt(p, "Header", "QUÁI TRONG WAVE", 13, amber, TextAlignmentOptions.Left, top, new Vector2(18, -104), new Vector2(270, 20));
            for (int i = 0; i < Kinds.Length; i++)
            {
                int k = i;
                float y = -130 - i * 36;
                DefenseHud.Txt(p, "Name" + i, KindNames[i], 14, textPrimary, TextAlignmentOptions.Left, top, new Vector2(18, y), new Vector2(130, 28));
                Small(p, "Minus" + i, "−", top, new Vector2(152, y), new Vector2(32, 28), () => counts[k] = Mathf.Max(0, counts[k] - 1));
                countTexts[i] = DefenseHud.Txt(p, "Count" + i, "0", 15, textPrimary, TextAlignmentOptions.Center, top, new Vector2(186, y), new Vector2(64, 28));
                Small(p, "Plus" + i, "+", top, new Vector2(252, y), new Vector2(32, 28), () => counts[k] = Mathf.Min(KindMax[k], counts[k] + 1));
            }
            totalText = DefenseHud.Txt(p, "Total", "", 13, textMuted, TextAlignmentOptions.Left, top, new Vector2(18, -276), new Vector2(270, 20));

            var main = DefenseHud.Img(p, "Main", "ui_button", new Vector2(0.5f, 1), new Vector2(0, -302), new Vector2(268, 44), new Vector2(0.5f, 1));
            main.type = Image.Type.Sliced;
            main.pixelsPerUnitMultiplier = 1.9f;
            mainButton = DefenseHud.MakeButton(main);
            mainButton.onClick.AddListener(MainClicked);
            mainLabel = DefenseHud.Txt(main.transform, "Label", "", 17, textPrimary, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(254, 40), new Vector2(0.5f, 0.5f));

            statusText = DefenseHud.Txt(p, "Status", "", 12, textPrimary, TextAlignmentOptions.TopLeft, top, new Vector2(18, -352), new Vector2(270, 20));

            Small(p, "Heal", "Hồi máu base", top, new Vector2(18, -372), new Vector2(128, 24), () => { if (game.baseHealth) game.baseHealth.Restore(); });
            immortalLabel = Small(p, "Immortal", "", top, new Vector2(152, -372), new Vector2(134, 24), () => immortalBase = !immortalBase)
                .GetComponentInChildren<TextMeshProUGUI>();
        }

        private static Button Small(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size,
                                    UnityEngine.Events.UnityAction onClick, Vector2? pivot = null)
        {
            var img = DefenseHud.Img(parent, name, "ui_button", anchor, pos, size, pivot);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 3.2f;
            var b = DefenseHud.MakeButton(img);
            b.onClick.AddListener(onClick);
            DefenseHud.Txt(img.transform, "Label", label, size.y >= 28 ? 14 : 12, new Color32(240, 237, 230, 255), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f));
            return b;
        }

        private void Refresh()
        {
            if (!canvas) return;
            // Không che cây nâng cấp và menu tạm dừng.
            canvas.enabled = !game.Paused && !(turret && turret.shop && turret.shop.Open);
            if (!body || !body.activeSelf) return;
            templateText.text = $"{template + 1}/{source.waves.Length}";
            for (int i = 0; i < counts.Length; i++) countTexts[i].text = counts[i].ToString();
            totalText.text = $"Tổng {Total} quái · máu x{source.GetHealthScale(template):0.##} · tốc độ x{source.GetSpeedScale(template):0.##}";
            immortalLabel.text = immortalBase ? "Bất tử: BẬT" : "Bất tử: TẮT";

            bool defense = game.Phase == GamePhase.Defense;
            bossButton.interactable = game.Started && !game.Paused && game.Phase == GamePhase.Mining;
            mainLabel.text = defense ? "DỪNG WAVE" : "BẮT ĐẦU WAVE";
            mainButton.interactable = game.Started && !game.Paused &&
                (defense || (game.Phase == GamePhase.Mining && Total > 0));

            if (defense)
            {
                System.Array.Clear(alive, 0, alive.Length);
                foreach (var e in spawner.pool.Enemies)
                {
                    if (!e.gameObject.activeSelf) continue;
                    int k = System.Array.IndexOf(Kinds, e.Kind);
                    if (k >= 0) alive[k]++;
                }
                statusText.text = $"Còn: {alive[0]} cận · {alive[1]} bay · {alive[2]} xa · {alive[3]} boss" +
                                  (spawner.Spawning ? " (đang ra)" : "");
            }
            else
                statusText.text = game.Phase == GamePhase.Mining ? $"Sẵn sàng wave {game.Wave + 1}" : game.Phase.ToString();
        }
    }
}
