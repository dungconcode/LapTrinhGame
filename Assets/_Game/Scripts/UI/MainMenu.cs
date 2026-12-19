using DG.Tweening;
using TMPro;
using Underlab.Defense;
using Underlab.Game;
using Underlab.Mining;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Underlab.UI.DefenseHud;

namespace Underlab.UI
{
    public sealed class MainMenu : MonoBehaviour
    {
        [SerializeField] private TerrainConfig terrain;
        [SerializeField] private WaveConfig waves;
        [SerializeField] private Button continueButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private ControlsGuide controlsGuide;
        [SerializeField] private RectTransform newGameButton, enterHint;
        [SerializeField] private TextMeshProUGUI errorText;
        [SerializeField, Min(0f)] private float fadeToIntroDuration = .75f;
        [SerializeField] private AudioClip menuMusic;
        [SerializeField, Range(0f, 1f)] private float musicVolume = .065f;
        private AudioSource music;
        private float musicGain;
        private bool loading;
        private MainMenuSettings settings;

        private void OnEnable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Awake()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetInt("underlab.audio.master", 10) / 10f);
            if (menuMusic)
            {
                music = gameObject.AddComponent<AudioSource>();
                music.clip = menuMusic;
                music.loop = true;
                music.volume = 0f;
                music.Play();
            }
            var menuRoot = continueButton ? continueButton.GetComponentInParent<Canvas>()?.transform : transform;
            foreach (var label in (menuRoot ? menuRoot : transform).GetComponentsInChildren<TextMeshProUGUI>(true))
                label.font = GameFonts.MainTMP;
            ShowContinue(IsCompatible(SaveManager.LoadGame()));
        }

        private void ShowContinue(bool available)
        {
            if (continueButton) continueButton.gameObject.SetActive(available);
            if (newGameButton && newGameButton.parent && newGameButton.parent.GetComponent<LayoutGroup>())
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(newGameButton.parent as RectTransform);
                return;
            }
            if (available) return;
            if (newGameButton) newGameButton.anchoredPosition = new Vector2(0f, newGameButton.anchoredPosition.y);
            if (enterHint) enterHint.anchoredPosition = new Vector2(0f, enterHint.anchoredPosition.y);
        }

        private void Update()
        {
            if (music)
            {
                musicGain = loading
                    ? Mathf.MoveTowards(musicGain, 0f, Time.unscaledDeltaTime / Mathf.Max(.01f, fadeToIntroDuration))
                    : Mathf.MoveTowards(musicGain, 1f, Time.unscaledDeltaTime / 2f);
                music.volume = musicGain * musicVolume * Mathf.Clamp01(PlayerPrefs.GetInt("underlab.audio.music", 9) / 10f);
            }
            if (loading) return;
            var keyboard = Keyboard.current;
            if (settings?.IsOpen == true)
            {
                settings.UpdateView();
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) settings.Close();
                return;
            }
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (selected && controlsGuide && controlsGuide.OwnsSelection(selected))
            {
                // UI/Submit đã xử lý Enter chính, nhưng không nhận Enter trên bàn phím số.
                if (keyboard != null && keyboard.numpadEnterKey.wasPressedThisFrame)
                    ExecuteEvents.Execute(selected, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
                return;
            }
            if (selected && ((settingsButton && selected == settingsButton.gameObject) ||
                             (continueButton && selected == continueButton.gameObject))) return;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                NewGame();
        }

        public void OpenSettings()
        {
            if (loading || !settingsButton || settings?.IsOpen == true) return;
            if (settings == null) settings = new MainMenuSettings(settingsButton);
            settings.Open();
        }

        private bool IsCompatible(GameSaveData data) => data != null && terrain && waves &&
            data.width == terrain.width && data.depth == terrain.depth &&
            waves.waves != null && data.wave < waves.waves.Length;

        public void NewGame()
        {
            if (loading || settings?.IsOpen == true) return;
            if (!SaveManager.DeleteSave())
            {
                errorText.text = "Không thể tạo lượt chơi mới.";
                return;
            }
            FadeOut(() =>
            {
                SaveManager.PendingNewGame = true;
                SaveManager.LoadScene(SaveManager.IntroScene);
            });
        }

        public void ContinueGame()
        {
            if (loading || settings?.IsOpen == true) return;
            var data = SaveManager.LoadGame();
            if (!IsCompatible(data))
            {
                ShowContinue(false);
                errorText.text = "Không đọc được lượt chơi đã lưu.";
                return;
            }
            FadeOut(() =>
            {
                SaveManager.PendingLoad = data;
                SaveManager.LoadScene(data.scene);
            });
        }

        private void FadeOut(TweenCallback onFinished)
        {
            loading = true;
            var canvas = continueButton.GetComponentInParent<Canvas>();
            var overlay = Stretch(Img(canvas.transform, "Menu Fade Out", null, Vector2.zero, Vector2.zero, Vector2.zero));
            overlay.color = new Color(0f, 0f, 0f, 0f);
            overlay.raycastTarget = true;
            DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Append(overlay.DOFade(1f, fadeToIntroDuration).SetEase(Ease.InOutSine))
                .AppendInterval(.05f)
                .OnComplete(onFinished);
        }

        public void QuitGame()
        {
            if (loading || settings?.IsOpen == true) return;
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        internal static (Button continueButton, TextMeshProUGUI errorText) BuildView(Transform parent,
            UnityEngine.Events.UnityAction newGame, UnityEngine.Events.UnityAction continueGame)
        {
            Stretch(Img(parent, "Dim", null, Vector2.zero, Vector2.zero, Vector2.zero)).color = new Color(0.05f, 0.07f, 0.13f, 1f);
            var bg = Stretch(Img(parent, "Background", "ui_bg_mainmenu", Vector2.zero, Vector2.zero, Vector2.zero));
            bg.color = Color.white;
            bg.preserveAspect = false;

            // Khối tiêu đề góc trên trái theo HTML 01 · Menu chính
            Txt(parent, "Sector", "OUTPOST // SECTOR-09", 12, Amber, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(88, -56), new Vector2(360, 20));
            var title = Txt(parent, "Title", "UNDERLAB", 72, TextPrimary, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(88, -78), new Vector2(520, 76));
            title.outlineColor = new Color32(18, 26, 44, 255);
            title.outlineWidth = 0.22f;
            Txt(parent, "Subtitle", "THE LAST REACTOR", 18, Cyan, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(90, -158), new Vector2(420, 26));

            // Dock nút bên trái (Kim loại HP)
            var dock = Img(parent, "MenuDock", "ui_panel_metal", new Vector2(0, 1), new Vector2(88, -220), new Vector2(320, continueGame != null ? 214 : 146), new Vector2(0, 1));
            dock.type = Image.Type.Sliced;
            dock.pixelsPerUnitMultiplier = 1.4f;

            BigButton(dock.transform, "BẮT ĐẦU", new Vector2(0, -18), newGame, new Vector2(0.5f, 1));
            var continueButton = continueGame == null ? null :
                BigButton(dock.transform, "CHƠI TIẾP", new Vector2(0, -88), continueGame, new Vector2(0.5f, 1));

            // Thẻ điều khiển góc trên phải
            var panel = Img(parent, "Controls", "ui_panel_metal", new Vector2(1, 1), new Vector2(-32, -30), new Vector2(268, 178), new Vector2(1, 1));
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 1.6f;
            Txt(panel.transform, "Text",
                "<color=#46D8E6>WASD / Space</color>  Di chuyển · Bay · Khoan\n" +
                "<color=#46D8E6>E / T</color>  Nâng cấp · Trạm trộn\n" +
                "<color=#46D8E6>Chuột</color>  Ngắm & bắn pháo (1–4)\n" +
                "<color=#46D8E6>Esc</color>  Tạm dừng",
                13, TextPrimary, TextAlignmentOptions.MidlineLeft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(236, 150), new Vector2(0.5f, 0.5f));

            var errorText = Txt(parent, "SaveError", "", 15, CrimsonText, TextAlignmentOptions.Left,
                new Vector2(0, 1), new Vector2(88, -450), new Vector2(420, 24));
            Txt(parent, "EnterHint", "(Nhấn Enter để bắt đầu)", 13, TextMuted, TextAlignmentOptions.Left,
                new Vector2(0, 0), new Vector2(88, 28), new Vector2(280, 22), new Vector2(0, 0));
            return (continueButton, errorText);
        }
    }
}
