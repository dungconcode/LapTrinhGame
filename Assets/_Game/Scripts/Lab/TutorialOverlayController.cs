using TMPro;
using Underlab.Art;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlab.Lab
{
    public sealed class TutorialOverlayController : MonoBehaviour
    {
        private LabStation station;
        private RectTransform root, key, card;
        private Image mask;
        private TextMeshProUGUI message;
        private Button confirm;
        private Material material;
        private EventSystem events;
        private bool navigation;
        private readonly Vector3[] corners = new Vector3[4];
        private static readonly Vector2 Center = new(.5f, .5f);
        private static readonly Color CyanHi = new Color32(184, 252, 255, 255);
        private static readonly Color TextPrimary = new Color32(240, 237, 230, 255);

        internal static TutorialOverlayController Create(LabStation station)
        {
            var go = new GameObject("Hướng dẫn pha chế", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(TutorialOverlayController));
            go.transform.SetParent(station.transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            var overlay = go.GetComponent<TutorialOverlayController>();
            overlay.Build(station);
            return overlay;
        }

        private void Build(LabStation owner)
        {
            station = owner;
            root = (RectTransform)transform;
            key = LabUi.Img(root, "Phím bàn pha chế", "ui_keycap", new Vector2(.5f, .27f), Vector2.zero,
                new Vector2(88, 52), Center, sliced: true, ppuMul: 1.2f).rectTransform;
            LabUi.Txt(key, "Phím", "[T]", 26, CyanHi, TextAlignmentOptions.Center, Center,
                Vector2.zero, key.sizeDelta, Center);
            mask = LabUi.Img(root, "Spotlight", null, Center, Vector2.zero, Vector2.zero, Center);
            mask.rectTransform.anchorMin = Vector2.zero;
            mask.rectTransform.anchorMax = Vector2.one;
            mask.raycastTarget = true;
            material = new Material(Resources.Load<Shader>("SpotlightMask"));
            mask.material = material;
            mask.gameObject.AddComponent<TutorialRaycastGate>().Owner = this;
            card = LabUi.Img(root, "Hướng dẫn", "ui_panel_metal", Center, Vector2.zero, new Vector2(442, 140),
                Center, sliced: true, ppuMul: 1.4f).rectTransform;
            message = LabUi.Txt(card, "Nội dung", "", 16, TextPrimary, TextAlignmentOptions.Center, Center,
                Vector2.zero, new Vector2(400, 108), Center);
            message.textWrappingMode = TextWrappingModes.Normal;
            confirm = LabUi.Btn(card, "ĐÃ HIỂU", Center, new Vector2(0, -42), new Vector2(148, 36),
                station.AcknowledgeTutorialFormula, Center, 15f);
            var hover = ArtDatabase.GetSprite("ui_button_hover");
            var pressed = ArtDatabase.GetSprite("ui_button_pressed");
            if (hover != null || pressed != null)
            {
                confirm.transition = Selectable.Transition.SpriteSwap;
                confirm.spriteState = new SpriteState { highlightedSprite = hover, selectedSprite = hover, pressedSprite = pressed };
            }
            events = EventSystem.current;
            if (events)
            {
                navigation = events.sendNavigationEvents;
                events.sendNavigationEvents = false;
                events.SetSelectedGameObject(null);
            }
            Canvas.ForceUpdateCanvases();
            LateUpdate();
        }

        internal RectTransform AllowedTarget()
        {
            var view = station.TutorialView;
            return station.TutorialStage switch
            {
                LabTutorialStage.Mix => view.IngredientTarget(station.MixSlot),
                _ when station.TutorialHeatEnabled => view.TemperatureTarget,
                LabTutorialStage.Craft when station.CanStartReaction() => view.CraftTarget,
                LabTutorialStage.Close => view.CloseTarget,
                _ => null
            };
        }

        private Rect Bounds(RectTransform rt)
        {
            rt.GetWorldCorners(corners);
            // Các canvas phòng lab và tutorial đều là Screen Space Overlay.
            Vector2 min = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private void LateUpdate()
        {
            if (!station || !station.TutorialInProgress) return;
            var stage = station.TutorialStage;
            var view = station.TutorialView;
            RectTransform target = key;
            bool reading = stage == LabTutorialStage.ReadFormula;
            key.gameObject.SetActive(stage == LabTutorialStage.OpenLab);
            confirm.gameObject.SetActive(reading);
            message.rectTransform.anchoredPosition = reading ? new Vector2(0, 18) : Vector2.zero;
            string label;
            int steps = station.UsesHeatConfig ? 6 : 5;
            switch (stage)
            {
                case LabTutorialStage.ReadFormula:
                    target = view.FormulaTarget;
                    label = $"<color=#46D8E6>2/{steps} · ĐỌC PHƯƠNG TRÌNH</color>\nNhìn vào tỷ lệ bên dưới phương trình để biết mỗi mẻ đạn cần bao nhiêu nguyên liệu.";
                    break;
                case LabTutorialStage.Mix:
                    int slot = station.MixSlot;
                    var item = station.CurrentRecipe.ingredients[slot];
                    target = view.IngredientTarget(slot);
                    label = $"<color=#46D8E6>3/{steps} · CHỌN TỶ LỆ</color>\nBấm + để tăng {item.displayName} lên {station.Required(slot)} ({station.GetIngredientAmount(slot)}/{station.Required(slot)}). Oxy đã được đong theo số mẻ tối đa.";
                    break;
                case LabTutorialStage.Heat:
                    target = view.TemperatureTarget;
                    label = "<color=#46D8E6>4/6 · CHỈNH NHIỆT ĐỘ</color>\nMỗi lần mở bàn, vùng Tối ưu đổi vị trí và độ rộng. Kéo kim vào vùng này hoặc bấm + / −. Khi phản ứng, nhớ kéo kim về giữa vùng trước khi nhiệt quá cao.";
                    break;
                case LabTutorialStage.Craft when station.TutorialHeatEnabled:
                    target = view.TemperatureTarget;
                    label = "<color=#46D8E6>5/6 · GIỮ NHIỆT</color>\nNhiệt đang tăng. Khi kim gần mép phải, kéo sang trái hoặc bấm − để đưa kim về giữa vùng Tối ưu. Lặp lại cho tới khi pha xong.";
                    break;
                case LabTutorialStage.Craft:
                    target = view.CraftTarget;
                    label = station.State is ReactionState.Reacting or ReactionState.TemperatureWarning
                        ? "<color=#46D8E6>4/5 · ĐANG PHA CHẾ</color>\nChờ phản ứng hoàn tất để nhận đạn."
                        : $"<color=#46D8E6>{steps - 1}/{steps} · PHA CHẾ</color>\nTỷ lệ đã chuẩn! Bấm PHẢN ỨNG để pha {station.GetPreviewOutput()} viên đạn.";
                    break;
                case LabTutorialStage.Close:
                    target = view.CloseTarget;
                    label = $"<color=#46D8E6>{steps}/{steps} · HOÀN TẤT</color>\nĐạn đã được nạp vào pháo. Bấm [T] hoặc nút đóng để trở lại căn cứ.";
                    break;
                default:
                    label = $"<color=#46D8E6>1/{steps} · BÀN PHA CHẾ</color>\nBạn đã có Lưu huỳnh và Nước! Bấm [T] để mở bàn pha chế hóa học.";
                    break;
            }
            if (message.text != label) message.text = label;
            Rect bounds = Bounds(target);
            if (reading)
            {
                var ratio = Bounds(view.RatioTarget);
                bounds.min = Vector2.Min(bounds.min, ratio.min);
                bounds.max = Vector2.Max(bounds.max, ratio.max);
            }
            float scale = root.GetComponent<Canvas>().scaleFactor;
            material.SetVector("_Hole", new Vector4(bounds.center.x, bounds.center.y,
                bounds.width / 2 + 5 * scale, bounds.height / 2 + 5 * scale));
            material.SetFloat("_Pulse", .75f + .25f * Mathf.Sin(Time.unscaledTime * 4));
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, bounds.center, null, out var pos);
            Vector2 half = card.sizeDelta / 2;
            float offset = bounds.height / (2 * scale) + half.y + 12;
            pos.y += pos.y > 0 ? -offset : offset;
            pos.x = Mathf.Clamp(pos.x, root.rect.xMin + half.x, root.rect.xMax - half.x);
            pos.y = Mathf.Clamp(pos.y, root.rect.yMin + half.y, root.rect.yMax - half.y);
            card.anchoredPosition = pos;
        }

        private void OnDisable()
        {
            if (events) events.sendNavigationEvents = navigation;
        }

        private void OnDestroy()
        {
            if (!material) return;
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
        }
    }

    internal sealed class TutorialRaycastGate : MonoBehaviour, ICanvasRaycastFilter
    {
        internal TutorialOverlayController Owner;
        public bool IsRaycastLocationValid(Vector2 position, Camera camera)
        {
            var allowed = Owner ? Owner.AllowedTarget() : null;
            return !allowed || !RectTransformUtility.RectangleContainsScreenPoint(allowed, position, null);
        }
    }
}
