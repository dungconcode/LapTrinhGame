using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.UI;
using Underlab.Lab;
using Underlab.UI;

namespace Underlab.EditorTools.Lab
{
    /// <summary>
    /// Tự động cấu hình Texture Importer cho toàn bộ pixel art trong Assets/Art/ChemistryLab/:
    /// Point filter, Compression = None, MipMaps = false, Clamp, AlphaIsTransparency,
    /// PPU = 128 (khớp chuẩn Underlab), 9-slice cho UI và cắt lưới tự động cho spritesheet.
    /// Không đụng vào bất kỳ asset nào ngoài thư mục ChemistryLab.
    /// </summary>
    public class ChemistryLabTexturePostprocessor : AssetPostprocessor
    {
        public const string Root = "Assets/Art/ChemistryLab/";

        private static readonly Dictionary<string, int> StripFrameCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            // Reaction Animations (12)
            { "Anim_Acid_Bubbling", 8 },
            { "Anim_Acid_Vapor", 8 },
            { "Anim_Fire_Reaction", 12 },
            { "Anim_Fire_Sparks", 8 },
            { "Anim_Ice_Reaction", 8 },
            { "Anim_Ice_Frost", 8 },
            { "Anim_Heater_Glow", 6 },
            { "Anim_Cooler_Fan", 6 },
            { "Anim_Reaction_Success", 8 },
            { "Anim_Reaction_Failed", 8 },
            { "Anim_Overheat_Smoke", 8 },
            { "Anim_Catalyst_Glow", 6 },
            // Combat VFX (11)
            { "VFX_Acid_Trail", 6 },
            { "VFX_Acid_Impact", 6 },
            { "VFX_Acid_Corrosion", 6 },
            { "VFX_Fire_Trail", 6 },
            { "VFX_Fire_Impact", 6 },
            { "VFX_Fire_Burning", 6 },
            { "VFX_Fire_Spread", 6 },
            { "VFX_Ice_Trail", 6 },
            { "VFX_Ice_Impact", 6 },
            { "VFX_Ice_Slow", 6 },
            { "VFX_Normal_Impact", 6 },
        };

        private static readonly Dictionary<string, Vector4> NineSliceBorders = new Dictionary<string, Vector4>(StringComparer.OrdinalIgnoreCase)
        {
            { "Panel_Main", new Vector4(16, 16, 16, 16) },
            { "Panel_Sidebar", new Vector4(12, 12, 12, 12) },
            { "Panel_Info", new Vector4(16, 16, 16, 16) },
            { "Panel_Result", new Vector4(14, 14, 14, 14) },
            { "Panel_Process", new Vector4(14, 14, 14, 14) },
            { "Panel_Header", new Vector4(10, 10, 10, 10) },
            { "Tab_Normal", new Vector4(12, 12, 12, 12) },
            { "Tab_Selected", new Vector4(14, 12, 12, 12) },
            { "Tab_Hover", new Vector4(12, 12, 12, 12) },
            { "Tab_Disabled", new Vector4(12, 12, 12, 12) },
            { "Button_Green", new Vector4(14, 12, 14, 12) },
            { "Button_Red", new Vector4(14, 12, 14, 12) },
            { "Button_Gold", new Vector4(14, 12, 14, 12) },
            { "Button_Disabled", new Vector4(14, 12, 14, 12) },
            { "Button_Pressed", new Vector4(14, 12, 14, 12) },
            { "Slot_Resource", new Vector4(10, 10, 10, 10) },
            { "Slot_Product", new Vector4(10, 10, 10, 10) },
            { "Slot_Catalyst", new Vector4(10, 10, 10, 10) },
            { "Slot_Empty", new Vector4(10, 10, 10, 10) },
            { "Quantity_Background", new Vector4(6, 6, 6, 6) },
            { "Progress_Frame", new Vector4(8, 6, 8, 6) },
            { "Progress_Fill", new Vector4(4, 4, 4, 4) },
            { "Progress_Background", new Vector4(4, 4, 4, 4) },
            { "HeatBar_Frame", new Vector4(12, 8, 12, 8) },
            { "HeatBar_TargetZone", new Vector4(6, 4, 6, 4) },
        };

