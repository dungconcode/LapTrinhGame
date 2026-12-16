using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Underlab.Art;
using Underlab.Lab;
using Underlab.UI;

namespace Underlab.EditorTools.Lab
{
    /// <summary>
    /// Prefab Builder cho Trạm Trộn (Reference Resolution 1920x1080) theo bộ UI mới Kim loại HP + Sổ công thức giấy
    /// và bộ hình vẽ tay trong Assets/_Game/Art/lab/ (qua ArtDatabase).
    /// Đồng bộ cả Prefabs/Lab/ChemistryLabUI.prefab và Resources/ChemistryLabUI.prefab.
    /// Chạy menu: Underlab/Lab/Setup ChemistryLab Assets & Prefabs
    /// </summary>
    public static class ChemistryLabSetupTool
    {
        private const string PrefabDir = "Assets/_Game/Prefabs/Lab";
        private const string ResourcesDir = "Assets/_Game/Resources";

        private static readonly Color32 Cyan = new Color32(70, 216, 230, 255);
        private static readonly Color32 CyanHi = new Color32(184, 252, 255, 255);
        private static readonly Color32 Amber = new Color32(224, 158, 56, 255);
        private static readonly Color32 AmberLight = new Color32(247, 202, 114, 255);
        private static readonly Color32 TextPrimary = new Color32(240, 237, 230, 255);
        private static readonly Color32 TextMuted = new Color32(174, 184, 207, 255);
        private static readonly Color32 ParchmentInk = new Color32(38, 29, 21, 255);
        private static readonly Color32 ParchmentSub = new Color32(94, 72, 48, 255);

        [MenuItem("Underlab/Lab/Setup ChemistryLab Assets & Prefabs")]
        public static void SetupAll()
        {
            EnsureDir(PrefabDir);
            EnsureDir(ResourcesDir);

            BuildAllPrefabs();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ChemistryLab] Đã cập nhật 7 Prefabs Trạm Trộn theo bộ UI mới & đồng bộ Resources/ChemistryLabUI.prefab!");
        }

