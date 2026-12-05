using TMPro;
using Underlab.Art;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlab.UI
{
    internal sealed class MainMenuSettings
    {
        private const float Width = 1200f, Height = 896f;
        private const int Maximum = 10, DefaultMusic = 9;
        private static readonly Color32 Cream = new Color32(255, 230, 128, 255);

        private readonly Button opener;
        private readonly RectTransform overlay, panel;
        private readonly VolumeRow sound, music;
        private readonly UnityAction onClosed;

        public bool IsOpen => overlay.gameObject.activeSelf;

        public MainMenuSettings(Button opener, UnityAction onClosed = null)
        {
            this.opener = opener;
            this.onClosed = onClosed;
            var canvas = opener.GetComponentInParent<Canvas>().rootCanvas;
            var dim = AddRect(canvas.transform, "Settings Overlay").gameObject.AddComponent<Image>();
            overlay = dim.rectTransform;
            Stretch(overlay);
            dim.color = new Color(0.08f, 0.03f, 0.13f, 0.84f);
            overlay.gameObject.SetActive(false);

            panel = AddRect(overlay, "Settings Panel");
            panel.sizeDelta = new Vector2(Width, Height);
            var frame = Artwork(panel, "Outer Frame", "ui_panel_settings_bg", 0, 0, Width, Height);
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 0.65f;
            frame.color = new Color32(200, 163, 210, 255);
            var body = Artwork(panel, "Inner Frame", "ui_panel_settings_bg", 15, 14, 1170, 786);
            body.type = Image.Type.Sliced;

            Label(panel, "Title", "CÀI ĐẶT", 300, 38, 600, 95, 78, Cream);
            Artwork(panel, "Title Divider", "ui_title_divider", 244, 137, 712, 50);

            sound = new VolumeRow(panel, "ÂM THANH", 242);
            music = new VolumeRow(panel, "ÂM NHẠC", 345);
            var defaults = AddButton(panel, "Defaults", null, 465, 692, 270, 74,
                () => SetValues(Maximum, DefaultMusic));
            Label(defaults.transform, "Label", "MẶC ĐỊNH", 0, 0, 270, 74, 44, Color.white);
            var cancel = AddFooterButton("HỦY", 400, Close);
            var save = AddFooterButton("LƯU", 610, Save);

            Navigate(sound.Slider, defaults, music.Slider);
            Navigate(music.Slider, sound.Slider, defaults);
            Navigate(defaults, music.Slider, cancel);
            Navigate(cancel, defaults, sound.Slider, right: save);
            Navigate(save, defaults, sound.Slider, left: cancel);
        }

        public void Open()
        {
            SetValues(Mathf.Clamp(PlayerPrefs.GetInt("underlab.audio.master", Maximum), 0, Maximum),
                Mathf.Clamp(PlayerPrefs.GetInt("underlab.audio.music", DefaultMusic), 0, Maximum));
            sound.Highlight(false);
            music.Highlight(true);
            overlay.SetAsLastSibling();
            overlay.gameObject.SetActive(true);
            Select(music.Slider.gameObject);
            UpdateView();
        }

        public void Close()
        {
            overlay.gameObject.SetActive(false);
            onClosed?.Invoke();
            Select(opener.gameObject);
        }

        public void UpdateView()
        {
            var available = overlay.rect.size - new Vector2(24f, 24f);
            var scale = Mathf.Max(0f, Mathf.Min(available.x / Width, available.y / Height));
            panel.localScale = Vector3.one * scale;

            if (!EventSystem.current) return;
            var selected = EventSystem.current.currentSelectedGameObject;
            if (selected == sound.Slider.gameObject || selected == music.Slider.gameObject)
            {
                sound.Highlight(selected == sound.Slider.gameObject);
                music.Highlight(selected == music.Slider.gameObject);
            }
        }

        private void Save()
        {
            PlayerPrefs.SetInt("underlab.audio.master", (int)sound.Slider.value);
            PlayerPrefs.SetInt("underlab.audio.music", (int)music.Slider.value);
            PlayerPrefs.Save();
            AudioListener.volume = sound.Slider.value / Maximum;
            Close();
        }

        private void SetValues(int soundValue, int musicValue)
        {
            sound.SetValue(soundValue);
            music.SetValue(musicValue);
        }

        private Button AddFooterButton(string caption, int x, UnityAction click)
        {
            var button = AddButton(panel, caption, "ui_btn_normal", x, 808, 190, 62, click);
            var image = (Image)button.targetGraphic;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 0.55f;
            button.transition = Selectable.Transition.SpriteSwap;
            var hover = ArtDatabase.GetSprite("ui_btn_hover");
            button.spriteState = new SpriteState
            {
                highlightedSprite = hover,
                selectedSprite = hover,
                pressedSprite = ArtDatabase.GetSprite("ui_btn_pressed")
            };
            Label(button.transform, "Label", caption, 0, 0, 190, 58, 35, Color.white);
            return button;
        }

        private sealed class VolumeRow
        {
            public Slider Slider { get; }
            private readonly Image marker;
            private readonly Button decrease, increase;
            private readonly TMP_Text valueLabel;
            private readonly Image fill;

            public VolumeRow(Transform parent, string caption, int y)
            {
                marker = Artwork(parent, $"{caption} Marker", "ui_arrow_right", 81, y + 27, 32, 32);
                Label(parent, caption, caption, 130, y, 320, 83, 52, Color.white, TextAlignmentOptions.MidlineLeft);

                var area = Place(parent, $"{caption} Slider", 530, y + 13, 474, 56);
                area.gameObject.AddComponent<Image>().color = Color.clear;
                Slider = area.gameObject.AddComponent<Slider>();
                Slider.transition = Selectable.Transition.None;
                Slider.maxValue = Maximum;
                Slider.wholeNumbers = true;

                var track = Artwork(area, "Track", "ui_slider_track_bg", -9, 12, 492, 32);
                track.type = Image.Type.Sliced;
                track.pixelsPerUnitMultiplier = 0.5f;

                var fillArea = Place(area, "Fill Area", 0, 12, 474, 32);
                var mask = AddRect(fillArea, "Fill Mask");
                Stretch(mask);
                mask.gameObject.AddComponent<RectMask2D>();
                // Cắt phần tô theo giá trị để các vạch chia giữ nguyên vị trí khi kéo.
                fill = Artwork(mask, "Fill", "ui_slider_fill", 0, 0, 95, 16);
                fill.type = Image.Type.Tiled;
                fill.rectTransform.localScale = new Vector3(5f, 2f, 1f);
                Slider.fillRect = mask;

                var handleArea = Place(area, "Handle Area", 0, 7, 474, 42);
                var handle = Artwork(handleArea, "Handle", "ui_slider_handle", 0, 0, 24, 42);
                handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                handle.rectTransform.sizeDelta = new Vector2(24f, 0f);
                handle.rectTransform.anchoredPosition = Vector2.zero;
                Slider.handleRect = handle.rectTransform;

                valueLabel = Label(parent, $"{caption} Value", "", 1020, y, 60, 83, 38, Color.white);
                decrease = AddButton(parent, $"{caption} Decrease", "ui_arrow_left", 465, y + 22, 42, 42, () => Adjust(-1));
                increase = AddButton(parent, $"{caption} Increase", "ui_arrow_right", 1090, y + 22, 42, 42, () => Adjust(1));
                decrease.navigation = new Navigation { mode = Navigation.Mode.None };
                increase.navigation = new Navigation { mode = Navigation.Mode.None };
                Slider.onValueChanged.AddListener(RefreshValue);
            }

            public void SetValue(int value)
            {
                Slider.SetValueWithoutNotify(value);
                RefreshValue(Slider.value);
            }

            public void Highlight(bool selected)
            {
                marker.enabled = selected;
                decrease.gameObject.SetActive(selected);
                increase.gameObject.SetActive(selected);
            }

            private void Adjust(int amount)
            {
                Slider.value += amount;
                Select(Slider.gameObject);
            }

            private void RefreshValue(float value)
            {
                fill.enabled = value > 0f;
                valueLabel.SetText("{0}", value);
            }
        }

        private static void Select(GameObject target)
        {
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(target);
        }

        private static void Navigate(Selectable item, Selectable up, Selectable down,
            Selectable left = null, Selectable right = null)
        {
            item.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down,
                selectOnLeft = left, selectOnRight = right
            };
        }

        private static RectTransform AddRect(Transform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform Place(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = AddRect(parent, name);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Image Artwork(Transform parent, string name, string id, float x, float y, float width, float height)
        {
            var image = Place(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
            image.sprite = ArtDatabase.GetSprite(id);
            image.raycastTarget = false;
            return image;
        }

        private static Button AddButton(Transform parent, string name, string id, float x, float y,
            float width, float height, UnityAction click)
        {
            var image = Artwork(parent, name, id, x, y, width, height);
            if (id == null) image.color = Color.clear;
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(click);
            return button;
        }

        private static TMP_Text Label(Transform parent, string name, string caption, float x, float y,
            float width, float height, float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var label = Place(parent, name, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = GameFonts.MainTMP;
            label.text = caption;
            label.fontSize = size;
            label.alignment = alignment;
            label.color = color;
            label.outlineColor = new Color32(35, 11, 38, 255);
            label.outlineWidth = 0.2f;
            label.raycastTarget = false;
            return label;
        }
    }
}