        private void OnPreprocessTexture()
        {
            var normPath = assetPath.Replace('\\', '/');
            if (!normPath.StartsWith(Root, StringComparison.OrdinalIgnoreCase) ||
                !normPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                return;

            var ti = (TextureImporter)assetImporter;
            var fileName = Path.GetFileNameWithoutExtension(normPath);
            bool isBackground = fileName.Equals("Lab_Background", StringComparison.OrdinalIgnoreCase);
            bool isStrip = StripFrameCounts.TryGetValue(fileName, out int frames) && frames > 1;

            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = isStrip ? SpriteImportMode.Multiple : SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 128f;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.alphaIsTransparency = !isBackground;
            ti.maxTextureSize = 2048;

            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            if (!isStrip && NineSliceBorders.TryGetValue(fileName, out var border))
                settings.spriteBorder = border;
            ti.SetTextureSettings(settings);

            if (isStrip && TryReadPngSize(normPath, out int w, out int h) && w >= frames)
            {
                int frameW = w / frames;
                var factory = new SpriteDataProviderFactories();
                factory.Init();
                var dp = factory.GetSpriteEditorDataProviderFromObject(ti);
                dp.InitSpriteEditorDataProvider();

                var oldIds = new Dictionary<string, GUID>();
                foreach (var r in dp.GetSpriteRects()) oldIds[r.name] = r.spriteID;

                var rects = new SpriteRect[frames];
                var pairs = new List<SpriteNameFileIdPair>(frames);
                for (int i = 0; i < frames; i++)
                {
                    string sName = $"{fileName}_{i}";
                    rects[i] = new SpriteRect
                    {
                        name = sName,
                        rect = new Rect(i * frameW, 0, frameW, h),
                        alignment = SpriteAlignment.Center,
                        pivot = new Vector2(0.5f, 0.5f),
                        spriteID = oldIds.TryGetValue(sName, out var id) ? id : GUID.Generate()
                    };
                    pairs.Add(new SpriteNameFileIdPair(sName, rects[i].spriteID));
                }
                dp.SetSpriteRects(rects);
                dp.GetDataProvider<ISpriteNameFileIdDataProvider>()?.SetNameFileIdPairs(pairs);
                dp.Apply();
            }
        }

        private static bool TryReadPngSize(string assetPath, out int width, out int height)
        {
            width = height = 0;
            try
            {
                using (var fs = File.OpenRead(assetPath))
                using (var br = new BinaryReader(fs))
                {
                    if (fs.Length < 24) return false;
                    fs.Seek(16, SeekOrigin.Begin);
                    byte[] wb = br.ReadBytes(4);
                    byte[] hb = br.ReadBytes(4);
                    Array.Reverse(wb);
                    Array.Reverse(hb);
                    width = BitConverter.ToInt32(wb, 0);
                    height = BitConverter.ToInt32(hb, 0);
                    return width > 0 && height > 0;
                }
            }
            catch { return false; }
        }
    }

    /// <summary>
    /// Prefab & Animation Builder cho ChemistryLab (Reference Resolution 1920x1080).
    /// An toàn khi chạy nhiều lần: không tạo prefab trùng, không ghi đè config gameplay do Codex quản lý.
    /// Chạy menu: Underlab/Lab/Setup ChemistryLab Assets & Prefabs
    /// </summary>
    [InitializeOnLoad]
    public static class ChemistryLabSetupTool
    {
        private const string ArtRoot = "Assets/Art/ChemistryLab";
        private const string AnimClipDir = "Assets/Art/ChemistryLab/AnimationClips";
        private const string PrefabDir = "Assets/_Game/Prefabs/Lab";
        private const string ResourcesDir = "Assets/_Game/Resources";

