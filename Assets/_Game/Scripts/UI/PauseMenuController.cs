using TMPro;
using Underlab.Core;
using Underlab.Game;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlab.UI
{
    /// <summary>
    /// Màn hình Tạm dừng theo bộ Kim loại HP (HTML 06 · Tạm dừng):
    ///  - Trên trái: thẻ Điều khiển với ui_keycap
    ///  - Trên phải: thẻ Lượt chơi hiện tại (Wave, Máu mái vòm, Pha — dữ liệu thật)
    ///  - Giữa: bảng Tạm dừng với 4 nút chức năng đang có
    /// </summary>
    public sealed class PauseMenuController : MonoBehaviour
    {
        private GameManager game;
        [SerializeField] private RectTransform panel, cursor;
        [SerializeField] private GameObject sideCardsRoot;
        private MainMenuSettings settings;
        [SerializeField] private Button[] buttons;
        private Button active;
        [SerializeField] private TextMeshProUGUI runWaveVal, runHpVal, runPhaseVal;

        private Vector3 panelScale;

        internal void Initialize(GameManager manager)
        {
            if (game) return;
            if (!HudBindings.Validate(this)) return;
            if (buttons.Length != 4)
            {
                Debug.LogError("[PauseMenuController] buttons cần đủ 4 nút.", this);
                return;
            }
            game = manager;
            game.ClosePauseSettings = CloseSettings;
            panelScale = panel.localScale;
            UnityAction[] actions = { game.TogglePause, OpenSettings, game.ReturnToMenu, Quit };
            for (int i = 0; i < buttons.Length; i++)
            {
                var button = buttons[i];
                button.onClick.AddListener(actions[i]);
                var trigger = button.GetComponent<EventTrigger>();
                if (!trigger)
                {
                    Debug.LogError($"[PauseMenuController] Thiếu EventTrigger trên buttons[{i}]", this);
                    continue;
                }
                foreach (var entry in trigger.triggers)
                    if (entry.eventID == EventTriggerType.PointerEnter)
                        entry.callback.AddListener(_ => Select(button));
            }
        }

        internal void Show(bool visible)
        {
            if (!game || visible == gameObject.activeSelf) return;
            if (!visible)
            {
                CloseSettings();
                var events = EventSystem.current;
                if (events && events.currentSelectedGameObject && events.currentSelectedGameObject.transform.IsChildOf(transform))
                    events.SetSelectedGameObject(null);
            }
            gameObject.SetActive(visible);
            if (visible)
            {
                RefreshRunInfo();
                Select(buttons[0]);
            }
        }

        private void RefreshRunInfo()
        {
            if (!game) return;
            int total = game.config && game.config.waves != null ? game.config.waves.Length : 10;
            if (runWaveVal) runWaveVal.text = $"{Mathf.Min(game.Wave + 1, total)} / {total}";
            if (runHpVal && game.baseHealth) runHpVal.text = $"{game.baseHealth.Current} / {game.baseHealth.Maximum}";
            if (runPhaseVal) runPhaseVal.text = game.Phase == GamePhase.Defense ? "Phòng thủ" : "Đào quặng";
        }

        private void LateUpdate()
        {
            if (settings?.IsOpen == true) { settings.UpdateView(); return; }
            var size = ((RectTransform)transform).rect.size;
            panel.localScale = panelScale * Mathf.Max(0f, Mathf.Min(1f, (size.x - 40) / panel.rect.width, (size.y - 40) / panel.rect.height));
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            foreach (var button in buttons)
                if (selected == button.gameObject) { active = button; break; }
            if (active && cursor)
            {
                var rect = (RectTransform)active.transform;
                cursor.position = rect.TransformPoint(new Vector3(rect.rect.xMin - 18, rect.rect.center.y));
            }
        }

        private void Select(Button button)
        {
            active = button;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(button.gameObject);
        }

        private void OpenSettings()
        {
            settings ??= new MainMenuSettings(buttons[1], () =>
            {
                panel.gameObject.SetActive(true);
                if (sideCardsRoot) sideCardsRoot.SetActive(true);
            });
            panel.gameObject.SetActive(false);
            if (sideCardsRoot) sideCardsRoot.SetActive(false);
            settings.Open();
        }

        private bool CloseSettings()
        {
            if (settings?.IsOpen != true) return false;
            settings.Close();
            return true;
        }

        private static void Quit()
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }
}
