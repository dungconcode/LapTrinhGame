using TMPro;
using Underlab.Art;
using Underlab.Game;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Underlab.UI.DefenseHud;

namespace Underlab.UI
{
    public sealed class PauseMenuController : MonoBehaviour
    {
        private GameManager game;
        private RectTransform panel, cursor;
        private MainMenuSettings settings;
        private Button[] buttons;
        private Button active;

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
            if (visible) Select(buttons[0]);
        }

        private void LateUpdate()
        {
            if (settings?.IsOpen == true) { settings.UpdateView(); return; }
            var size = ((RectTransform)transform).rect.size;
            panel.localScale = Vector3.one * Mathf.Max(0f, Mathf.Min(1f, (size.x - 28) / 490, (size.y - 28) / 550));
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            foreach (var button in buttons)
                if (selected == button.gameObject) { active = button; break; }
            if (active)
            {
                var rect = (RectTransform)active.transform;
                cursor.position = rect.TransformPoint(new Vector3(rect.rect.xMin - 17, rect.rect.center.y));
            }
        }

        private void BuildView()
        {
            var dim = Stretch(Img(transform, "Pause Dim", null, Vector2.zero, Vector2.zero, Vector2.zero));
            dim.color = new Color32(10, 5, 20, 180);
            dim.raycastTarget = true;
            var frame = Img(transform, "Pause Panel", "ui_panel_settings_bg", Vector2.one * .5f,
                Vector2.zero, new Vector2(490, 550), Vector2.one * .5f);
            frame.type = Image.Type.Sliced;
            panel = frame.rectTransform;
            var title = Txt(panel, "Title", "TẠM DỪNG", 55, new Color32(255, 230, 128, 255), TextAlignmentOptions.Center,
                new Vector2(.5f, 1), new Vector2(0, -21), new Vector2(448, 70), new Vector2(.5f, 1));
            title.outlineColor = new Color32(35, 11, 38, 255);
            title.outlineWidth = .2f;
            Img(panel, "Divider", "ui_title_divider", new Vector2(.5f, 1), new Vector2(0, -96), new Vector2(414, 34), new Vector2(.5f, 1));

            var list = new GameObject("Actions", typeof(RectTransform), typeof(VerticalLayoutGroup));
            list.transform.SetParent(panel, false);
            Place((RectTransform)list.transform, new Vector2(.5f, 1), new Vector2(0, -147), new Vector2(370, 360), new Vector2(.5f, 1));
            var layout = list.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 22;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            buttons = new Button[]
            {
                AddButton(list.transform, "TIẾP TỤC", game.TogglePause),
                AddButton(list.transform, "CÀI ĐẶT", OpenSettings),
                AddButton(list.transform, "VỀ MÀN HÌNH CHÍNH", game.ReturnToMenu),
                AddButton(list.transform, "THOÁT GAME", Quit)
            };
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = buttons[(i + buttons.Length - 1) % buttons.Length],
                    selectOnDown = buttons[(i + 1) % buttons.Length] };
            cursor = Img(panel, "Selection Arrow", "ui_arrow_right", Vector2.zero, Vector2.zero, new Vector2(26, 26), Vector2.one * .5f).rectTransform;
            active = buttons[0];
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)list.transform);
        }

        private Button AddButton(Transform parent, string caption, UnityAction action)
        {
            var image = Img(parent, caption, "ui_btn_normal", Vector2.zero, Vector2.zero, new Vector2(370, 70));
            image.type = Image.Type.Sliced;
            image.gameObject.AddComponent<LayoutElement>().preferredHeight = 70;
            var button = MakeButton(image);
            button.transition = Selectable.Transition.SpriteSwap;
            var hover = ArtDatabase.GetSprite("ui_btn_hover");
            button.spriteState = new SpriteState { highlightedSprite = hover, selectedSprite = hover,
                pressedSprite = ArtDatabase.GetSprite("ui_btn_pressed") };
            button.onClick.AddListener(action);
            Txt(image.transform, "Label", caption, 33, Color.white, TextAlignmentOptions.Center,
                Vector2.one * .5f, Vector2.zero, new Vector2(356, 55), Vector2.one * .5f);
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
            settings ??= new MainMenuSettings(buttons[1], () => panel.gameObject.SetActive(true));
            panel.gameObject.SetActive(false);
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
