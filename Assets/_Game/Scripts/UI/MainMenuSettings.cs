using TMPro;
using Underlab.Art;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlab.UI
{
    /// <summary>
    /// Hộp thoại Cài đặt theo bộ Kim loại HP (HTML 07 · Cài đặt).
    /// Giữ nguyên toàn bộ chức năng đang chạy: Âm lượng tổng, Âm nhạc, Mặc định, Hủy, Lưu và điều hướng bàn phím.
    /// </summary>
    internal sealed class MainMenuSettings
    {
        private const float Width = 980f, Height = 560f;
        private const int Maximum = 10, DefaultMusic = 9;
        private static readonly Color32 Cyan = new Color32(70, 216, 230, 255);
        private static readonly Color32 Amber = new Color32(224, 158, 56, 255);
        private static readonly Color32 TextPrimary = new Color32(240, 237, 230, 255);

        private readonly Button opener;
        private readonly RectTransform overlay, panel;
        private readonly VolumeRow sound, music;
        private readonly UnityAction onClosed;

        public bool IsOpen => overlay.gameObject.activeSelf;

        public MainMenuSettings(Button opener, UnityAction onClosed = null)
        {
            this.opener = opener;
            opener.gameObject.AddComponent<SettingsButtonHover>();
            this.onClosed = onClosed;
            var canvas = opener.GetComponentInParent<Canvas>().rootCanvas;
            var dim = AddRect(canvas.transform, "Settings Overlay").gameObject.AddComponent<Image>();
            overlay = dim.rectTransform;
            Stretch(overlay);
            dim.color = new Color(0.05f, 0.07f, 0.13f, 0.84f);
            overlay.gameObject.SetActive(false);

            panel = AddRect(overlay, "Settings Panel");
            panel.sizeDelta = new Vector2(Width, Height);
            var frame = Artwork(panel, "Outer Frame", "ui_panel_metal", 0, 0, Width, Height);
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1.0f;

            Label(panel, "Title", "CÀI ĐẶT", 240, 22, 500, 56, 42, TextPrimary);
            Artwork(panel, "Title Divider", "ui_title_divider", 234, 82, 512, 24);

            var inner = Artwork(panel, "Inner Card", "ui_panel_inset_metal", 46, 122, Width - 92, 306);
            inner.type = Image.Type.Sliced;
            inner.pixelsPerUnitMultiplier = 1.2f;

            Label(inner.transform, "Section", "ÂM THANH", 28, 18, 240, 30, 20, Amber, TextAlignmentOptions.MidlineLeft);

            sound = new VolumeRow(inner.transform, "ÂM LƯỢNG TỔNG", "icon_audio_master", 74);
            music = new VolumeRow(inner.transform, "NHẠC NỀN", "icon_audio_music", 182);

            var cancel = AddFooterButton("HỦY", 150, Close);
            var defaults = AddFooterButton("MẶC ĐỊNH", 370, () => SetValues(Maximum, DefaultMusic));
            var save = AddFooterButton("ÁP DỤNG", 590, Save);

            Navigate(sound.Slider, defaults, music.Slider);
            Navigate(music.Slider, sound.Slider, defaults);
            Navigate(cancel, music.Slider, sound.Slider, right: defaults);
            Navigate(defaults, music.Slider, sound.Slider, left: cancel, right: save);
            Navigate(save, music.Slider, sound.Slider, left: defaults);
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
            var available = overlay.rect.size - new Vector2(36f, 36f);
            var scale = Mathf.Max(0f, Mathf.Min(1f, Mathf.Min(available.x / Width, available.y / Height)));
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
            var button = AddButton(panel, caption, "ui_button", x, 456, 200, 62, click);
            var image = (Image)button.targetGraphic;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1.5f;
            button.transition = Selectable.Transition.SpriteSwap;
            var hover = ArtDatabase.GetSprite("ui_button_hover");
            button.spriteState = new SpriteState
            {
                highlightedSprite = hover,
                pressedSprite = ArtDatabase.GetSprite("ui_button_pressed")
            };
            button.gameObject.AddComponent<SettingsButtonHover>();
            Label(button.transform, "Label", caption, 0, 0, 200, 60, 22, TextPrimary);
            return button;
        }

        private sealed class VolumeRow
        {
            public Slider Slider { get; }
            private readonly Image marker;
            private readonly Button decrease, increase;
            private readonly TMP_Text valueLabel;
            private readonly Image fill;

            public VolumeRow(Transform parent, string caption, string iconId, int y)
            {
                var rowBg = Artwork(parent, $"{caption} Bg", "ui_panel_inset_metal", 24, y, 840, 82);
                rowBg.type = Image.Type.Sliced;
                rowBg.pixelsPerUnitMultiplier = 1.6f;

                marker = Artwork(rowBg.transform, "Marker", "ui_arrow_right", 14, 27, 26, 26);
                marker.preserveAspect = true;
                var icon = Artwork(rowBg.transform, "Icon", iconId, 46, 21, 38, 38);
                icon.preserveAspect = true;
                Label(rowBg.transform, "Caption", caption, 96, 18, 250, 44, 22, TextPrimary, TextAlignmentOptions.MidlineLeft);

                decrease = AddButton(rowBg.transform, "Decrease", "ui_arrow_left", 358, 23, 34, 34, () => Adjust(-1));
                ((Image)decrease.targetGraphic).preserveAspect = true;

                var area = Place(rowBg.transform, "Slider", 404, 15, 310, 50);
                area.gameObject.AddComponent<Image>().color = Color.clear;
                Slider = area.gameObject.AddComponent<Slider>();
                Slider.transition = Selectable.Transition.None;
                Slider.maxValue = Maximum;
                Slider.wholeNumbers = true;

                var track = Artwork(area, "Track", "ui_slider_track_bg", 0, 14, 310, 22);
                track.type = Image.Type.Sliced;
                track.pixelsPerUnitMultiplier = 1.0f;

                var fillArea = Place(area, "Fill Area", 6, 18, 298, 14);
                var fillImg = Artwork(fillArea, "Fill", "ui_slider_fill", 0, 0, 298, 14);
                Stretch(fillImg.rectTransform);
                fillImg.type = Image.Type.Sliced;
                fillImg.color = Color.white;
                fill = fillImg;
                Slider.fillRect = fillImg.rectTransform;

                var handleArea = Place(area, "Handle Area", 0, 5, 310, 40);
                var handle = Artwork(handleArea, "Handle", "ui_slider_handle", 0, 0, 30, 40);
                handle.preserveAspect = true;
                handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                handle.rectTransform.sizeDelta = new Vector2(30f, 0f);
                handle.rectTransform.anchoredPosition = Vector2.zero;
                Slider.handleRect = handle.rectTransform;

                increase = AddButton(rowBg.transform, "Increase", "ui_arrow_right", 724, 23, 34, 34, () => Adjust(1));
                ((Image)increase.targetGraphic).preserveAspect = true;

                valueLabel = Label(rowBg.transform, "Value", "", 766, 18, 60, 44, 26, Cyan);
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
            label.outlineColor = new Color32(14, 20, 34, 255);
            label.outlineWidth = 0.16f;
            label.raycastTarget = false;
            return label;
        }
    }
}
