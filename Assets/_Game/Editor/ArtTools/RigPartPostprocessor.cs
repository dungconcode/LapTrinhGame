using System;
using UnityEditor;
using UnityEngine;

namespace Underlab.EditorTools.Art
{
    /// <summary>
    /// Tự cấu hình import cho ảnh bộ phận của rig Spine (cả rig 3/4 và rig 1/2 nhìn ngang).
    /// Quy ước tỉ lệ: 1 đơn vị Spine = 0.40 px trong frame 256 px ứng với world_w = 1.1
    /// => 1 đơn vị Spine = 0.44 / 256 = 0.00171875 ô Unity => PPU = 256 / 0.44 ≈ 581.8182.
    /// Bật Mipmap (Kaiser) + Trilinear + Uncompressed RGBA32 để khi camera gameplay zoom xa (orthographicSize = 7,
    /// thu nhỏ ~14 lần) nét vẽ mảng vẫn mịn sắc, không bị vỡ hạt răng cưa hay nén khối DXT.
    /// </summary>
    public class RigPartPostprocessor : AssetPostprocessor
    {
        public const string RigPlayerFolder = "Assets/_Game/Art/char/rig_player/";
        public const string RigSideFolder = "Assets/_Game/Art/char/rig_side/";
        public const float UnitsPerSpine = 0.40f * 1.1f / 256f;
        public const float RigPixelsPerUnit = 1f / UnitsPerSpine;

        private void OnPreprocessTexture()
        {
            var path = assetPath.Replace('\\', '/');
            bool isRigPart = path.StartsWith(RigPlayerFolder, StringComparison.OrdinalIgnoreCase) ||
                             path.StartsWith(RigSideFolder, StringComparison.OrdinalIgnoreCase);
            if (!isRigPart || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return;

            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = RigPixelsPerUnit;
            ti.mipmapEnabled = true;
            ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            ti.borderMipmap = true;
            ti.mipMapBias = -0.2f;
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Trilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.npotScale = TextureImporterNPOTScale.None;

            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            settings.spriteExtrude = 1u;
            ti.SetTextureSettings(settings);
        }
    }
}
