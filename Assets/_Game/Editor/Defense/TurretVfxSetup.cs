using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Underlab.Defense;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Underlab.Editor.Defense
{
    public static class TurretVfxSetup
    {
        private const string VfxRoot = "Assets/_Game/Art/VFX pháo";
        private const string PrefabDir = "Assets/_Game/Prefabs/VFX/Turret";
        private const string DefensePrefabPath = "Assets/_Game/Prefabs/Defense/DefenseRoot.prefab";
        private const float Ppu = 128f;

        [MenuItem("Underlab/Defense/Setup Turret VFX Prefabs")]
        public static void RunSetup()
        {
            Directory.CreateDirectory(PrefabDir);

            // 1. Slice & configure all VFX textures
            ConfigureSingle($"{VfxRoot}/pháo năng lượng/vfx_energy_bullet.png", new Vector2(0.5f, 0.5f));
            ConfigureSingle($"{VfxRoot}/pháo năng lượng/vfx_muzzle_flash.png", new Vector2(0.5f, 0.18f));
            ConfigureSingle($"{VfxRoot}/pháo năng lượng/vfx_hit_burst.png", new Vector2(0.5f, 0.5f));
            ConfigureSingle($"{VfxRoot}/pháo năng lượng/vfx_hit_ring.png", new Vector2(0.5f, 0.5f));
            ConfigureSingle($"{VfxRoot}/pháo năng lượng/vfx_hit_spark.png", new Vector2(0.5f, 0.5f));
            ConfigureSingle($"{VfxRoot}/pháo năng lượng/vfx_soft_glow.png", new Vector2(0.5f, 0.5f));

            SliceGrid($"{VfxRoot}/pháo axit/vfx_acid_bullet_sheet_6f.png", 6, 1, new Vector2(0.5f, 0.5f));
            SliceGrid($"{VfxRoot}/pháo axit/vfx_acid_muzzle_sheet_6f.png", 6, 1, new Vector2(0.5f, 0.18f));
            SliceGrid($"{VfxRoot}/pháo axit/vfx_acid_splash_sheet_8f.png", 4, 2, new Vector2(0.5f, 0.5f));

            SliceGrid($"{VfxRoot}/pháo lửa/vfx_fire_bullet_sheet_6f.png", 6, 1, new Vector2(0.5f, 0.5f));
            SliceGrid($"{VfxRoot}/pháo lửa/vfx_fire_muzzle_sheet_6f.png", 6, 1, new Vector2(0.5f, 0.18f));
            SliceGrid($"{VfxRoot}/pháo lửa/vfx_fire_ignite_sheet_8f.png", 4, 2, new Vector2(0.5f, 0.5f));

            SliceGrid($"{VfxRoot}/pháo băng/vfx_ice_bullet_sheet_6f.png", 6, 1, new Vector2(0.5f, 0.5f));
            SliceGrid($"{VfxRoot}/pháo băng/vfx_ice_muzzle_sheet_6f.png", 6, 1, new Vector2(0.5f, 0.18f));
            SliceGrid($"{VfxRoot}/pháo băng/vfx_ice_shatter_sheet_8f.png", 4, 2, new Vector2(0.5f, 0.5f));

            AssetDatabase.Refresh();

            // 2. Build Hit VFX prefabs
            var hitEnergy = CreateEnergyHitPrefab();
            var hitAcid = CreateSheetVfxPrefab("Hit_Acid", LoadSprites($"{VfxRoot}/pháo axit/vfx_acid_splash_sheet_8f.png"), 24f, 17, 0.9f);
            var hitFire = CreateSheetVfxPrefab("Hit_Fire", LoadSprites($"{VfxRoot}/pháo lửa/vfx_fire_ignite_sheet_8f.png"), 24f, 17, 1.0f);
            var hitIce = CreateSheetVfxPrefab("Hit_Ice", LoadSprites($"{VfxRoot}/pháo băng/vfx_ice_shatter_sheet_8f.png"), 24f, 17, 0.95f);

            // 3. Build Muzzle Flash prefabs
            var muzzleEnergy = CreateEnergyMuzzlePrefab();
            var muzzleAcid = CreateSheetVfxPrefab("Muzzle_Acid", LoadSprites($"{VfxRoot}/pháo axit/vfx_acid_muzzle_sheet_6f.png"), 30f, 16, 0.85f);
            var muzzleFire = CreateSheetVfxPrefab("Muzzle_Fire", LoadSprites($"{VfxRoot}/pháo lửa/vfx_fire_muzzle_sheet_6f.png"), 30f, 16, 0.85f);
            var muzzleIce = CreateSheetVfxPrefab("Muzzle_Ice", LoadSprites($"{VfxRoot}/pháo băng/vfx_ice_muzzle_sheet_6f.png"), 30f, 16, 0.85f);

            // 4. Build Bullet prefabs
            var bulletEnergy = CreateBulletPrefab("Bullet_Energy", LoadSprites($"{VfxRoot}/pháo năng lượng/vfx_energy_bullet.png"), hitEnergy, 20f, 0.72f);
            var bulletAcid = CreateBulletPrefab("Bullet_Acid", LoadSprites($"{VfxRoot}/pháo axit/vfx_acid_bullet_sheet_6f.png"), hitAcid, 20f, 0.72f);
            var bulletFire = CreateBulletPrefab("Bullet_Fire", LoadSprites($"{VfxRoot}/pháo lửa/vfx_fire_bullet_sheet_6f.png"), hitFire, 20f, 0.72f);
            var bulletIce = CreateBulletPrefab("Bullet_Ice", LoadSprites($"{VfxRoot}/pháo băng/vfx_ice_bullet_sheet_6f.png"), hitIce, 20f, 0.72f);

            // 5. Wire into DefenseRoot.prefab
            WireDefensePrefab(
                new[] { bulletEnergy, bulletAcid, bulletFire, bulletIce },
                new[] { muzzleEnergy, muzzleAcid, muzzleFire, muzzleIce },
                new[] { hitEnergy, hitAcid, hitFire, hitIce });

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[TurretVfxSetup] Hoàn tất slice VFX pháo, tạo 12 prefab và gắn vào DefenseRoot.prefab!");
        }

        private static void ConfigureSingle(string path, Vector2 pivot)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = Ppu;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static void SliceGrid(string path, int cols, int rows, Vector2 pivot)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = Ppu;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            dataProvider.InitSpriteEditorDataProvider();

            var texProvider = dataProvider.GetDataProvider<ITextureDataProvider>();
            texProvider.GetTextureActualWidthAndHeight(out int texW, out int texH);

            int cellW = texW / cols;
            int cellH = texH / rows;
            string baseName = Path.GetFileNameWithoutExtension(path);
            var rects = new List<SpriteRect>(cols * rows);

            int idx = 0;
            for (int r = 0; r < rows; r++)
            {
                // Hàng trên trước (y lớn -> nhỏ) để đúng thứ tự frame 0..N-1.
                int y = texH - (r + 1) * cellH;
                for (int c = 0; c < cols; c++)
                {
                    rects.Add(new SpriteRect
                    {
                        name = $"{baseName}_{idx}",
                        spriteID = GUID.Generate(),
                        rect = new Rect(c * cellW, y, cellW, cellH),
                        alignment = SpriteAlignment.Custom,
                        pivot = pivot
                    });
                    idx++;
                }
            }

            dataProvider.SetSpriteRects(rects.ToArray());
            dataProvider.Apply();
            importer.SaveAndReimport();
        }

        private static Sprite[] LoadSprites(string path)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            Array.Sort(sprites, (a, b) =>
            {
                int ai = ExtractTrailingIndex(a.name);
                int bi = ExtractTrailingIndex(b.name);
                return ai != bi ? ai.CompareTo(bi) : string.CompareOrdinal(a.name, b.name);
            });
            return sprites;
        }

        private static int ExtractTrailingIndex(string name)
        {
            int underscore = name.LastIndexOf('_');
            if (underscore >= 0 && int.TryParse(name.Substring(underscore + 1), out int n)) return n;
            return 0;
        }

        private static Projectile CreateBulletPrefab(string name, Sprite[] frames, GameObject hitVfx, float fps, float scale)
        {
            var go = new GameObject(name);
            go.transform.localScale = Vector3.one * scale;

            var sr = go.AddComponent<SpriteRenderer>();
            if (frames.Length > 0) sr.sprite = frames[0];
            sr.sortingOrder = 15;

            var vfx = go.AddComponent<TurretVfxSprite>();
            vfx.frames = frames;
            vfx.fps = fps;
            vfx.loop = true;
            vfx.destroyOnFinish = false;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.25f;

            var proj = go.AddComponent<Projectile>();
            proj.spriteAngleOffset = -90f;
            proj.hitVfxPrefab = hitVfx;

            string savePath = $"{PrefabDir}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, savePath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab.GetComponent<Projectile>();
        }

        private static GameObject CreateSheetVfxPrefab(string name, Sprite[] frames, float fps, int sortingOrder, float scale)
        {
            var go = new GameObject(name);
            go.transform.localScale = Vector3.one * scale;

            var sr = go.AddComponent<SpriteRenderer>();
            if (frames.Length > 0) sr.sprite = frames[0];
            sr.sortingOrder = sortingOrder;

            var vfx = go.AddComponent<TurretVfxSprite>();
            vfx.frames = frames;
            vfx.fps = fps;
            vfx.loop = false;
            vfx.destroyOnFinish = true;

            string savePath = $"{PrefabDir}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, savePath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject CreateEnergyMuzzlePrefab()
        {
            var flashFrames = LoadSprites($"{VfxRoot}/pháo năng lượng/vfx_muzzle_flash.png");
            var glowFrames = LoadSprites($"{VfxRoot}/pháo năng lượng/vfx_soft_glow.png");

            var go = new GameObject("Muzzle_Energy");
            go.transform.localScale = Vector3.one * 0.75f;

            var sr = go.AddComponent<SpriteRenderer>();
            if (flashFrames.Length > 0) sr.sprite = flashFrames[0];
            sr.sortingOrder = 16;

            var vfx = go.AddComponent<TurretVfxSprite>();
            vfx.frames = flashFrames;
            vfx.loop = false;
            vfx.destroyOnFinish = true;
            vfx.singleFrameDuration = 0.08f;
            vfx.animateScale = true;
            vfx.startScale = 0.8f;
            vfx.endScale = 1.15f;
            vfx.fadeOut = true;

            if (glowFrames.Length > 0)
            {
                var glow = new GameObject("Glow");
                glow.transform.SetParent(go.transform, false);
                glow.transform.localScale = Vector3.one * 0.85f;
                var gsr = glow.AddComponent<SpriteRenderer>();
                gsr.sprite = glowFrames[0];
                gsr.color = new Color(0.35f, 1f, 0.95f, 0.7f);
                gsr.sortingOrder = 15;
            }

            string savePath = $"{PrefabDir}/Muzzle_Energy.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, savePath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject CreateEnergyHitPrefab()
        {
            var burstFrames = LoadSprites($"{VfxRoot}/pháo năng lượng/vfx_hit_burst.png");
            var ringFrames = LoadSprites($"{VfxRoot}/pháo năng lượng/vfx_hit_ring.png");

            var go = new GameObject("Hit_Energy");
            go.transform.localScale = Vector3.one * 0.7f;

            var sr = go.AddComponent<SpriteRenderer>();
            if (burstFrames.Length > 0) sr.sprite = burstFrames[0];
            sr.sortingOrder = 17;

            var vfx = go.AddComponent<TurretVfxSprite>();
            vfx.frames = burstFrames;
            vfx.loop = false;
            vfx.destroyOnFinish = true;
            vfx.singleFrameDuration = 0.16f;
            vfx.animateScale = true;
            vfx.startScale = 0.55f;
            vfx.endScale = 1.25f;
            vfx.fadeOut = true;

            if (ringFrames.Length > 0)
            {
                var ring = new GameObject("Ring");
                ring.transform.SetParent(go.transform, false);
                var rsr = ring.AddComponent<SpriteRenderer>();
                rsr.sprite = ringFrames[0];
                rsr.sortingOrder = 16;
                var rvfx = ring.AddComponent<TurretVfxSprite>();
                rvfx.frames = ringFrames;
                rvfx.loop = false;
                rvfx.destroyOnFinish = false;
                rvfx.singleFrameDuration = 0.15f;
                rvfx.animateScale = true;
                rvfx.startScale = 0.4f;
                rvfx.endScale = 1.35f;
                rvfx.fadeOut = true;
            }

            string savePath = $"{PrefabDir}/Hit_Energy.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, savePath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static void WireDefensePrefab(Projectile[] bullets, GameObject[] muzzles, GameObject[] hits)
        {
            var root = PrefabUtility.LoadPrefabContents(DefensePrefabPath);
            try
            {
                var turret = root.GetComponentInChildren<Turret>(true);
                if (!turret)
                {
                    Debug.LogError("[TurretVfxSetup] Không tìm thấy Turret trong DefenseRoot.prefab!");
                    return;
                }

                // Đặt Muzzle (firePoint) làm con trực tiếp của Turret tại đúng miệng pháo chan_cannon (y = 0.52), rồi xoá Barrel.
                Transform firePoint = turret.firePoint;
                if (!firePoint)
                {
                    var found = turret.transform.Find("Muzzle") ?? (turret.barrel ? turret.barrel.Find("Muzzle") : null);
                    if (found) firePoint = found;
                }
                if (!firePoint)
                {
                    var go = new GameObject("Muzzle");
                    firePoint = go.transform;
                }
                firePoint.SetParent(turret.transform, false);
                firePoint.localPosition = new Vector3(0f, 0.52f, 0f);
                firePoint.localRotation = Quaternion.identity;
                firePoint.localScale = Vector3.one;
                turret.firePoint = firePoint;

                Transform barrel = turret.barrel ? turret.barrel : turret.transform.Find("Barrel");
                if (barrel && barrel != turret.transform)
                {
                    UnityEngine.Object.DestroyImmediate(barrel.gameObject);
                }
                turret.barrel = null;

                string[] labels = { "Pháo Năng Lượng (0)", "Pháo Axit (1)", "Pháo Lửa (2)", "Pháo Băng (3)" };
                float[] durations = { 0.08f, 0.2f, 0.2f, 0.2f };
                turret.ammoVisuals = new Turret.AmmoVisualSet[4];
                for (int i = 0; i < 4; i++)
                {
                    turret.ammoVisuals[i] = new Turret.AmmoVisualSet
                    {
                        label = labels[i],
                        bulletPrefab = bullets[i],
                        muzzleFlashPrefab = muzzles[i],
                        hitVfxPrefab = hits[i],
                        muzzleFlashDuration = durations[i],
                        bulletAngleOffset = -90f
                    };
                }

                PrefabUtility.SaveAsPrefabAsset(root, DefensePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