        static ChemistryLabSetupTool()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode) return;
                if (!File.Exists($"{ResourcesDir}/ChemistryLabUI.prefab"))
                    SetupAll();
            };
        }

        [MenuItem("Underlab/Lab/Setup ChemistryLab Assets & Prefabs")]
        public static void SetupAll()
        {
            EnsureDir(AnimClipDir);
            EnsureDir(PrefabDir);
            EnsureDir(ResourcesDir);

            ReimportAllLabArt();
            GenerateAnimationClipsAndController();
            BuildAllPrefabs();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ChemistryLab] Hoàn tất import pixel art, tạo AnimationClips và cập nhật 7 Prefabs (1920x1080)!");
        }

        private static void EnsureDir(string path)
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        }

        private static void ReimportAllLabArt()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot });
            foreach (var g in guids)
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            }
        }

        private static void GenerateAnimationClipsAndController()
        {
            var controllerPath = $"{AnimClipDir}/LabReactorAnimator.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (!controller)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                var smInit = controller.layers[0].stateMachine;
                var idleState = smInit.AddState("Idle");
                smInit.defaultState = idleState;
            }
            var sm = controller.layers[0].stateMachine;

            string[] folders = { $"{ArtRoot}/Animations", $"{ArtRoot}/VFX" };
            foreach (var folder in folders)
            {
                if (!Directory.Exists(folder)) continue;
                var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
                foreach (var g in guids)
                {
                    var path = AssetDatabase.GUIDToAssetPath(g);
                    var name = Path.GetFileNameWithoutExtension(path);
                    var sprites = LoadStripSprites(path);
                    if (sprites.Length <= 1) continue;

                    bool oneShot = name.Contains("Success") || name.Contains("Failed") || name.Contains("Impact");
                    var clipPath = $"{AnimClipDir}/{name}.anim";
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                    bool isNew = !clip;
                    if (isNew) clip = new AnimationClip();

                    clip.frameRate = 10f;
                    var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
                    clipSettings.loopTime = !oneShot;
                    AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

                    var binding = new EditorCurveBinding
                    {
                        type = typeof(Image),
                        path = "",
                        propertyName = "m_Sprite"
                    };
                    var keyframes = new ObjectReferenceKeyframe[sprites.Length];
                    for (int i = 0; i < sprites.Length; i++)
                    {
                        keyframes[i] = new ObjectReferenceKeyframe
                        {
                            time = i / clip.frameRate,
                            value = sprites[i]
                        };
                    }
                    AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);

                    if (isNew) AssetDatabase.CreateAsset(clip, clipPath);
                    else EditorUtility.SetDirty(clip);

                    if (folder.EndsWith("Animations"))
                    {
                        var existing = sm.states.FirstOrDefault(s => s.state.name == name).state;
                        if (existing == null) existing = sm.AddState(name);
                        existing.motion = clip;
                    }
                }
            }
            EditorUtility.SetDirty(controller);
        }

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

        private static Sprite LoadSingle(string subPath)
            => AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}/{subPath}.png");

        private static Sprite[] LoadStripSprites(string assetPath)
        {
            return AssetDatabase.LoadAllAssetsAtPath(assetPath)
                .OfType<Sprite>()
                .OrderBy(s =>
                {
                    int us = s.name.LastIndexOf('_');
                    return us >= 0 && int.TryParse(s.name.Substring(us + 1), out int n) ? n : 0;
                })
                .ToArray();
        }

        private static GameObject SavePrefab(GameObject root, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static Image AddImg(Transform parent, string name, Sprite spr, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 anchoredPos, Vector2 sizeDelta, Image.Type type = Image.Type.Simple, Color? color = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            var img = go.GetComponent<Image>();
            img.sprite = spr;
            img.type = type;
            if (color.HasValue) img.color = color.Value;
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
                t.fontSizeMin = Mathf.Max(12f, size * 0.72f);
                t.fontSizeMax = size;
            }
            return t;
        }

        private static GameObject BuildAmmoTabPrefab()
        {
            var go = new GameObject("LabAmmoTab", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LabAmmoTab));
            ((RectTransform)go.transform).sizeDelta = new Vector2(316, 92);
            var bg = go.GetComponent<Image>();
            bg.sprite = LoadSingle("UI/Tab_Normal");
            bg.type = Image.Type.Sliced;

            var icon = AddImg(go.transform, "Icon", LoadSingle("Ammunition/Ammo_Acid"),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(58, 58));
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            var label = AddTmp(go.transform, "Label", "Đạn Axit", 25, Color.white, TextAlignmentOptions.Left,
                new Vector2(0, 0), new Vector2(1, 1), new Vector2(42, 0), new Vector2(-100, 0), true);

            var tab = go.GetComponent<LabAmmoTab>();
            var so = new SerializedObject(tab);
            so.FindProperty("button").objectReferenceValue = go.GetComponent<Button>();
            so.FindProperty("background").objectReferenceValue = bg;
            so.FindProperty("iconImage").objectReferenceValue = icon;
            so.FindProperty("labelText").objectReferenceValue = label;
            so.FindProperty("normalSprite").objectReferenceValue = LoadSingle("UI/Tab_Normal");
            so.FindProperty("selectedSprite").objectReferenceValue = LoadSingle("UI/Tab_Selected");
            so.FindProperty("hoverSprite").objectReferenceValue = LoadSingle("UI/Tab_Hover");
            so.FindProperty("disabledSprite").objectReferenceValue = LoadSingle("UI/Tab_Disabled");
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(go, $"{PrefabDir}/LabAmmoTab.prefab");
        }

        private static GameObject BuildIngredientSlotPrefab()
        {
            var go = new GameObject("LabIngredientSlot", typeof(RectTransform), typeof(LabIngredientSlot));
            ((RectTransform)go.transform).sizeDelta = new Vector2(176, 274);

            // Available count badge above jar
            var availBg = AddImg(go.transform, "AvailableBg", LoadSingle("UI/Quantity_Background"),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(118, 30), Image.Type.Sliced);
            availBg.raycastTarget = false;
            var availTxt = AddTmp(availBg.transform, "AvailableText", "Có: 0", 17, Color.white, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);

            // Large pixel-art jar sprite
            var jar = AddImg(go.transform, "Container", LoadSingle("Resources/Container_Sulfur"),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -118), new Vector2(112, 168));
            jar.preserveAspect = true;
            jar.raycastTarget = false;

            // Chemical symbol badge (TMP, never baked)
            var symBg = AddImg(go.transform, "SymbolBg", LoadSingle("UI/Quantity_Background"),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -168), new Vector2(74, 34), Image.Type.Sliced);
            symBg.raycastTarget = false;
            var sym = AddTmp(symBg.transform, "Symbol", "S", 21, Color.white, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);

            // Bottom counter row: [-] [ 0 ] [+]
            var minusImg = AddImg(go.transform, "MinusBtn", LoadSingle("UI/Button_Minus"),
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-56, 26), new Vector2(44, 44));
            var minusBtn = minusImg.gameObject.AddComponent<Button>();

            var qtyBg = AddImg(go.transform, "QtyBg", LoadSingle("UI/Quantity_Background"),
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(60, 40), Image.Type.Sliced);
            qtyBg.raycastTarget = false;
            var qtyTxt = AddTmp(qtyBg.transform, "Qty", "0", 23, Color.white, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);

            var plusImg = AddImg(go.transform, "PlusBtn", LoadSingle("UI/Button_Plus"),
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(56, 26), new Vector2(44, 44));
            var plusBtn = plusImg.gameObject.AddComponent<Button>();

            var slot = go.GetComponent<LabIngredientSlot>();
            var so = new SerializedObject(slot);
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
            ((RectTransform)go.transform).sizeDelta = new Vector2(430, 146);

            // Header row: Title + Temperature numeric value + Warning/Status icon
            var title = AddTmp(go.transform, "Title", "Nhiệt phản ứng", 20, Color.white, TextAlignmentOptions.Left,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(118, -22), new Vector2(210, 30));
            var valTxt = AddTmp(go.transform, "TempValue", "50°", 22, new Color(0.55f, 1f, 0.52f), TextAlignmentOptions.Right,
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-102, -22), new Vector2(96, 30));
            var statusIcon = AddImg(go.transform, "WarningIcon", LoadSingle("Temperature/Icon_TemperatureValid"),
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -22), new Vector2(34, 34));

            // Middle row: CoolDown button (left), HeatBar track (center), HeatUp button (right)
            var coolImg = AddImg(go.transform, "CoolDownBtn", LoadSingle("Temperature/Icon_CoolDown"),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(46, 46));
            var coolBtn = coolImg.gameObject.AddComponent<Button>();

            var heatImg = AddImg(go.transform, "HeatUpBtn", LoadSingle("Temperature/Icon_HeatUp"),
                new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-28, 0), new Vector2(46, 46));
            var heatBtn = heatImg.gameObject.AddComponent<Button>();

            var trackGo = new GameObject("BarTrack", typeof(RectTransform));
            trackGo.transform.SetParent(go.transform, false);
            var track = (RectTransform)trackGo.transform;
            track.anchorMin = track.anchorMax = new Vector2(0.5f, 0.5f);
            track.anchoredPosition = Vector2.zero;
            track.sizeDelta = new Vector2(304, 42);

            AddImg(track, "Gradient", LoadSingle("Temperature/HeatBar_Gradient"),
                Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12, -12));
            var targetZone = AddImg(track, "TargetZone", LoadSingle("Temperature/HeatBar_TargetZone"),
                new Vector2(0.35f, 0), new Vector2(0.65f, 1), Vector2.zero, Vector2.zero, Image.Type.Sliced);
            AddImg(track, "Frame", LoadSingle("Temperature/HeatBar_Frame"),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Image.Type.Sliced);
            var indicator = AddImg(track, "Indicator", LoadSingle("Temperature/HeatBar_Indicator"),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24, 48));

            // Bottom zone labels
            var lowTxt = AddTmp(go.transform, "LowLabel", "Quá thấp", 16, new Color(0.55f, 0.85f, 1f), TextAlignmentOptions.Left,
                new Vector2(0, 0), new Vector2(0, 0), new Vector2(106, 22), new Vector2(96, 26));
            var optTxt = AddTmp(go.transform, "OptLabel", "Tối ưu", 16, new Color(0.55f, 1f, 0.48f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(100, 26));
            var hiTxt = AddTmp(go.transform, "HighLabel", "Quá cao", 16, new Color(1f, 0.52f, 0.45f), TextAlignmentOptions.Right,
                new Vector2(1, 0), new Vector2(1, 0), new Vector2(-106, 22), new Vector2(96, 26));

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
            so.FindProperty("lowSprite").objectReferenceValue = LoadSingle("Temperature/Icon_TemperatureLow");
            so.FindProperty("validSprite").objectReferenceValue = LoadSingle("Temperature/Icon_TemperatureValid");
            so.FindProperty("overheatSprite").objectReferenceValue = LoadSingle("Temperature/Icon_Overheat");
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(go, $"{PrefabDir}/LabTemperatureBar.prefab");
        }

        private static GameObject BuildReactorVisualPrefab()
        {
            var go = new GameObject("LabReactorVisual", typeof(RectTransform), typeof(LabReactorVisual));
            ((RectTransform)go.transform).sizeDelta = new Vector2(300, 340);

            // Exact Section 5 multi-layer hierarchy
            var reactorBase = AddImg(go.transform, "ReactorBase", LoadSingle("Equipment/Equipment_Reactor_Base"),
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 96), new Vector2(268, 204));
            reactorBase.preserveAspect = true;

            var heaterGo = AddImg(go.transform, "HeaterGlow", null,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 74), new Vector2(188, 86));
            var heaterAnim = heaterGo.gameObject.AddComponent<LabSpriteAnimator>();

            var coolerGo = AddImg(go.transform, "CoolerFan", null,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(114, 64), new Vector2(96, 54));
            var coolerAnim = coolerGo.gameObject.AddComponent<LabSpriteAnimator>();

            var glassBack = AddImg(go.transform, "GlassBack", LoadSingle("Equipment/Equipment_Reactor_GlassBack"),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 34), new Vector2(240, 240));

            var liquid = AddImg(go.transform, "Liquid", LoadSingle("Equipment/Equipment_Reactor_Liquid"),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 34), new Vector2(240, 240), Image.Type.Simple, new Color(0.36f, 0.94f, 0.26f, 0.9f));

            var bubbleGo = AddImg(go.transform, "BubbleAnimation", null,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 38), new Vector2(226, 226));
            var bubbleAnim = bubbleGo.gameObject.AddComponent<LabSpriteAnimator>();

            var glassFront = AddImg(go.transform, "GlassFront", LoadSingle("Equipment/Equipment_Reactor_Glass"),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 34), new Vector2(240, 240));

            var vaporGo = AddImg(go.transform, "VaporVFX", null,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(220, 220));
            var vaporAnim = vaporGo.gameObject.AddComponent<LabSpriteAnimator>();

            var reactionLight = AddImg(go.transform, "ReactionLight", LoadSingle("Equipment/Equipment_Reactor_Glow"),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 28), new Vector2(290, 290), Image.Type.Simple, new Color(0.4f, 1f, 0.3f, 0.22f));
            reactionLight.raycastTarget = false;

            var successGo = AddImg(go.transform, "SuccessVFX", null,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 32), new Vector2(280, 280));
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
            ((RectTransform)go.transform).sizeDelta = new Vector2(1480, 186);
            var bg = go.GetComponent<Image>();
            bg.sprite = LoadSingle("UI/Panel_Process");
            bg.type = Image.Type.Sliced;

            // Header pill
            var hdr = AddImg(go.transform, "HeaderPill", LoadSingle("UI/Panel_Header"),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 6), new Vector2(680, 38), Image.Type.Sliced);
            AddImg(hdr.transform, "LabIcon", LoadSingle("UI/Icon_Lab"),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(28, 28));
            AddTmp(hdr.transform, "Title", "Quy trình phản ứng  <color=#ffffff88>(Tự động theo giai đoạn)</color>", 20, Color.white,
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(14, 0), new Vector2(-34, 0));

            var proc = go.GetComponent<LabReactionProcess>();
            var so = new SerializedObject(proc);
            var slotsProp = so.FindProperty("stepSlots");
            slotsProp.arraySize = 4;

            for (int i = 0; i < 4; i++)
            {
                float x = -596 + i * 184;
                var slotRoot = AddImg(go.transform, $"Step_{i}", LoadSingle("UI/Slot_Product"),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -10), new Vector2(126, 124), Image.Type.Sliced);
                var icon = AddImg(slotRoot.transform, "Icon", LoadSingle("Products/Product_H2SO4"),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 12), new Vector2(72, 72));
                icon.preserveAspect = true;
                var lbl = AddTmp(slotRoot.transform, "Label", "S", 20, Color.white, TextAlignmentOptions.Center,
                    new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 18), new Vector2(-8, 28), true);

                GameObject arrowObj = null;
                if (i < 3)
                {
                    arrowObj = AddImg(go.transform, $"Arrow_{i}", LoadSingle("UI/Icon_ArrowRight"),
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x + 92, -10), new Vector2(38, 38)).gameObject;
                }

                var elem = slotsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("root").objectReferenceValue = slotRoot.gameObject;
                elem.FindPropertyRelative("slotBackground").objectReferenceValue = slotRoot;
                elem.FindPropertyRelative("iconImage").objectReferenceValue = icon;
                elem.FindPropertyRelative("labelText").objectReferenceValue = lbl;
                elem.FindPropertyRelative("arrowAfter").objectReferenceValue = arrowObj;
            }

            // Interactive Catalyst group (V2O5 toggle)
            var catGroup = new GameObject("CatalystGroup", typeof(RectTransform));
            catGroup.transform.SetParent(go.transform, false);
            var catRt = (RectTransform)catGroup.transform;
            catRt.anchorMin = catRt.anchorMax = new Vector2(0.5f, 0.5f);
            catRt.anchoredPosition = new Vector2(168, -6);
            catRt.sizeDelta = new Vector2(150, 152);

            AddTmp(catGroup.transform, "CatTitle", "Xúc tác", 18, new Color(0.85f, 0.72f, 1f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(140, 24));
            var catSlot = AddImg(catGroup.transform, "CatSlotBtn", LoadSingle("UI/Slot_Catalyst"),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -4), new Vector2(104, 100), Image.Type.Sliced);
            var catBtn = catSlot.gameObject.AddComponent<Button>();
            var catGlow = AddImg(catSlot.transform, "GlowAnim", null, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            catGlow.raycastTarget = false;
            var catGlowAnim = catGlow.gameObject.AddComponent<LabSpriteAnimator>();
            var catIcon = AddImg(catSlot.transform, "Icon", LoadSingle("Resources/Resource_Catalyst"),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 12), new Vector2(54, 54));
            catIcon.raycastTarget = false;
            var catLbl = AddTmp(catSlot.transform, "Label", "V<sub>2</sub>O<sub>5</sub>", 18, Color.white, TextAlignmentOptions.Center,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 16), new Vector2(0, 24));
            var catState = AddTmp(catGroup.transform, "StateText", "BẤM GẮN", 14, new Color(0.95f, 0.82f, 0.45f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(140, 20));

            // Temperature bar instance (right side of Process panel)
            var tempInst = (GameObject)PrefabUtility.InstantiatePrefab(tempBarPrefab, go.transform);
            var tempRt = (RectTransform)tempInst.transform;
            tempRt.anchorMin = tempRt.anchorMax = new Vector2(1, 0.5f);
            tempRt.anchoredPosition = new Vector2(-240, -6);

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
            ((RectTransform)go.transform).sizeDelta = new Vector2(1480, 152);
            var bg = go.GetComponent<Image>();
            bg.sprite = LoadSingle("UI/Panel_Process");
            bg.type = Image.Type.Sliced;

            // Left: Hourglass + Status + Progress Bar
            AddImg(go.transform, "TimerIcon", LoadSingle("UI/Icon_Timer"),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(48, 24), new Vector2(44, 44));
            var statusTxt = AddTmp(go.transform, "StatusText", "Sẵn sàng phản ứng!", 23, Color.white, TextAlignmentOptions.Left,
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(304, 26), new Vector2(450, 38), true);

            var pBg = AddImg(go.transform, "ProgressBg", LoadSingle("UI/Progress_Background"),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(276, -28), new Vector2(486, 38), Image.Type.Sliced);
            var pFill = AddImg(pBg.transform, "ProgressFill", LoadSingle("UI/Progress_Fill"),
                Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-10, -10), Image.Type.Filled);
            pFill.fillMethod = Image.FillMethod.Horizontal;
            pFill.fillOrigin = 0;
            AddImg(pBg.transform, "ProgressFrame", LoadSingle("UI/Progress_Frame"),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Image.Type.Sliced);
            var timerTxt = AddTmp(pBg.transform, "TimerText", "0.0s / 5.0s", 20, Color.white, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Center: Result Gold Box
            var resBox = AddImg(go.transform, "ResultBox", LoadSingle("UI/Panel_Result"),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40, 0), new Vector2(400, 134), Image.Type.Sliced);
            var resHdr = AddImg(resBox.transform, "ResHeader", LoadSingle("UI/Panel_Header"),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 8), new Vector2(180, 32), Image.Type.Sliced);
            AddTmp(resHdr.transform, "ResTitle", "Kết quả dự kiến", 18, new Color(1f, 0.9f, 0.45f), TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var outIcon = AddImg(resBox.transform, "OutputIcon", LoadSingle("Ammunition/Ammo_Acid"),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(64, 64));
            outIcon.preserveAspect = true;
            var outName = AddTmp(resBox.transform, "OutputName", "Đạn Axit ×0", 23, Color.white, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(360, 32), true);

            // Right: PHẢN ỨNG / DỪNG Button
            var actImg = AddImg(go.transform, "ActionBtn", LoadSingle("UI/Button_Green"),
                new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-216, 0), new Vector2(360, 92), Image.Type.Sliced);
            var actBtn = actImg.gameObject.AddComponent<Button>();
            var actTxt = AddTmp(actImg.transform, "Label", "▶  PHẢN ỨNG", 28, Color.white, TextAlignmentOptions.Center,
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
            so.FindProperty("greenButtonSprite").objectReferenceValue = LoadSingle("UI/Button_Green");
            so.FindProperty("redButtonSprite").objectReferenceValue = LoadSingle("UI/Button_Red");
            so.FindProperty("disabledButtonSprite").objectReferenceValue = LoadSingle("UI/Button_Disabled");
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

            // 1. Fullscreen dark underground lab background
            var bg = AddImg(root.transform, "Lab_Background", LoadSingle("Background/Lab_Background"),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bg.raycastTarget = true;

            // Decorative lab props (centered in workbench region)
            AddImg(root.transform, "Lab_Vines_L", LoadSingle("Background/Lab_Vines"),
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(436, -110), new Vector2(126, 224));
            AddImg(root.transform, "Lab_Blueprint", LoadSingle("Background/Lab_Blueprint"),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-180, -210), new Vector2(236, 176));
            AddImg(root.transform, "Lab_Shelf_R", LoadSingle("Background/Lab_Shelf"),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(210, -245), new Vector2(204, 204));
            AddImg(root.transform, "Lab_Lamp", LoadSingle("Background/Lab_Lamp"),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-20, -68), new Vector2(268, 114));

            // 2. Center Workbench & Ingredients + Reactor
            AddImg(root.transform, "Lab_Workbench", LoadSingle("Background/Lab_Workbench"),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-42, -26), new Vector2(1020, 212));

            // Dynamic HorizontalLayoutGroup for Ingredient Slots (collapses unused slots cleanly!)
            var ingRowGo = new GameObject("IngredientRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            ingRowGo.transform.SetParent(root.transform, false);
            var ingRowRt = (RectTransform)ingRowGo.transform;
            ingRowRt.anchorMin = ingRowRt.anchorMax = new Vector2(0.5f, 0.5f);
            ingRowRt.anchoredPosition = new Vector2(-240, 116);
            ingRowRt.sizeDelta = new Vector2(580, 280);
            var hlg = ingRowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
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

            // Central multi-layer Reactor Visual on right side of workbench
            var reactorInst = (GameObject)PrefabUtility.InstantiatePrefab(reactorPrefab, root.transform);
            reactorInst.name = "LabReactorVisual";
            var rRt = (RectTransform)reactorInst.transform;
            rRt.anchorMin = rRt.anchorMax = new Vector2(0.5f, 0.5f);
            rRt.anchoredPosition = new Vector2(210, 134);

            // 3. Top Resource Bar (Sulfur, O2, H2O, Mg, KCl, V2O5 + Mining Timer + Close)
            var topBar = AddImg(root.transform, "TopResourceBar", LoadSingle("UI/Panel_Header"),
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-560, -44), new Vector2(960, 62), Image.Type.Sliced);

            TextMeshProUGUI MakeTopRes(string name, Sprite iconSpr, float x)
            {
                AddImg(topBar.transform, name + "_Icon", iconSpr,
                    new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x, 0), new Vector2(36, 36));
                return AddTmp(topBar.transform, name + "_Count", "0", 22, Color.white, TextAlignmentOptions.Left,
                    new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x + 56, 0), new Vector2(72, 34), true);
            }

            var sulfurTxt = MakeTopRes("Sulfur", LoadSingle("Resources/Resource_Sulfur"), 32);
            var o2Txt = MakeTopRes("O2", LoadSingle("Resources/Resource_Oxygen"), 166);
            var waterTxt = MakeTopRes("H2O", LoadSingle("Resources/Resource_Water"), 300);
            var mgTxt = MakeTopRes("Mg", LoadSingle("Resources/Resource_Magnesium"), 434);
            var kclTxt = MakeTopRes("KCl", LoadSingle("Resources/Resource_KCl"), 568);
            var catTxt = MakeTopRes("Catalyst", LoadSingle("Resources/Resource_Catalyst"), 702);

            // Mining phase countdown timer inside top bar
            AddImg(topBar.transform, "MiningTimer_Icon", LoadSingle("UI/Icon_Timer"),
                new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-118, 0), new Vector2(34, 34));
            var timerTxt = AddTmp(topBar.transform, "MiningTimer_Text", "--:--", 22, new Color(0.95f, 0.88f, 0.55f), TextAlignmentOptions.Left,
                new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-54, 0), new Vector2(88, 34), true);

            var closeImg = AddImg(root.transform, "CloseBtn", LoadSingle("UI/Icon_Close"),
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -44), new Vector2(54, 54));
            var closeBtn = closeImg.gameObject.AddComponent<Button>();

            // 4. Left Sidebar (~19% width = 364px)
            var sidebar = AddImg(root.transform, "LeftSidebar", LoadSingle("UI/Panel_Sidebar"),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(198, 0), new Vector2(364, 1032), Image.Type.Sliced);
            var sideHdr = AddImg(sidebar.transform, "Header", LoadSingle("UI/Panel_Header"),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -52), new Vector2(326, 70), Image.Type.Sliced);
            AddImg(sideHdr.transform, "Icon", LoadSingle("UI/Icon_Lab"),
                new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(36, 0), new Vector2(40, 40));
            AddTmp(sideHdr.transform, "Title", "Phòng thí nghiệm", 24, new Color(1f, 0.92f, 0.55f), TextAlignmentOptions.Left,
                new Vector2(0, 0), new Vector2(1, 1), new Vector2(32, 0), new Vector2(-74, 0), true);

            var tabs = new LabAmmoTab[3];
            for (int i = 0; i < 4; i++)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(tabPrefab, sidebar.transform);
                inst.name = $"AmmoTab_{i}";
                var rt = (RectTransform)inst.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1);
                rt.anchoredPosition = new Vector2(0, -158 - i * 112);
                tabs[i] = inst.GetComponent<LabAmmoTab>();
            }

            // 5. Right Info Panel
            var infoPanel = AddImg(root.transform, "RightInfoPanel", LoadSingle("UI/Panel_Info"),
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-236, -338), new Vector2(424, 492), Image.Type.Sliced);
            var infoIcon = AddImg(infoPanel.transform, "AmmoIcon", LoadSingle("Ammunition/Ammo_Acid"),
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(54, -50), new Vector2(60, 60));
            infoIcon.preserveAspect = true;
            var infoName = AddTmp(infoPanel.transform, "AmmoName", "Đạn Axit", 32, Color.white, TextAlignmentOptions.Left,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(46, -50), new Vector2(-110, 48), true);
            AddImg(infoPanel.transform, "Div", LoadSingle("UI/Divider_Horizontal"),
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -96), new Vector2(376, 10));

            AddTmp(infoPanel.transform, "FormulaHeader", "CÔNG THỨC CHẾ TẠO (GAMEPLAY)", 15, new Color(0.62f, 0.78f, 0.92f),
                TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -118), new Vector2(-40, 22));
            AddImg(infoPanel.transform, "IconFormula", LoadSingle("UI/Icon_Formula"),
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -156), new Vector2(32, 32));
            var infoFormula = AddTmp(infoPanel.transform, "Formula", "S + O<sub>2</sub> + H<sub>2</sub>O → H<sub>2</sub>SO<sub>4</sub>", 20, Color.white,
                TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -156), new Vector2(-78, 48), true);

            var infoRatio = AddTmp(infoPanel.transform, "Ratio", "1 S : 1 O<sub>2</sub> : 1 H<sub>2</sub>O", 18, new Color(0.95f, 0.85f, 0.45f),
                TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -210), new Vector2(-78, 44), true);

            AddImg(infoPanel.transform, "IconEffect", LoadSingle("UI/Icon_Effect"),
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -276), new Vector2(32, 32));
            var infoEffect = AddTmp(infoPanel.transform, "Effect", "Ăn mòn giáp dần theo thời gian", 19, Color.white,
                TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -278), new Vector2(-78, 76), true);

            AddImg(infoPanel.transform, "IconReactor", LoadSingle("Temperature/Icon_Overheat"),
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -372), new Vector2(32, 32));
            var infoReactor = AddTmp(infoPanel.transform, "ReactorImpact", "Tác động lên lò: Không", 18, new Color(0.85f, 0.9f, 0.95f),
                TextAlignmentOptions.TopLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -374), new Vector2(-78, 52), true);

            var infoStock = AddTmp(infoPanel.transform, "CurrentAmmo", "Đang có trong pháo: 0", 20, new Color(0.95f, 0.85f, 0.45f),
                TextAlignmentOptions.BottomLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 26), new Vector2(-42, 32), true);

            // 6. Lower Process Panel & Bottom Result Panel (aligned right of LeftSidebar)
            var procInst = (GameObject)PrefabUtility.InstantiatePrefab(processPrefab, root.transform);
            var pRt = (RectTransform)procInst.transform;
            pRt.anchorMin = pRt.anchorMax = new Vector2(0.5f, 0);
            pRt.anchoredPosition = new Vector2(194, 316);

            var resInst = (GameObject)PrefabUtility.InstantiatePrefab(resultPrefab, root.transform);
            var resRt = (RectTransform)resInst.transform;
            resRt.anchorMin = resRt.anchorMax = new Vector2(0.5f, 0);
            resRt.anchoredPosition = new Vector2(194, 134);

            // Footer disclaimer (TMP, distinguishes game crafting from real chemistry)
            AddTmp(root.transform, "Disclaimer", "ⓘ  Sơ đồ hóa học chỉ mang tính minh họa — công thức chế tạo theo cân bằng game.  (Bấm T để đóng, thời gian pha đào vẫn trôi)",
                18, new Color(0.82f, 0.86f, 0.94f, 0.82f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(194, 28), new Vector2(1460, 32), true);

            // Flash overlay
            var flash = AddImg(root.transform, "FlashOverlay", null, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Image.Type.Simple, new Color(0, 0, 0, 0));
            flash.raycastTarget = false;
            flash.enabled = false;

            // Populate ChemistryLabVisualController sprite & animation library
            var visCtrl = root.GetComponent<ChemistryLabVisualController>();
            var singleList = new List<ChemistryLabVisualController.NamedSprite>();
            var animList = new List<ChemistryLabVisualController.NamedAnim>();

            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                var n = Path.GetFileNameWithoutExtension(p);
                var all = LoadStripSprites(p);
                if (all.Length > 1)
                    animList.Add(new ChemistryLabVisualController.NamedAnim { key = n, frames = all });
                else if (all.Length == 1)
                    singleList.Add(new ChemistryLabVisualController.NamedSprite { key = n, sprite = all[0] });
            }
            visCtrl.SetLibrary(singleList.ToArray(), animList.ToArray(), reactorInst.GetComponent<LabReactorVisual>());

            // Wire ChemistryLabUI serialized references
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

            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/ChemistryLabUI.prefab");
            PrefabUtility.SaveAsPrefabAsset(root, $"{ResourcesDir}/ChemistryLabUI.prefab");
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
