#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Drop-in Unity Editor helper for UNDERLAB Hand-Painted UI Kit.
/// Run via menu: Tools -> UNDERLAB -> Apply All UI 9-Slice & Import Settings
/// </summary>
public static class UnderlabUIAutoSetup
{
    // Unity spriteBorder uses Vector4(Left, Bottom, Right, Top)
    private static readonly Dictionary<string, Vector4> NineSliceBorders = new Dictionary<string, Vector4>
    {
        // 01_Panels_9Slice
        { "ui_panel_metal",             new Vector4(28, 28, 28, 28) },
        { "ui_panel_alert_metal",       new Vector4(28, 28, 28, 28) },
        { "ui_panel",                   new Vector4(28, 28, 28, 28) },
        { "ui_panel_alert",             new Vector4(28, 28, 28, 28) },
        { "ui_panel_frame",             new Vector4(24, 24, 24, 24) },
        { "ui_panel_alert_frame",       new Vector4(24, 24, 24, 24) },
        { "ui_panel_inset_metal",       new Vector4(20, 20, 20, 20) },
        { "ui_panel_inset_alert_metal", new Vector4(20, 20, 20, 20) },
        { "ui_panel_inset",             new Vector4(20, 20, 20, 20) },
        { "ui_panel_inset_alert",       new Vector4(20, 20, 20, 20) },
        { "ui_dossier_panel",           new Vector4(24, 24, 24, 24) },
        { "ui_dossier_card",            new Vector4(16, 16, 16, 16) },
        { "ui_toast_warning",           new Vector4(16, 12, 16, 12) },
        { "ui_mix_slot_filled",         new Vector4(18, 18, 18, 18) },
        { "ui_mix_slot_empty",          new Vector4(18, 18, 18, 18) },
        { "ui_mix_output_panel",        new Vector4(18, 18, 18, 18) },
        { "ui_footer_hint_bar",         new Vector4(16, 10, 16, 14) },

        // 03_Buttons_Controls
        { "ui_button",                  new Vector4(48, 34, 48, 34) },
        { "ui_button_hover",            new Vector4(48, 34, 48, 34) },
        { "ui_button_pressed",          new Vector4(48, 34, 48, 34) },
        { "ui_slider_bg",               new Vector4(10, 5, 10, 5) },
        { "ui_slider_fill",             new Vector4(4, 3, 4, 3) },
        { "ui_toggle_row",              new Vector4(14, 12, 14, 12) },
        { "ui_toggle_row_on",           new Vector4(14, 12, 14, 12) },
        { "ui_keycap",                  new Vector4(14, 14, 14, 12) },
        { "ui_keybind_cell",            new Vector4(12, 10, 12, 10) },
        { "ui_keybind_cell_hover",      new Vector4(12, 10, 12, 10) },
        { "ui_keybind_cell_empty",      new Vector4(12, 10, 12, 10) },

        // 04_Bars_Gauges_HUD
        { "ui_bar_frame",               new Vector4(12, 8, 12, 8) },
        { "ui_bar_fill_hp",             new Vector4(6, 4, 6, 4) },
        { "ui_bar_fill_cyan",           new Vector4(6, 4, 6, 4) },
        { "ui_bar_fill_amber",          new Vector4(6, 4, 6, 4) },
        { "ui_bar_fill_acid",           new Vector4(6, 4, 6, 4) },
        { "ui_bar_fill_heat",           new Vector4(6, 4, 6, 4) },
        { "ui_bar_fill_weight",         new Vector4(6, 4, 6, 4) },
        { "ui_wave_warning",            new Vector4(52, 24, 52, 24) },

        // 05_Slots_Upgrades
        { "ui_upgrade_tag_avail",       new Vector4(10, 8, 16, 8) },
        { "ui_upgrade_tag_bought",      new Vector4(10, 8, 16, 8) },
        { "ui_upgrade_tag_selected",    new Vector4(10, 8, 16, 8) },
        { "ui_upgrade_tag_locked",      new Vector4(10, 8, 16, 8) },
        { "ui_cost_tag",                new Vector4(10, 8, 10, 8) }
    };

    [MenuItem("Tools/UNDERLAB/Apply All UI 9-Slice & Import Settings")]
    public static void ApplyAll()
    {
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" });
        int updated = 0;

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.Contains("UNDERLAB_Unity_UI_Export")) continue;
                if (!path.EndsWith(".png")) continue;

                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                string name = Path.GetFileNameWithoutExtension(path);
                if (name == "PREVIEW_All_Exported_Sprites") continue;

                bool isSeamlessTex = name.StartsWith("tex_");

                importer.textureType = isSeamlessTex ? TextureImporterType.Default : TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = isSeamlessTex ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;

                if (!isSeamlessTex && NineSliceBorders.TryGetValue(name, out Vector4 border))
                {
                    importer.spriteBorder = border;
                }

                importer.SaveAndReimport();
                updated++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            AssetDatabase.Refresh();
        }

        Debug.Log($"[UNDERLAB UI] Configured {updated} textures & 9-slice sprites successfully!");
    }
}
#endif
