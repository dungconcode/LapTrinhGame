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
        [SerializeField] private RectTransform newGameButton, enterHint;
        [SerializeField] private TextMeshProUGUI errorText;
        [SerializeField, Min(0f)] private float fadeToIntroDuration = .75f;
        private bool loading;
        private MainMenuSettings settings;

        private void Awake()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetInt("underlab.audio.master", 10) / 10f);
            foreach (var label in GetComponentsInChildren<TextMeshProUGUI>(true))
                label.font = GameFonts.MainTMP;
            ShowContinue(IsCompatible(SaveManager.LoadGame()));
        }

        private void ShowContinue(bool available)
        {
            continueButton.gameObject.SetActive(available);
            if (newGameButton && newGameButton.parent && newGameButton.parent.GetComponent<HorizontalLayoutGroup>())
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(newGameButton.parent as RectTransform);
                return;
            }
            if (available) return;
            newGameButton.anchoredPosition = new Vector2(0f, newGameButton.anchoredPosition.y);
            enterHint.anchoredPosition = new Vector2(0f, enterHint.anchoredPosition.y);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (settings?.IsOpen == true)
            {
                settings.UpdateView();
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) settings.Close();
                return;
            }
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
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
            loading = true;
            var canvas = continueButton.GetComponentInParent<Canvas>();
            var overlay = Stretch(Img(canvas.transform, "Fade to Intro", null, Vector2.zero, Vector2.zero, Vector2.zero));
            overlay.color = new Color(0f, 0f, 0f, 0f);
            overlay.raycastTarget = true;
            DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                .Append(overlay.DOFade(1f, fadeToIntroDuration).SetEase(Ease.InOutSine))
                .AppendInterval(.05f)
                .OnComplete(() =>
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
            loading = true;
            SaveManager.PendingLoad = data;
            SaveManager.LoadScene(SaveManager.GameplayScene);
        }

        internal static (Button continueButton, TextMeshProUGUI errorText) BuildView(Transform parent,
            UnityEngine.Events.UnityAction newGame, UnityEngine.Events.UnityAction continueGame)
        {
            Stretch(Img(parent, "Dim", null, Vector2.zero, Vector2.zero, Vector2.zero)).color = new Color(0.04f, 0.03f, 0.1f, 1f);
            var bg = Stretch(Img(parent, "Background", "ui_bg_mainmenu", Vector2.zero, Vector2.zero, Vector2.zero));
            bg.color = new Color(1, 1, 1, 0.55f);
            bg.preserveAspect = false;
            var logo = Img(parent, "Logo", "ui_logo", new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(480, 240), new Vector2(0.5f, 1));
            logo.preserveAspect = true;

            var panel = Img(parent, "Controls", "ui_panel", new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(560, 210), new Vector2(0.5f, 0.5f));
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 1.5f;
            Txt(panel.transform, "Text",
                "<color=#3FE0D0>Đào quặng · Về base · Sống qua 10 wave</color>\n" +
                "A/D: đi   ·   Space: bay   ·   W/S: khoan\n" +
                "E: cửa hàng ở base   ·   Esc: tạm dừng\n" +
                "Gần máy tính: chuột trái để dùng  ·  1–4: chọn đạn  ·  Q: thoát",
                18, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 180), new Vector2(0.5f, 0.5f));

            float newGameX = continueGame == null ? 0f : 140f;
            BigButton(parent, "BẮT ĐẦU", new Vector2(newGameX, 90), newGame);
            var continueButton = continueGame == null ? null :
                BigButton(parent, "CHƠI TIẾP", new Vector2(-140, 90), continueGame);
            var errorText = Txt(parent, "SaveError", "", 16, new Color(1f, .35f, .35f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(540, 24), new Vector2(0.5f, 0));
            Txt(parent, "EnterHint", "(hoặc Enter)", 14, new Color(1, 1, 1, 0.5f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0), new Vector2(newGameX, 66), new Vector2(200, 20), new Vector2(0.5f, 0));
            return (continueButton, errorText);
        }

    }
}
