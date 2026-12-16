using TMPro;
using Underlab.Art;
using Underlab.Core;
using Underlab.Game;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Underlab.UI.DefenseHud;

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
        private RectTransform panel, cursor;
        private GameObject sideCardsRoot;
        private MainMenuSettings settings;
        private Button[] buttons;
        private Button active;
        private TextMeshProUGUI runWaveVal, runHpVal, runPhaseVal;

        internal static PauseMenuController Build(GameObject group, GameManager game)
        {
            var view = group.AddComponent<PauseMenuController>();
            view.game = game;
            view.BuildView();
            game.ClosePauseSettings = view.CloseSettings;
            group.SetActive(false);
            return view;
        }

        internal void Show(bool visible)
        {
            if (visible == gameObject.activeSelf) return;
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
            panel.localScale = Vector3.one * Mathf.Max(0f, Mathf.Min(1f, (size.x - 40) / 420f, (size.y - 40) / 490f));
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            foreach (var button in buttons)
                if (selected == button.gameObject) { active = button; break; }
            if (active && cursor)
            {
                var rect = (RectTransform)active.transform;
                cursor.position = rect.TransformPoint(new Vector3(rect.rect.xMin - 18, rect.rect.center.y));
            }
        }

        private void BuildView()
        {
            var dim = Stretch(Img(transform, "Pause Dim", null, Vector2.zero, Vector2.zero, Vector2.zero));
            dim.color = new Color(0.05f, 0.08f, 0.14f, 0.80f);
            dim.raycastTarget = true;

            sideCardsRoot = new GameObject("SideCards", typeof(RectTransform));
            sideCardsRoot.transform.SetParent(transform, false);
            var sideRt = (RectTransform)sideCardsRoot.transform;
            sideRt.anchorMin = Vector2.zero;
            sideRt.anchorMax = Vector2.one;
            sideRt.offsetMin = sideRt.offsetMax = Vector2.zero;

            // Tiêu đề phụ phía trên giữa
            Txt(sideCardsRoot.transform, "SubHeader", "ĐÃ TẠM DỪNG", 14, TextMuted, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(260, 22), new Vector2(0.5f, 1));

            // Trên trái: Thẻ ĐIỀU KHIỂN
            var ctrlCard = Img(sideCardsRoot.transform, "ControlsCard", "ui_panel_metal", new Vector2(0, 1), new Vector2(24, -24), new Vector2(258, 226), new Vector2(0, 1));
            ctrlCard.type = Image.Type.Sliced;
            ctrlCard.pixelsPerUnitMultiplier = 1.6f;
            Txt(ctrlCard.transform, "Title", "ĐIỀU KHIỂN", 13, Amber, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(18, -14), new Vector2(220, 20));
            AddKeyRow(ctrlCard.transform, "A/D · Space", "Di chuyển · Bay", -44);
            AddKeyRow(ctrlCard.transform, "W/A/S/D", "Khoan lòng đất", -78);
            AddKeyRow(ctrlCard.transform, "E / T", "Nâng cấp / Trạm trộn", -112);
            AddKeyRow(ctrlCard.transform, "Chuột trái", "Ngắm & bắn pháo", -146);
            AddKeyRow(ctrlCard.transform, "1–4 · Q", "Đổi đạn · Rời pháo", -180);

            // Trên phải: Thẻ LƯỢT CHƠI HIỆN TẠI (chỉ dữ liệu thực tế)
            var runCard = Img(sideCardsRoot.transform, "RunCard", "ui_panel_metal", new Vector2(1, 1), new Vector2(-24, -24), new Vector2(252, 152), new Vector2(1, 1));
            runCard.type = Image.Type.Sliced;
            runCard.pixelsPerUnitMultiplier = 1.6f;
            Txt(runCard.transform, "Title", "LƯỢT CHƠI HIỆN TẠI", 13, Amber, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(18, -14), new Vector2(216, 20));
            runWaveVal = AddStatRow(runCard.transform, "Wave", "1 / 10", Cyan, -46);
            runHpVal = AddStatRow(runCard.transform, "Mái vòm", "500 / 500", CrimsonText, -80);
            runPhaseVal = AddStatRow(runCard.transform, "Pha hiện tại", "Đào quặng", TextPrimary, -114);

            // Bảng giữa: TẠM DỪNG
            var frame = Img(transform, "Pause Panel", "ui_panel_metal", Vector2.one * .5f,
                Vector2.zero, new Vector2(400, 444), Vector2.one * .5f);
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1.3f;
            panel = frame.rectTransform;

            var title = Txt(panel, "Title", "TẠM DỪNG", 34, TextPrimary, TextAlignmentOptions.Center,
                new Vector2(.5f, 1), new Vector2(0, -22), new Vector2(356, 44), new Vector2(.5f, 1));
            title.outlineColor = new Color32(14, 20, 34, 255);
            title.outlineWidth = .18f;
            Img(panel, "Divider", "ui_title_divider", new Vector2(.5f, 1), new Vector2(0, -72), new Vector2(332, 22), new Vector2(.5f, 1));

            var list = new GameObject("Actions", typeof(RectTransform), typeof(VerticalLayoutGroup));
            list.transform.SetParent(panel, false);
            Place((RectTransform)list.transform, new Vector2(.5f, 1), new Vector2(0, -112), new Vector2(316, 304), new Vector2(.5f, 1));
            var layout = list.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 16;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            buttons = new Button[]
            {
                AddButton(list.transform, "TIẾP TỤC CHƠI", game.TogglePause),
                AddButton(list.transform, "CÀI ĐẶT", OpenSettings),
                AddButton(list.transform, "VỀ MENU CHÍNH", game.ReturnToMenu),
                AddButton(list.transform, "THOÁT GAME", Quit)
            };
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = buttons[(i + buttons.Length - 1) % buttons.Length],
                    selectOnDown = buttons[(i + 1) % buttons.Length]
                };
            var cursorImg = Img(panel, "Selection Arrow", "ui_arrow_right", Vector2.zero, Vector2.zero, new Vector2(24, 24), Vector2.one * .5f);
            cursorImg.preserveAspect = true;
            cursor = cursorImg.rectTransform;
            active = buttons[0];
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)list.transform);
        }

        private static void AddKeyRow(Transform parent, string key, string desc, float y)
        {
            var cap = Img(parent, "Cap_" + key, "ui_keycap", new Vector2(0, 1), new Vector2(16, y), new Vector2(88, 24));
            cap.type = Image.Type.Sliced;
            cap.pixelsPerUnitMultiplier = 1.8f;
            Txt(cap.transform, "K", key, 11, CyanHi, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(82, 20), new Vector2(0.5f, 0.5f));
            Txt(parent, "D_" + key, desc, 13, TextPrimary, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(112, y), new Vector2(134, 24));
        }

        private static TextMeshProUGUI AddStatRow(Transform parent, string label, string value, Color valCol, float y)
        {
            Txt(parent, "L_" + label, label, 13, TextMuted, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(18, y), new Vector2(110, 24));
            return Txt(parent, "V_" + label, value, 15, valCol, TextAlignmentOptions.MidlineRight,
                new Vector2(1, 1), new Vector2(-18, y), new Vector2(112, 24), new Vector2(1, 1));
        }

        private Button AddButton(Transform parent, string caption, UnityAction action)
        {
            var image = Img(parent, caption, "ui_button", Vector2.zero, Vector2.zero, new Vector2(316, 62));
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1.5f;
            image.gameObject.AddComponent<LayoutElement>().preferredHeight = 62;
            var button = MakeButton(image);
            button.onClick.AddListener(action);
            Txt(image.transform, "Label", caption, 20, TextPrimary, TextAlignmentOptions.Center,
                Vector2.one * .5f, Vector2.zero, new Vector2(296, 52), Vector2.one * .5f);
            var trigger = image.gameObject.AddComponent<EventTrigger>();
            var hoverEvent = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            hoverEvent.callback.AddListener(_ => Select(button));
            trigger.triggers.Add(hoverEvent);
            return button;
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