        private static void EnsureDir(string path)
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        }

        private static Sprite Spr(string id) => ArtDatabase.GetSprite(id);

        private static void BuildAllPrefabs()
        {
            var tabPrefab = BuildAmmoTabPrefab();
            var ingPrefab = BuildIngredientSlotPrefab();
            var tempPrefab = BuildTemperatureBarPrefab();
            var reactorPrefab = BuildReactorVisualPrefab();
            var processPrefab = BuildReactionProcessPrefab(tempPrefab);
            var resultPrefab = BuildResultPanelPrefab();
            BuildMainChemistryLabUIPrefab(tabPrefab, ingPrefab, reactorPrefab, processPrefab, resultPrefab);
        }

        private static GameObject SavePrefab(GameObject root, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static Image AddImg(Transform parent, string name, string artId, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 anchoredPos, Vector2 sizeDelta, Image.Type type = Image.Type.Simple, float ppuMul = 1f, Color? color = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            var img = go.GetComponent<Image>();
            img.sprite = artId != null ? Spr(artId) : null;
            img.type = type;
            if (type == Image.Type.Sliced) img.pixelsPerUnitMultiplier = ppuMul;
            if (color.HasValue) img.color = color.Value;
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI AddTmp(Transform parent, string name, string text, float size, Color col,
            TextAlignmentOptions align, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 sizeDelta, bool autoSize = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            var t = go.GetComponent<TextMeshProUGUI>();
            t.font = GameFonts.MainTMP;
            t.text = text;
            t.fontSize = size;
            t.color = col;
            t.alignment = align;
            t.richText = true;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            if (autoSize)
            {
                t.enableAutoSizing = true;
                t.fontSizeMin = Mathf.Max(13f, size * 0.72f);
                t.fontSizeMax = size;
            }
            return t;
        }

        private static Button MakeSwapButton(Image img)
        {
            img.raycastTarget = true;
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState
            {
                highlightedSprite = Spr("ui_button_hover"),
                selectedSprite = Spr("ui_button_hover"),
                pressedSprite = Spr("ui_button_pressed")
            };
            return btn;
        }

        private static GameObject BuildAmmoTabPrefab()
        {
            var go = new GameObject("LabAmmoTab", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LabAmmoTab));
            ((RectTransform)go.transform).sizeDelta = new Vector2(280, 86);
            var bg = go.GetComponent<Image>();
            bg.sprite = Spr("ui_button");
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 1.4f;

            var icon = AddImg(go.transform, "Icon", "icon_ammo_acid",
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(54, 58));
            icon.preserveAspect = true;

            var label = AddTmp(go.transform, "Label", "Đạn Axit", 23, TextPrimary, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 0), new Vector2(1, 1), new Vector2(36, 0), new Vector2(-92, 0), true);

            var tab = go.GetComponent<LabAmmoTab>();
            var so = new SerializedObject(tab);
            so.FindProperty("button").objectReferenceValue = go.GetComponent<Button>();
            so.FindProperty("background").objectReferenceValue = bg;
            so.FindProperty("iconImage").objectReferenceValue = icon;
            so.FindProperty("labelText").objectReferenceValue = label;
            so.FindProperty("normalSprite").objectReferenceValue = Spr("ui_button");
            so.FindProperty("selectedSprite").objectReferenceValue = Spr("ui_button_hover");
            so.FindProperty("hoverSprite").objectReferenceValue = Spr("ui_button_hover");
            so.FindProperty("disabledSprite").objectReferenceValue = Spr("ui_panel_inset_metal");
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(go, $"{PrefabDir}/LabAmmoTab.prefab");
        }

        private static GameObject BuildIngredientSlotPrefab()
        {
            var go = new GameObject("LabIngredientSlot", typeof(RectTransform), typeof(LabIngredientSlot));
            ((RectTransform)go.transform).sizeDelta = new Vector2(182, 286);

            // Khung ô kim loại phía sau lọ
            var frame = AddImg(go.transform, "SlotFrame", "ui_mix_slot_empty",
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -116), new Vector2(168, 212), Image.Type.Sliced, 1.0f);

            // Nhãn số lượng có trong kho phía trên lọ
            var availBg = AddImg(go.transform, "AvailableBg", "ui_panel_inset_metal",
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -22), new Vector2(138, 30), Image.Type.Sliced, 1.8f);
            var availTxt = AddTmp(availBg.transform, "AvailableText", "Kho: 0", 16, TextPrimary, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);

            // Lọ nguyên liệu vẽ tay
            var jar = AddImg(go.transform, "Container", "lab_jar_sulfur",
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -118), new Vector2(118, 152));
            jar.preserveAspect = true;

            // Thẻ ký hiệu hóa học (TMP, không nhúng chữ vào ảnh)
            var symBg = AddImg(go.transform, "SymbolBg", "ui_keycap",
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -196), new Vector2(78, 34), Image.Type.Sliced, 1.5f);
            var sym = AddTmp(symBg.transform, "Symbol", "S", 20, CyanHi, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);

            // Hàng nút điều chỉnh [-] [ 0 ] [+]
            var minusImg = AddImg(go.transform, "MinusBtn", "ui_button",
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-58, 28), new Vector2(46, 44), Image.Type.Sliced, 2.6f);
            var minusBtn = MakeSwapButton(minusImg);
            AddTmp(minusImg.transform, "Txt", "−", 28, TextPrimary, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var qtyBg = AddImg(go.transform, "QtyBg", "ui_panel_inset_metal",
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 28), new Vector2(62, 42), Image.Type.Sliced, 1.8f);
            var qtyTxt = AddTmp(qtyBg.transform, "Qty", "0", 24, TextPrimary, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);

            var plusImg = AddImg(go.transform, "PlusBtn", "ui_button",
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(58, 28), new Vector2(46, 44), Image.Type.Sliced, 2.6f);
            var plusBtn = MakeSwapButton(plusImg);
            AddTmp(plusImg.transform, "Txt", "+", 28, CyanHi, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var slot = go.GetComponent<LabIngredientSlot>();
            var so = new SerializedObject(slot);
            so.FindProperty("slotFrame").objectReferenceValue = frame;
            so.FindProperty("containerImage").objectReferenceValue = jar;
            so.FindProperty("symbolText").objectReferenceValue = sym;
            so.FindProperty("availableText").objectReferenceValue = availTxt;
            so.FindProperty("quantityText").objectReferenceValue = qtyTxt;
            so.FindProperty("minusButton").objectReferenceValue = minusBtn;
            so.FindProperty("plusButton").objectReferenceValue = plusBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(go, $"{PrefabDir}/LabIngredientSlot.prefab");
        }

        private static GameObject BuildTemperatureBarPrefab()
        {
            var go = new GameObject("LabTemperatureBar", typeof(RectTransform), typeof(LabTemperatureBar));
            ((RectTransform)go.transform).sizeDelta = new Vector2(468, 146);

            // Header: Tiêu đề + Giá trị nhiệt + Icon trạng thái
            var title = AddTmp(go.transform, "Title", "NHIỆT PHẢN ỨNG", 18, Amber, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(124, -22), new Vector2(220, 28));
            var valTxt = AddTmp(go.transform, "TempValue", "50°", 24, CyanHi, TextAlignmentOptions.MidlineRight,
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-106, -22), new Vector2(96, 30));
            var statusIcon = AddImg(go.transform, "WarningIcon", "lab_icon_temp_valid",
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-32, -22), new Vector2(36, 36));
            statusIcon.preserveAspect = true;

            // Hàng giữa: nút giảm nhiệt, track kéo/bấm được, nút tăng nhiệt
            var coolImg = AddImg(go.transform, "CoolDownBtn", "lab_icon_cool",
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(48, 48));
            coolImg.preserveAspect = true;
            coolImg.raycastTarget = true;
            var coolBtn = coolImg.gameObject.AddComponent<Button>();

            var heatImg = AddImg(go.transform, "HeatUpBtn", "lab_icon_heat",
                new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-28, 0), new Vector2(48, 48));
            heatImg.preserveAspect = true;
            heatImg.raycastTarget = true;
            var heatBtn = heatImg.gameObject.AddComponent<Button>();

            var trackGo = new GameObject("BarTrack", typeof(RectTransform), typeof(Image));
            trackGo.transform.SetParent(go.transform, false);
            var track = (RectTransform)trackGo.transform;
            track.anchorMin = track.anchorMax = new Vector2(0.5f, 0.5f);
            track.anchoredPosition = Vector2.zero;
            track.sizeDelta = new Vector2(340, 38);
            // Bắt raycast để kéo & bấm trực tiếp trên thanh nhiệt
            trackGo.GetComponent<Image>().color = new Color(0, 0, 0, 0.01f);
            trackGo.GetComponent<Image>().raycastTarget = true;

            AddImg(track, "Frame", "ui_bar_frame",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Image.Type.Sliced, 1f);
            AddImg(track, "Gradient", "ui_bar_fill_heat",
                Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-10, -10), Image.Type.Sliced, 1f, Color.white);
            var targetZone = AddImg(track, "TargetZone", "lab_temp_target_zone",
                new Vector2(0.35f, 0), new Vector2(0.65f, 1), Vector2.zero, new Vector2(0, -4), Image.Type.Sliced, 1f);
            var indicator = AddImg(track, "Indicator", "lab_temp_indicator",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28, 52));
            indicator.preserveAspect = true;

            // Nhãn 3 vùng: Thấp / Tối ưu / Cao
            var lowTxt = AddTmp(go.transform, "LowLabel", "Thấp", 16, Cyan, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 0), new Vector2(0, 0), new Vector2(114, 22), new Vector2(100, 26));
            var optTxt = AddTmp(go.transform, "OptLabel", "Tối ưu", 16, new Color32(105, 224, 96, 255), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(110, 26));
            var hiTxt = AddTmp(go.transform, "HighLabel", "Cao", 16, new Color32(245, 144, 154, 255), TextAlignmentOptions.MidlineRight,
                new Vector2(1, 0), new Vector2(1, 0), new Vector2(-114, 22), new Vector2(100, 26));

            var tb = go.GetComponent<LabTemperatureBar>();
            var so = new SerializedObject(tb);
            so.FindProperty("barTrack").objectReferenceValue = track;
            so.FindProperty("targetZoneRect").objectReferenceValue = targetZone.rectTransform;
            so.FindProperty("targetZoneImage").objectReferenceValue = targetZone;
            so.FindProperty("indicatorRect").objectReferenceValue = indicator.rectTransform;
            so.FindProperty("statusIcon").objectReferenceValue = statusIcon;
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("temperatureValueText").objectReferenceValue = valTxt;
            so.FindProperty("lowLabel").objectReferenceValue = lowTxt;
            so.FindProperty("optimalLabel").objectReferenceValue = optTxt;
            so.FindProperty("highLabel").objectReferenceValue = hiTxt;
            so.FindProperty("heatUpButton").objectReferenceValue = heatBtn;
            so.FindProperty("coolDownButton").objectReferenceValue = coolBtn;
            so.FindProperty("lowSprite").objectReferenceValue = Spr("lab_icon_temp_low");
            so.FindProperty("validSprite").objectReferenceValue = Spr("lab_icon_temp_valid");
            so.FindProperty("overheatSprite").objectReferenceValue = Spr("lab_icon_temp_overheat");
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(go, $"{PrefabDir}/LabTemperatureBar.prefab");
        }

        private static GameObject BuildReactorVisualPrefab()
        {
            var go = new GameObject("LabReactorVisual", typeof(RectTransform), typeof(LabReactorVisual));
            ((RectTransform)go.transform).sizeDelta = new Vector2(320, 360);

            // 5 lớp bình phản ứng căn pixel khớp 320x360
            var reactorBase = AddImg(go.transform, "ReactorBase", "lab_reactor_base",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            reactorBase.preserveAspect = true;

            var heaterGo = AddImg(go.transform, "HeaterGlow", null,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 94), new Vector2(200, 120));
            var heaterAnim = heaterGo.gameObject.AddComponent<LabSpriteAnimator>();

            var coolerGo = AddImg(go.transform, "CoolerFan", null,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(118, 86), new Vector2(104, 104));
            var coolerAnim = coolerGo.gameObject.AddComponent<LabSpriteAnimator>();

            var glassBack = AddImg(go.transform, "GlassBack", "lab_reactor_glass_back",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            glassBack.preserveAspect = true;

            var liquid = AddImg(go.transform, "Liquid", "lab_reactor_liquid",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Image.Type.Simple, 1f, new Color(0.36f, 0.94f, 0.26f, 0.92f));
            liquid.preserveAspect = true;
            // Anchor pivot xuống đáy vùng chất lỏng để scale Y thay đổi mức chất lỏng tự nhiên
            liquid.rectTransform.pivot = new Vector2(0.5f, 0.32f);

            var bubbleGo = AddImg(go.transform, "BubbleAnimation", null,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(180, 190));
            var bubbleAnim = bubbleGo.gameObject.AddComponent<LabSpriteAnimator>();

            var glassFront = AddImg(go.transform, "GlassFront", "lab_reactor_glass_front",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            glassFront.preserveAspect = true;

            var vaporGo = AddImg(go.transform, "VaporVFX", null,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -48), new Vector2(210, 210));
            var vaporAnim = vaporGo.gameObject.AddComponent<LabSpriteAnimator>();

            var reactionLight = AddImg(go.transform, "ReactionLight", "lab_reactor_glow",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Image.Type.Simple, 1f, new Color(0.4f, 1f, 0.3f, 0.24f));
            reactionLight.preserveAspect = true;

            var successGo = AddImg(go.transform, "SuccessVFX", null,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 12), new Vector2(290, 290));
            var successAnim = successGo.gameObject.AddComponent<LabSpriteAnimator>();

            var rv = go.GetComponent<LabReactorVisual>();
            var so = new SerializedObject(rv);
            so.FindProperty("reactorBase").objectReferenceValue = reactorBase;
            so.FindProperty("heaterGlow").objectReferenceValue = heaterAnim;
            so.FindProperty("coolerFan").objectReferenceValue = coolerAnim;
            so.FindProperty("glassBack").objectReferenceValue = glassBack;
            so.FindProperty("liquid").objectReferenceValue = liquid;
            so.FindProperty("bubbleAnimation").objectReferenceValue = bubbleAnim;
            so.FindProperty("glassFront").objectReferenceValue = glassFront;
            so.FindProperty("vaporVFX").objectReferenceValue = vaporAnim;
            so.FindProperty("reactionLight").objectReferenceValue = reactionLight;
            so.FindProperty("successVFX").objectReferenceValue = successAnim;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(go, $"{PrefabDir}/LabReactorVisual.prefab");
        }

        private static GameObject BuildReactionProcessPrefab(GameObject tempBarPrefab)
        {
            var go = new GameObject("LabReactionProcess", typeof(RectTransform), typeof(Image), typeof(LabReactionProcess));
            ((RectTransform)go.transform).sizeDelta = new Vector2(1548, 192);
            var bg = go.GetComponent<Image>();
            bg.sprite = Spr("ui_panel_metal");
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 1.2f;

            // Tiêu đề quy trình phản ứng
            var hdr = AddImg(go.transform, "HeaderPill", "ui_panel_inset_metal",
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(620, 34), Image.Type.Sliced, 1.8f);
            AddTmp(hdr.transform, "Title", "QUY TRÌNH PHẢN ỨNG  <color=#AEB8CF>(Mô phỏng đơn giản trong game)</color>", 18, AmberLight,
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var proc = go.GetComponent<LabReactionProcess>();
            var so = new SerializedObject(proc);
            var slotsProp = so.FindProperty("stepSlots");
            slotsProp.arraySize = 4;

            for (int i = 0; i < 4; i++)
            {
                float x = -638 + i * 190;
                var slotRoot = AddImg(go.transform, $"Step_{i}", "ui_panel_inset_metal",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -12), new Vector2(130, 126), Image.Type.Sliced, 1.4f);
                var icon = AddImg(slotRoot.transform, "Icon", "lab_prod_h2so4",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(72, 72));
                icon.preserveAspect = true;
                var lbl = AddTmp(slotRoot.transform, "Label", "S", 20, TextPrimary, TextAlignmentOptions.Center,
                    new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 18), new Vector2(-10, 28), true);

                GameObject arrowObj = null;
                if (i < 3)
                {
                    var arrowImg = AddImg(go.transform, $"Arrow_{i}", "ui_arrow_right",
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x + 95, -12), new Vector2(36, 36));
                    arrowImg.preserveAspect = true;
                    arrowObj = arrowImg.gameObject;
                }

                var elem = slotsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("root").objectReferenceValue = slotRoot.gameObject;
                elem.FindPropertyRelative("slotBackground").objectReferenceValue = slotRoot;
                elem.FindPropertyRelative("iconImage").objectReferenceValue = icon;
                elem.FindPropertyRelative("labelText").objectReferenceValue = lbl;
                elem.FindPropertyRelative("arrowAfter").objectReferenceValue = arrowObj;
            }

            // Ô Xúc tác V2O5 (bấm bật/tắt qua LabStation.SetCatalystEnabled)
            var catGroup = new GameObject("CatalystGroup", typeof(RectTransform));
            catGroup.transform.SetParent(go.transform, false);
            var catRt = (RectTransform)catGroup.transform;
            catRt.anchorMin = catRt.anchorMax = new Vector2(0.5f, 0.5f);
            catRt.anchoredPosition = new Vector2(174, -8);
            catRt.sizeDelta = new Vector2(154, 162);

            AddTmp(catGroup.transform, "CatTitle", "XÚC TÁC", 15, new Color(0.85f, 0.72f, 1f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(140, 20));
            var catSlot = AddImg(catGroup.transform, "CatSlotBtn", "lab_catalyst_slot",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 12), new Vector2(88, 88));
            catSlot.preserveAspect = true;
            catSlot.raycastTarget = true;
            var catBtn = catSlot.gameObject.AddComponent<Button>();
            var catGlow = AddImg(catSlot.transform, "GlowAnim", null, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(22, 22));
            var catGlowAnim = catGlow.gameObject.AddComponent<LabSpriteAnimator>();
            var catIcon = AddImg(catSlot.transform, "Icon", "lab_catalyst_crystal",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54, 54));
            catIcon.preserveAspect = true;
            var catLbl = AddTmp(catGroup.transform, "Label", "V<sub>2</sub>O<sub>5</sub>", 16, TextPrimary, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(120, 22));
            var catState = AddTmp(catGroup.transform, "StateText", "BẤM GẮN", 13, AmberLight, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(140, 18));

            // Thanh nhiệt phản ứng (phía phải của bảng Quy trình)
            var tempInst = (GameObject)PrefabUtility.InstantiatePrefab(tempBarPrefab, go.transform);
            var tempRt = (RectTransform)tempInst.transform;
            tempRt.anchorMin = tempRt.anchorMax = new Vector2(1, 0.5f);
            tempRt.anchoredPosition = new Vector2(-260, -8);

            so.FindProperty("catalystGroup").objectReferenceValue = catGroup;
            so.FindProperty("catalystButton").objectReferenceValue = catBtn;
            so.FindProperty("catalystSlotBackground").objectReferenceValue = catSlot;
            so.FindProperty("catalystIcon").objectReferenceValue = catIcon;
            so.FindProperty("catalystLabel").objectReferenceValue = catLbl;
            so.FindProperty("catalystStateText").objectReferenceValue = catState;
            so.FindProperty("catalystGlowAnimator").objectReferenceValue = catGlowAnim;
            so.FindProperty("temperatureBar").objectReferenceValue = tempInst.GetComponent<LabTemperatureBar>();
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(go, $"{PrefabDir}/LabReactionProcess.prefab");
        }

        private static GameObject BuildResultPanelPrefab()
        {
            var go = new GameObject("LabResultPanel", typeof(RectTransform), typeof(Image), typeof(LabResultPanel));
            ((RectTransform)go.transform).sizeDelta = new Vector2(1548, 148);
            var bg = go.GetComponent<Image>();
            bg.sprite = Spr("ui_panel_metal");
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 1.2f;

            // Trái: Trạng thái & Thanh tiến độ (ui_bar_fill_acid, giữ màu trắng!)
            var statusTxt = AddTmp(go.transform, "StatusText", "Sẵn sàng phản ứng!", 21, TextPrimary, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(288, 28), new Vector2(520, 36), true);

            var pBg = AddImg(go.transform, "ProgressFrame", "ui_bar_frame",
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(288, -24), new Vector2(520, 34), Image.Type.Sliced, 1.0f);
            var pFill = AddImg(pBg.transform, "ProgressFill", "ui_bar_fill_acid",
                Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-10, -10), Image.Type.Filled, 1f, Color.white);
            pFill.fillMethod = Image.FillMethod.Horizontal;
            pFill.fillOrigin = 0;
            var timerTxt = AddTmp(pBg.transform, "TimerText", "0.0s / 5.0s", 18, TextPrimary, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Giữa: Ô kết quả ui_mix_output_panel
            var resBox = AddImg(go.transform, "ResultBox", "ui_mix_output_panel",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40, 0), new Vector2(368, 108), Image.Type.Sliced, 1.0f);
            AddTmp(resBox.transform, "ResTitle", "KẾT QUẢ", 14, AmberLight, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(52, -22), new Vector2(-116, 22));
            var outIcon = AddImg(resBox.transform, "OutputIcon", "icon_ammo_acid",
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(56, 0), new Vector2(68, 72));
            outIcon.preserveAspect = true;
            var outName = AddTmp(resBox.transform, "OutputName", "Đạn Axit ×0", 24, TextPrimary, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(52, -10), new Vector2(-116, 40), true);

            // Phải: Nút XÓA Ô + Nút PHẢN ỨNG / DỪNG
            var clrImg = AddImg(go.transform, "ClearBtn", "ui_button",
                new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-396, 0), new Vector2(168, 76), Image.Type.Sliced, 1.8f);
            var clrBtn = MakeSwapButton(clrImg);
            AddTmp(clrImg.transform, "Label", "XÓA Ô", 21, TextMuted, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);

            var actImg = AddImg(go.transform, "ActionBtn", "ui_button_hover",
                new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-162, 0), new Vector2(272, 82), Image.Type.Sliced, 1.5f);
            actImg.raycastTarget = true;
            var actBtn = actImg.gameObject.AddComponent<Button>();
            actBtn.targetGraphic = actImg;
            var actTxt = AddTmp(actImg.transform, "Label", "PHẢN ỨNG", 26, TextPrimary, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);

            var rp = go.GetComponent<LabResultPanel>();
            var so = new SerializedObject(rp);
            so.FindProperty("progressFill").objectReferenceValue = pFill;
            so.FindProperty("statusText").objectReferenceValue = statusTxt;
            so.FindProperty("timerText").objectReferenceValue = timerTxt;
            so.FindProperty("outputAmmoIcon").objectReferenceValue = outIcon;
            so.FindProperty("outputNameText").objectReferenceValue = outName;
            so.FindProperty("actionButton").objectReferenceValue = actBtn;
            so.FindProperty("actionButtonImage").objectReferenceValue = actImg;
            so.FindProperty("actionButtonText").objectReferenceValue = actTxt;
            so.FindProperty("greenButtonSprite").objectReferenceValue = Spr("ui_button_hover");
            so.FindProperty("redButtonSprite").objectReferenceValue = Spr("ui_panel_alert_metal");
            so.FindProperty("disabledButtonSprite").objectReferenceValue = Spr("ui_button");
            so.FindProperty("clearButton").objectReferenceValue = clrBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(go, $"{PrefabDir}/LabResultPanel.prefab");
        }

        private static void BuildMainChemistryLabUIPrefab(
            GameObject tabPrefab,
            GameObject ingPrefab,
            GameObject reactorPrefab,
            GameObject processPrefab,
            GameObject resultPrefab)
        {
            var root = new GameObject("ChemistryLabUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(ChemistryLabUI), typeof(ChemistryLabVisualController));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            // 1. Nền phòng thí nghiệm kim loại bên trong vòm kính (vẽ tay Bilinear)
            var bg = AddImg(root.transform, "Lab_Background", "lab_bg_room",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bg.raycastTarget = true;

            // Vật trang trí chiều sâu trên tường (bản vẽ hologram, đèn trần, kệ tinh thể — KHÔNG cây/gỗ)
            var bp = AddImg(root.transform, "Lab_Blueprint", "lab_blueprint",
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-216, -214), new Vector2(280, 206));
            bp.preserveAspect = true;
            var lamp = AddImg(root.transform, "Lab_Lamp", "lab_lamp",
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-10, -124), new Vector2(260, 126));
            lamp.preserveAspect = true;
            var shelf = AddImg(root.transform, "Lab_Shelf", "lab_shelf",
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(218, -220), new Vector2(256, 186));
            shelf.preserveAspect = true;

            // 2. Bàn thí nghiệm kim loại/đồng + các lọ nguyên liệu + Bình phản ứng lớn
            var bench = AddImg(root.transform, "Lab_Workbench", "lab_workbench",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-28, -32), new Vector2(1060, 276));
            bench.preserveAspect = true;

            // Hàng lọ nguyên liệu động
            var ingRowGo = new GameObject("IngredientRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            ingRowGo.transform.SetParent(root.transform, false);
            var ingRowRt = (RectTransform)ingRowGo.transform;
            ingRowRt.anchorMin = ingRowRt.anchorMax = new Vector2(0.5f, 0.5f);
            ingRowRt.anchoredPosition = new Vector2(-240, 114);
            ingRowRt.sizeDelta = new Vector2(588, 294);
            var hlg = ingRowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.LowerCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var ingSlots = new LabIngredientSlot[3];
            for (int i = 0; i < 3; i++)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(ingPrefab, ingRowGo.transform);
                inst.name = $"IngredientSlot_{i}";
                ingSlots[i] = inst.GetComponent<LabIngredientSlot>();
            }

            // Thông báo gọn khi đang chọn tab Đạn thường (không cần nguyên liệu)
            var normalNotice = AddImg(root.transform, "NormalAmmoNotice", "ui_panel_metal",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-240, 108), new Vector2(500, 128), Image.Type.Sliced, 1.3f);
            AddTmp(normalNotice.transform, "Text",
                "<color=#46D8E6>ĐẠN TIÊU CHUẨN (VÔ HẠN)</color>\nPháo chính luôn có sẵn loại đạn này.\nChọn Axit, Lửa hoặc Băng bên trái để pha chế đạn đặc biệt.",
                19, TextPrimary, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-28, -20), true);
            normalNotice.gameObject.SetActive(false);

            // Bình phản ứng lớn tách lớp bên phải bàn
            var reactorInst = (GameObject)PrefabUtility.InstantiatePrefab(reactorPrefab, root.transform);
            reactorInst.name = "LabReactorVisual";
            var rRt = (RectTransform)reactorInst.transform;
            rRt.anchorMin = rRt.anchorMax = new Vector2(0.5f, 0.5f);
            rRt.anchoredPosition = new Vector2(226, 122);

            // 3. Thanh trên cùng: Kho S, Mg, KCl, H2O, O2, V2O5 + Đồng hồ wave + Nút đóng
            var topBar = AddImg(root.transform, "TopResourceBar", "ui_panel_metal",
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-590, -44), new Vector2(1010, 66), Image.Type.Sliced, 1.5f);

            TextMeshProUGUI MakeTopRes(string name, string iconId, string labelPrefix, float x)
            {
                var ic = AddImg(topBar.transform, name + "_Icon", iconId,
                    new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(34, 34));
                ic.preserveAspect = true;
                AddTmp(topBar.transform, name + "_Tag", labelPrefix, 15, TextMuted, TextAlignmentOptions.MidlineLeft,
                    new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x + 42, 11), new Vector2(54, 18));
                return AddTmp(topBar.transform, name + "_Count", "0", 21, TextPrimary, TextAlignmentOptions.MidlineLeft,
                    new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x + 48, -9), new Vector2(68, 26), true);
            }

            var sulfurTxt = MakeTopRes("Sulfur", "icon_ore_sulfur", "S", 36);
            var mgTxt = MakeTopRes("Mg", "icon_ore_mg", "Mg", 168);
            var kclTxt = MakeTopRes("KCl", "icon_ore_kcl", "KCl", 300);
            var waterTxt = MakeTopRes("H2O", "Icon_Water", "H<sub>2</sub>O", 432);
            var o2Txt = MakeTopRes("O2", "icon_oxygen", "O<sub>2</sub>", 564);
            var catTxt = MakeTopRes("Catalyst", "lab_catalyst_crystal", "Xúc tác", 696);

            // Đồng hồ wave bên phải thanh trên
            var timerIcon = AddImg(topBar.transform, "MiningTimer_Icon", "ui_wave_timer",
                new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-132, 0), new Vector2(42, 42));
            timerIcon.preserveAspect = true;
            var timerTxt = AddTmp(topBar.transform, "MiningTimer_Text", "--:--", 24, Cyan, TextAlignmentOptions.MidlineLeft,
                new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-60, 0), new Vector2(96, 36), true);

            // Nút đóng (CloseTarget cho hướng dẫn!)
            var closeImg = AddImg(root.transform, "CloseBtn", "ui_button",
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-46, -44), new Vector2(64, 58), Image.Type.Sliced, 2.2f);
            var closeBtn = MakeSwapButton(closeImg);
            AddTmp(closeImg.transform, "Label", "X", 26, TextPrimary, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // 4. Thanh bên trái: Danh sách đủ 4 loại đạn (Đạn thường, Axit, Lửa, Băng)
            var sidebar = AddImg(root.transform, "LeftSidebar", "ui_panel_metal",
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(174, 0), new Vector2(320, 1036), Image.Type.Sliced, 1.2f);
            var sideHdr = AddImg(sidebar.transform, "Header", "ui_panel_inset_metal",
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -52), new Vector2(284, 64), Image.Type.Sliced, 1.6f);
            AddTmp(sideHdr.transform, "Title", "TRẠM TRỘN", 26, CyanHi, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);

            var tabs = new LabAmmoTab[4];
            for (int i = 0; i < 4; i++)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(tabPrefab, sidebar.transform);
                inst.name = $"AmmoTab_{i}";
                var rt = (RectTransform)inst.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1);
                rt.anchoredPosition = new Vector2(0, -152 - i * 104);
                tabs[i] = inst.GetComponent<LabAmmoTab>();
            }

            // Chú thích phím gọn ở cuối sidebar
            AddTmp(sidebar.transform, "KeyHint", "Bấm [T] để đóng/mở\nThời gian pha đào vẫn trôi", 16, TextMuted,
                TextAlignmentOptions.Center, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 48), new Vector2(280, 56));

            // 5. Sổ công thức nền giấy bên phải (ui_dossier_panel + ui_dossier_card)
            var dossier = AddImg(root.transform, "RightDossierPanel", "ui_dossier_panel",
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-232, -372), new Vector2(424, 566), Image.Type.Sliced, 1.1f);
            AddTmp(dossier.transform, "DossierHeader", "SỔ CÔNG THỨC", 16, ParchmentSub, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -24), new Vector2(-48, 22));

            var infoIcon = AddImg(dossier.transform, "AmmoIcon", "icon_ammo_acid",
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(54, -72), new Vector2(58, 62));
            infoIcon.preserveAspect = true;
            var infoName = AddTmp(dossier.transform, "AmmoName", "Đạn Axit", 31, ParchmentInk, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(46, -72), new Vector2(-112, 46), true);

            // Thẻ 1: Công thức & Tỉ lệ (giữ FormulaTarget & RatioTarget cho Tutorial)
            var card1 = AddImg(dossier.transform, "CardFormula", "ui_dossier_card",
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -182), new Vector2(376, 134), Image.Type.Sliced, 1.2f);
            AddTmp(card1.transform, "Header", "CÔNG THỨC & TỈ LỆ", 14, ParchmentSub, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -18), new Vector2(-28, 20));
            var infoFormula = AddTmp(card1.transform, "Formula", "S + O<sub>2</sub> + H<sub>2</sub>O → H<sub>2</sub>SO<sub>4</sub>", 21, ParchmentInk,
                TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -56), new Vector2(-28, 44), true);
            var infoRatio = AddTmp(card1.transform, "Ratio", "1 S : 1 O<sub>2</sub> : 1 H<sub>2</sub>O", 17, new Color32(126, 68, 12, 255),
                TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -104), new Vector2(-28, 42), true);

            // Thẻ 2: Hiệu ứng
            var card2 = AddImg(dossier.transform, "CardEffect", "ui_dossier_card",
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -322), new Vector2(376, 126), Image.Type.Sliced, 1.2f);
            AddTmp(card2.transform, "Header", "HIỆU ỨNG CHIẾN ĐẤU", 14, ParchmentSub, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -18), new Vector2(-28, 20));
            var infoEffect = AddTmp(card2.transform, "Effect", "Ăn mòn giáp dần theo thời gian", 19, ParchmentInk,
                TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -72), new Vector2(-28, 84), true);

            // Thẻ 3: Tác động lên lò
            var card3 = AddImg(dossier.transform, "CardReactor", "ui_dossier_card",
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -448), new Vector2(376, 102), Image.Type.Sliced, 1.2f);
            var heatIc = AddImg(card3.transform, "IconReactor", "icon_reactor_heat",
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(34, 42));
            heatIc.preserveAspect = true;
            AddTmp(card3.transform, "Header", "TÁC ĐỘNG LÊN LÒ", 14, ParchmentSub, TextAlignmentOptions.MidlineLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -18), new Vector2(-76, 20));
            var infoReactor = AddTmp(card3.transform, "ReactorImpact", "Không", 18, ParchmentInk,
                TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -60), new Vector2(-76, 56), true);

            // Số đạn đang có trong pháo ở chân sổ
            var infoStock = AddTmp(dossier.transform, "CurrentAmmo", "Đang có trong pháo: 0 viên", 20, ParchmentInk,
                TextAlignmentOptions.Center, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 32), new Vector2(-40, 34), true);

            // 6. Bảng Quy trình phản ứng + Thanh kết quả dưới cùng (căn thẳng bên phải LeftSidebar)
            var procInst = (GameObject)PrefabUtility.InstantiatePrefab(processPrefab, root.transform);
            var pRt = (RectTransform)procInst.transform;
            pRt.anchorMin = pRt.anchorMax = new Vector2(0.5f, 0);
            pRt.anchoredPosition = new Vector2(166, 294);

            var resInst = (GameObject)PrefabUtility.InstantiatePrefab(resultPrefab, root.transform);
            var resRt = (RectTransform)resInst.transform;
            resRt.anchorMin = resRt.anchorMax = new Vector2(0.5f, 0);
            resRt.anchoredPosition = new Vector2(166, 114);

            AddTmp(root.transform, "Disclaimer", "Lưu ý: Đây là mô phỏng chế tạo trong game theo cân bằng chiến đấu, không phải quy trình thí nghiệm hóa học thực tế.",
                16, new Color32(174, 184, 207, 210), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(166, 22), new Vector2(1480, 28), true);

            // Flash overlay khi hoàn thành / thất bại
            var flash = AddImg(root.transform, "FlashOverlay", null, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Image.Type.Simple, 1f, new Color(0, 0, 0, 0));
            flash.enabled = false;

            // Gắn ChemistryLabVisualController (toàn bộ sprite & anim tải động từ ArtDatabase)
            var visCtrl = root.GetComponent<ChemistryLabVisualController>();
            visCtrl.SetLibrary(Array.Empty<ChemistryLabVisualController.NamedSprite>(),
                               Array.Empty<ChemistryLabVisualController.NamedAnim>(),
                               reactorInst.GetComponent<LabReactorVisual>());

            // Gắn toàn bộ tham chiếu SerializedObject cho ChemistryLabUI
            var ui = root.GetComponent<ChemistryLabUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("visualController").objectReferenceValue = visCtrl;
            so.FindProperty("sulfurCountText").objectReferenceValue = sulfurTxt;
            so.FindProperty("oxygenCountText").objectReferenceValue = o2Txt;
            so.FindProperty("waterCountText").objectReferenceValue = waterTxt;
            so.FindProperty("magnesiumCountText").objectReferenceValue = mgTxt;
            so.FindProperty("kclCountText").objectReferenceValue = kclTxt;
            so.FindProperty("catalystCountText").objectReferenceValue = catTxt;
            so.FindProperty("miningTimerText").objectReferenceValue = timerTxt;
            so.FindProperty("closeButton").objectReferenceValue = closeBtn;

            var tabsProp = so.FindProperty("ammoTabs");
            tabsProp.arraySize = tabs.Length;
            for (int i = 0; i < tabs.Length; i++) tabsProp.GetArrayElementAtIndex(i).objectReferenceValue = tabs[i];

            var slotsProp = so.FindProperty("ingredientSlots");
            slotsProp.arraySize = ingSlots.Length;
            for (int i = 0; i < ingSlots.Length; i++) slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = ingSlots[i];

            so.FindProperty("normalAmmoNotice").objectReferenceValue = normalNotice.gameObject;
            so.FindProperty("infoAmmoIcon").objectReferenceValue = infoIcon;
            so.FindProperty("infoAmmoName").objectReferenceValue = infoName;
            so.FindProperty("infoFormulaText").objectReferenceValue = infoFormula;
            so.FindProperty("infoRatioText").objectReferenceValue = infoRatio;
            so.FindProperty("infoEffectText").objectReferenceValue = infoEffect;
            so.FindProperty("infoReactorImpactText").objectReferenceValue = infoReactor;
            so.FindProperty("infoCurrentAmmoText").objectReferenceValue = infoStock;
            so.FindProperty("reactionProcess").objectReferenceValue = procInst.GetComponent<LabReactionProcess>();
            so.FindProperty("resultPanel").objectReferenceValue = resInst.GetComponent<LabResultPanel>();
            so.FindProperty("flashOverlay").objectReferenceValue = flash;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Lưu ĐỒNG BỘ cả 2 bản prefab (Resources/ là bản game đang load!)
            PrefabUtility.SaveAsPrefabAsset(root, $"{ResourcesDir}/ChemistryLabUI.prefab");
            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/ChemistryLabUI.prefab");
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
