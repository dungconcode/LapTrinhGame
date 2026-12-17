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
        public static void ConfigureCannon(Turret turret)
        {
            var barrel = turret.barrel ? turret.barrel : turret.transform.Find("Barrel");
            if (!barrel || barrel == turret.transform) barrel = new GameObject("Barrel").transform;
            barrel.SetParent(turret.transform, false);
            barrel.localPosition = Vector3.zero;
            barrel.localRotation = Quaternion.identity;
            barrel.localScale = Vector3.one;
            turret.barrel = barrel;

            var muzzle = turret.firePoint ? turret.firePoint : turret.transform.Find("Muzzle");
            if (!muzzle) muzzle = barrel.Find("Muzzle");
            if (!muzzle) muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(turret.transform, false);
            muzzle.localPosition = Vector3.up * .84f;
            muzzle.localRotation = Quaternion.identity;
            muzzle.localScale = Vector3.one;
            turret.firePoint = muzzle;

            ConfigureVisual(turret.gameObject, "chan_cannon", 5);
            ConfigureVisual(barrel.gameObject, "nong_cannon", 4);
        }

        private static void ConfigureVisual(GameObject part, string id, int order)
        {
            if (!part.TryGetComponent<SpriteRenderer>(out var renderer)) renderer = part.AddComponent<SpriteRenderer>();
            if (!part.TryGetComponent<DefenseVisual>(out var visual)) visual = part.AddComponent<DefenseVisual>();
            visual.artId = id;
            renderer.sprite = Underlab.Art.ArtDatabase.GetSprite(id);
            renderer.sortingOrder = order;
            renderer.enabled = true;
        }

        private const string VfxRoot = "Assets/_Game/Art/VFX pháo";
        private const string PrefabDir = "Assets/_Game/Prefabs/VFX/Turret";
        private const string MaterialDir = "Assets/_Game/Materials/VFX";
        private const string DefensePrefabPath = "Assets/_Game/Prefabs/Defense/DefenseRoot.prefab";
        private const float Ppu = 128f;

        [MenuItem("Underlab/Defense/Setup Turret VFX Prefabs")]
        public static void RunSetup()
        {
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(MaterialDir);

            // 1. Slice & configure ALL 22 VFX textures across 4 cannon types
            // Pháo năng lượng (6 single)
            ConfigureSingle($"{VfxRoot}/pháo năng lượng/vfx_energy_bullet.png", new Vector2(0.5f, 0.5f));
            ConfigureSingle($"{VfxRoot}/pháo năng lượng/vfx_muzzle_flash.png", new Vector2(0.5f, 0.18f));
            ConfigureSingle($"{VfxRoot}/pháo năng lượng/vfx_hit_burst.png", new Vector2(0.5f, 0.5f));
            ConfigureSingle($"{VfxRoot}/pháo năng lượng/vfx_hit_ring.png", new Vector2(0.5f, 0.5f));
            ConfigureSingle($"{VfxRoot}/pháo năng lượng/vfx_hit_spark.png", new Vector2(0.5f, 0.5f));
            ConfigureSingle($"{VfxRoot}/pháo năng lượng/vfx_soft_glow.png", new Vector2(0.5f, 0.5f));

            // Pháo axit (3 sheets + 3 particles)
            SliceGrid($"{VfxRoot}/pháo axit/vfx_acid_bullet_sheet_6f.png", 6, 1, new Vector2(0.5f, 0.5f));
            SliceGrid($"{VfxRoot}/pháo axit/vfx_acid_muzzle_sheet_6f.png", 6, 1, new Vector2(0.5f, 0.18f));
            SliceGrid($"{VfxRoot}/pháo axit/vfx_acid_splash_sheet_8f.png", 4, 2, new Vector2(0.5f, 0.5f));
            ConfigureSingle($"{VfxRoot}/pháo axit/vfx_acid_bubble.png", new Vector2(0.5f, 0.5f));
            ConfigureSingle($"{VfxRoot}/pháo axit/vfx_acid_drop.png", new Vector2(0.5f, 0.5f));
            ConfigureSingle($"{VfxRoot}/pháo axit/vfx_acid_fume.png", new Vector2(0.5f, 0.5f));

            // Pháo lửa (3 sheets + 2 particles; ignite pivot 0.38 để lửa bốc lên từ điểm trúng)
            SliceGrid($"{VfxRoot}/pháo lửa/vfx_fire_bullet_sheet_6f.png", 6, 1, new Vector2(0.5f, 0.5f));
            SliceGrid($"{VfxRoot}/pháo lửa/vfx_fire_muzzle_sheet_6f.png", 6, 1, new Vector2(0.5f, 0.18f));
            SliceGrid($"{VfxRoot}/pháo lửa/vfx_fire_ignite_sheet_8f.png", 4, 2, new Vector2(0.5f, 0.38f));
            ConfigureSingle($"{VfxRoot}/pháo lửa/vfx_fire_ember_soft.png", new Vector2(0.5f, 0.5f));
            ConfigureSingle($"{VfxRoot}/pháo lửa/vfx_fire_glow_soft.png", new Vector2(0.5f, 0.5f));

            // Pháo băng (3 sheets + 2 particles)
            SliceGrid($"{VfxRoot}/pháo băng/vfx_ice_bullet_sheet_6f.png", 6, 1, new Vector2(0.5f, 0.5f));
            SliceGrid($"{VfxRoot}/pháo băng/vfx_ice_muzzle_sheet_6f.png", 6, 1, new Vector2(0.5f, 0.18f));
            SliceGrid($"{VfxRoot}/pháo băng/vfx_ice_shatter_sheet_8f.png", 4, 2, new Vector2(0.5f, 0.5f));
            ConfigureSingle($"{VfxRoot}/pháo băng/vfx_ice_mist.png", new Vector2(0.5f, 0.5f));
            ConfigureSingle($"{VfxRoot}/pháo băng/vfx_ice_shard.png", new Vector2(0.5f, 0.5f));

            AssetDatabase.Refresh();

            // 2. Create / update shared Additive & Alpha VFX materials
            var matSpriteAdd = EnsureMaterial("Mat_TurretVfx_Additive", "Underlab/SpriteAdditive", null);
            var matEnergySpark = EnsureMaterial("Mat_Part_EnergySpark", "Underlab/SpriteAdditive", $"{VfxRoot}/pháo năng lượng/vfx_hit_spark.png");
            var matAcidFume = EnsureMaterial("Mat_Part_AcidFume", "Sprites/Default", $"{VfxRoot}/pháo axit/vfx_acid_fume.png");
            var matAcidDrop = EnsureMaterial("Mat_Part_AcidDrop", "Underlab/SpriteAdditive", $"{VfxRoot}/pháo axit/vfx_acid_drop.png");
            var matAcidBubble = EnsureMaterial("Mat_Part_AcidBubble", "Underlab/SpriteAdditive", $"{VfxRoot}/pháo axit/vfx_acid_bubble.png");
            var matFireEmber = EnsureMaterial("Mat_Part_FireEmber", "Underlab/SpriteAdditive", $"{VfxRoot}/pháo lửa/vfx_fire_ember_soft.png");
            var matIceMist = EnsureMaterial("Mat_Part_IceMist", "Sprites/Default", $"{VfxRoot}/pháo băng/vfx_ice_mist.png");
            var matIceShard = EnsureMaterial("Mat_Part_IceShard", "Underlab/SpriteAdditive", $"{VfxRoot}/pháo băng/vfx_ice_shard.png");

            // 3. Build Hit VFX prefabs (matching all 4 HTML previews)
            var hitEnergy = CreateEnergyHitPrefab(matSpriteAdd, matEnergySpark);
            var hitAcid = CreateAcidHitPrefab(matSpriteAdd, matAcidFume, matAcidDrop, matAcidBubble);
            var hitFire = CreateFireHitPrefab(matSpriteAdd, matFireEmber);
            var hitIce = CreateIceHitPrefab(matSpriteAdd, matIceMist, matIceShard);

            // 4. Build Muzzle Flash prefabs
            var muzzleEnergy = CreateEnergyMuzzlePrefab(matSpriteAdd, matEnergySpark);
            var muzzleAcid = CreateAcidMuzzlePrefab(matSpriteAdd, matAcidFume);
            var muzzleFire = CreateFireMuzzlePrefab(matSpriteAdd, matFireEmber);
            var muzzleIce = CreateIceMuzzlePrefab(matSpriteAdd, matIceMist);

            // 5. Build Bullet prefabs (with element particle trails)
            var bulletEnergy = CreateEnergyBulletPrefab(matSpriteAdd, hitEnergy);
            var bulletAcid = CreateAcidBulletPrefab(matSpriteAdd, matAcidDrop, hitAcid);
            var bulletFire = CreateFireBulletPrefab(matSpriteAdd, matFireEmber, hitFire);
            var bulletIce = CreateIceBulletPrefab(matSpriteAdd, matIceMist, hitIce);

            // 6. Wire into DefenseRoot.prefab
            WireDefensePrefab(
                new[] { bulletEnergy, bulletAcid, bulletFire, bulletIce },
                new[] { muzzleEnergy, muzzleAcid, muzzleFire, muzzleIce },
                new[] { hitEnergy, hitAcid, hitFire, hitIce });

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[TurretVfxSetup] Hoàn tất cấu hình 22 texture, material Additive/Alpha, 12 prefab VFX pháo theo preview art và gắn vào DefenseRoot.prefab!");
        }

        // ============================================================ Materials & Textures

        private static Material EnsureMaterial(string name, string shaderName, string texturePath)
        {
            string path = $"{MaterialDir}/{name}.mat";
            var shader = Shader.Find(shaderName);
            if (!shader) shader = Shader.Find("Sprites/Default");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (!string.IsNullOrEmpty(texturePath))
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
                if (tex) mat.SetTexture("_MainTex", tex);
            }
            EditorUtility.SetDirty(mat);
            return mat;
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

        // ============================================================ Energy (0)

        private static GameObject CreateEnergyMuzzlePrefab(Material matAdd, Material matSpark)
        {
            var flashFrames = LoadSprites($"{VfxRoot}/pháo năng lượng/vfx_muzzle_flash.png");
            var glowFrames = LoadSprites($"{VfxRoot}/pháo năng lượng/vfx_soft_glow.png");

            var go = new GameObject("Muzzle_Energy");
            go.transform.localScale = Vector3.one * 0.78f;

            var sr = go.AddComponent<SpriteRenderer>();
            if (flashFrames.Length > 0) sr.sprite = flashFrames[0];
            sr.sharedMaterial = matAdd;
            sr.sortingOrder = 16;

            var vfx = go.AddComponent<TurretVfxSprite>();
            vfx.frames = flashFrames;
            vfx.loop = false;
            vfx.destroyOnFinish = true;
            vfx.singleFrameDuration = 0.095f;
            vfx.keepAliveTime = 0.28f;
            vfx.animateScale = true;
            vfx.startScale = 1.0f;
            vfx.endScale = 0.75f;
            vfx.fadeOut = true;
            vfx.fadeMode = TurretVfxSprite.FadeMode.Quadratic;
            vfx.randomScaleJitter = 0.1f;

            if (glowFrames.Length > 0)
            {
                AddChildSprite(go.transform, "Glow", glowFrames, matAdd, 15, new Color(0.75f, 1f, 1f, 0.9f),
                    1.0f, 0.10f, true, 0.55f, 0.95f, TurretVfxSprite.ScaleEasing.Linear, true, TurretVfxSprite.FadeMode.Linear);
            }

            // 6 tia lửa bắn hình nón dọc hướng nòng (+Y trong 2D)
            var ps = CreateParticleChild(go.transform, "Sparks", matSpark, 17, false);
            var main = ps.main;
            main.duration = 0.3f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.23f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.2f, 9.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.20f, 0.34f);
            main.startColor = Color.white;
            SetSingleBurst(ps, 6);
            Set2DConeShape(ps, 38f, 0.02f); // +-19 deg quanh +Y
            SetDrag(ps, 0.18f, 0.16f);
            SetSizeCurve(ps, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.4f)));
            SetAlphaFade(ps, 1f, 0f);
            ConfigureStretchedRenderer(ps, 0.045f, 1.35f);

            return SavePrefab(go, "Muzzle_Energy");
        }

        private static Projectile CreateEnergyBulletPrefab(Material matAdd, GameObject hitVfx)
        {
            var frames = LoadSprites($"{VfxRoot}/pháo năng lượng/vfx_energy_bullet.png");
            var glowFrames = LoadSprites($"{VfxRoot}/pháo năng lượng/vfx_soft_glow.png");

            var go = BuildBulletBase("Bullet_Energy", frames, matAdd, hitVfx, 20f, 0.62f);

            if (glowFrames.Length > 0)
            {
                var glow = new GameObject("CoreGlow");
                glow.transform.SetParent(go.transform, false);
                glow.transform.localScale = Vector3.one * 0.72f;
                var gsr = glow.AddComponent<SpriteRenderer>();
                gsr.sprite = glowFrames[0];
                gsr.sharedMaterial = matAdd;
                gsr.color = new Color(0.45f, 0.95f, 1f, 0.42f);
                gsr.sortingOrder = 14;
            }

            return SavePrefab(go, "Bullet_Energy").GetComponent<Projectile>();
        }

        private static GameObject CreateEnergyHitPrefab(Material matAdd, Material matSpark)
        {
            var burstFrames = LoadSprites($"{VfxRoot}/pháo năng lượng/vfx_hit_burst.png");
            var ringFrames = LoadSprites($"{VfxRoot}/pháo năng lượng/vfx_hit_ring.png");
            var glowFrames = LoadSprites($"{VfxRoot}/pháo năng lượng/vfx_soft_glow.png");

            var go = new GameObject("Hit_Energy");
            go.transform.localScale = Vector3.one * 0.88f;

            var sr = go.AddComponent<SpriteRenderer>();
            if (burstFrames.Length > 0) sr.sprite = burstFrames[0];
            sr.sharedMaterial = matAdd;
            sr.sortingOrder = 17;

            var vfx = go.AddComponent<TurretVfxSprite>();
            vfx.frames = burstFrames;
            vfx.loop = false;
            vfx.destroyOnFinish = true;
            vfx.singleFrameDuration = 0.16f;
            vfx.keepAliveTime = 0.38f;
            vfx.animateScale = true;
            vfx.startScale = 0.25f;
            vfx.endScale = 1.05f;
            vfx.scaleEasing = TurretVfxSprite.ScaleEasing.SqrtOut;
            vfx.fadeOut = true;
            vfx.fadeMode = TurretVfxSprite.FadeMode.FastLinear;
            vfx.randomRotation = true;

            if (ringFrames.Length > 0)
            {
                AddChildSprite(go.transform, "Ring", ringFrames, matAdd, 16, Color.white,
                    0.96f, 0.24f, true, 0.15f, 1.15f, TurretVfxSprite.ScaleEasing.EaseOut22, true, TurretVfxSprite.FadeMode.Linear);
            }

            if (glowFrames.Length > 0)
            {
                AddChildSprite(go.transform, "Glow", glowFrames, matAdd, 15, new Color(0.75f, 1f, 1f, 0.95f),
                    1.0f, 0.15f, true, 0.6f, 1.4f, TurretVfxSprite.ScaleEasing.Linear, true, TurretVfxSprite.FadeMode.Linear);
            }

            // 10 tia lửa văng 360 độ kéo giãn theo vận tốc
            var ps = CreateParticleChild(go.transform, "Sparks", matSpark, 18, false);
            var main = ps.main;
            main.duration = 0.4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.34f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.2f, 9.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
            main.startColor = Color.white;
            SetSingleBurst(ps, 10);
            Set2DCircleShape(ps, 0.05f);
            SetDrag(ps, 0.15f, 0.2f);
            SetSizeCurve(ps, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.4f)));
            SetAlphaFade(ps, 1f, 0f);
            ConfigureStretchedRenderer(ps, 0.04f, 1.35f);

            return SavePrefab(go, "Hit_Energy");
        }

        // ============================================================ Acid (1)

        private static GameObject CreateAcidMuzzlePrefab(Material matAdd, Material matFume)
        {
            var frames = LoadSprites($"{VfxRoot}/pháo axit/vfx_acid_muzzle_sheet_6f.png");

            var go = new GameObject("Muzzle_Acid");
            go.transform.localScale = Vector3.one * 0.85f;

            var sr = go.AddComponent<SpriteRenderer>();
            if (frames.Length > 0) sr.sprite = frames[0];
            sr.sharedMaterial = matAdd;
            sr.sortingOrder = 16;

            var vfx = go.AddComponent<TurretVfxSprite>();
            vfx.frames = frames;
            vfx.fps = 26f; // 6f / 0.23s
            vfx.loop = false;
            vfx.destroyOnFinish = true;
            vfx.keepAliveTime = 0.34f;
            vfx.randomFlipX = true;
            vfx.randomScaleJitter = 0.08f;

            // Khói độc bay ra theo nòng + nổi nhẹ lên
            var fume = CreateParticleChild(go.transform, "Fume", matFume, 14, false);
            var main = fume.main;
            main.duration = 0.35f;
            main.startLifetime = 0.28f;
            main.startSpeed = 1.15f;
            main.startSize = 0.55f;
            main.gravityModifier = -0.14f;
            main.startColor = new Color(1f, 1f, 1f, 0.42f);
            SetSingleBurst(fume, 1);
            Set2DConeShape(fume, 16f, 0.04f);
            SetSizeCurve(fume, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 1.55f)));
            SetAlphaFade(fume, 1f, 0f);

            return SavePrefab(go, "Muzzle_Acid");
        }

        private static Projectile CreateAcidBulletPrefab(Material matAdd, Material matDrop, GameObject hitVfx)
        {
            var frames = LoadSprites($"{VfxRoot}/pháo axit/vfx_acid_bullet_sheet_6f.png");
            var go = BuildBulletBase("Bullet_Acid", frames, matAdd, hitVfx, 16f, 0.72f);

            // Giọt axit nhỏ giọt dọc đường bay (mỗi ~0.036s)
            var drops = CreateParticleChild(go.transform, "AcidDropTrail", matDrop, 14, true);
            var main = drops.main;
            main.startLifetime = 0.24f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.20f, 0.34f);
            main.gravityModifier = 0.8f;
            main.startColor = Color.white;
            SetRateEmission(drops, 28f);
            Set2DCircleShape(drops, 0.14f);
            SetSizeCurve(drops, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.6f)));
            SetAlphaFade(drops, 1f, 0f);
            ConfigureStretchedRenderer(drops, 0.025f, 1.0f);

            return SavePrefab(go, "Bullet_Acid").GetComponent<Projectile>();
        }

        private static GameObject CreateAcidHitPrefab(Material matAdd, Material matFume, Material matDrop, Material matBubble)
        {
            var frames = LoadSprites($"{VfxRoot}/pháo axit/vfx_acid_splash_sheet_8f.png");

            var go = new GameObject("Hit_Acid");
            go.transform.localScale = Vector3.one * 0.95f;

            var sr = go.AddComponent<SpriteRenderer>();
            if (frames.Length > 0) sr.sprite = frames[0];
            sr.sharedMaterial = matAdd;
            sr.sortingOrder = 17;

            var vfx = go.AddComponent<TurretVfxSprite>();
            vfx.frames = frames;
            vfx.fps = 19f; // 8f / 0.42s
            vfx.loop = false;
            vfx.destroyOnFinish = true;
            vfx.keepAliveTime = 0.85f;
            vfx.randomFlipX = true;
            vfx.randomScaleJitter = 0.1f;

            // Khói độc trôi lên (alpha blend phía sau)
            var fumes = CreateParticleChild(go.transform, "Fumes", matFume, 14, false);
            var fm = fumes.main;
            fm.duration = 0.85f;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.80f);
            fm.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
            fm.startSize = 0.85f;
            fm.gravityModifier = -0.15f;
            fm.startColor = new Color(1f, 1f, 1f, 0.42f);
            SetSingleBurst(fumes, 3);
            Set2DCircleShape(fumes, 0.28f);
            SetVelocityOffset(fumes, 0f, 0.65f);
            SetSizeCurve(fumes, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.8f)));
            SetAlphaFade(fumes, 1f, 0f);

            // Giọt axit bắn tung 360 độ rồi rơi cong
            var drops = CreateParticleChild(go.transform, "Drops", matDrop, 18, false);
            var dm = drops.main;
            dm.duration = 0.65f;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(0.34f, 0.56f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 5.4f);
            dm.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.44f);
            dm.gravityModifier = 0.85f;
            dm.startColor = Color.white;
            SetSingleBurst(drops, 8);
            Set2DCircleShape(drops, 0.08f);
            SetVelocityOffset(drops, 0f, 1.0f);
            SetSizeCurve(drops, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.6f)));
            SetAlphaFade(drops, 1f, 0f);
            ConfigureStretchedRenderer(drops, 0.025f, 1.0f);

            // Bong bóng độc nổi lên & lắc lư hình sin
            var bubbles = CreateParticleChild(go.transform, "Bubbles", matBubble, 18, false);
            var bm = bubbles.main;
            bm.duration = 0.85f;
            bm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.80f);
            bm.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            bm.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
            bm.gravityModifier = -0.22f;
            bm.startColor = Color.white;
            SetSingleBurst(bubbles, 5);
            Set2DCircleShape(bubbles, 0.42f);
            SetVelocityOffset(bubbles, 0f, 1.25f);
            var noise = bubbles.noise;
            noise.enabled = true;
            noise.strengthX = 0.65f;
            noise.strengthY = 0.1f;
            noise.strengthZ = 0f;
            noise.frequency = 2.4f;
            SetSizeCurve(bubbles, new AnimationCurve(new Keyframe(0f, 0.65f), new Keyframe(0.55f, 1.2f), new Keyframe(1f, 0.65f)));
            SetAlphaFade(bubbles, 1f, 0f, 0.65f);

            return SavePrefab(go, "Hit_Acid");
        }

        // ============================================================ Fire (2)

        private static GameObject CreateFireMuzzlePrefab(Material matAdd, Material matEmber)
        {
            var frames = LoadSprites($"{VfxRoot}/pháo lửa/vfx_fire_muzzle_sheet_6f.png");
            var glowFrames = LoadSprites($"{VfxRoot}/pháo lửa/vfx_fire_glow_soft.png");

            var go = new GameObject("Muzzle_Fire");
            go.transform.localScale = Vector3.one * 0.85f;

            var sr = go.AddComponent<SpriteRenderer>();
            if (frames.Length > 0) sr.sprite = frames[0];
            sr.sharedMaterial = matAdd;
            sr.sortingOrder = 16;

            var vfx = go.AddComponent<TurretVfxSprite>();
            vfx.frames = frames;
            vfx.fps = 25f; // 6f / 0.24s
            vfx.loop = false;
            vfx.destroyOnFinish = true;
            vfx.keepAliveTime = 0.45f;
            vfx.randomFlipX = true;
            vfx.randomScaleJitter = 0.08f;

            if (glowFrames.Length > 0)
            {
                AddChildSprite(go.transform, "Glow", glowFrames, matAdd, 15, new Color(1f, 1f, 1f, 0.85f),
                    0.95f, 0.16f, true, 0.6f, 1.1f, TurretVfxSprite.ScaleEasing.Linear, true, TurretVfxSprite.FadeMode.Linear);
            }

            // 5 tàn lửa bắn hình nón dọc nòng rồi nổi lên theo luồng nhiệt
            var embers = CreateParticleChild(go.transform, "Embers", matEmber, 17, false);
            var em = embers.main;
            em.duration = 0.45f;
            em.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.40f);
            em.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.5f);
            em.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.30f);
            em.gravityModifier = -0.22f;
            em.startColor = Color.white;
            SetSingleBurst(embers, 5);
            Set2DConeShape(embers, 38f, 0.04f);
            SetDrag(embers, 0.25f, 0.12f);
            SetSizeCurve(embers, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.4f)));
            SetAlphaFade(embers, 1f, 0f);

            return SavePrefab(go, "Muzzle_Fire");
        }

        private static Projectile CreateFireBulletPrefab(Material matAdd, Material matEmber, GameObject hitVfx)
        {
            var frames = LoadSprites($"{VfxRoot}/pháo lửa/vfx_fire_bullet_sheet_6f.png");
            var go = BuildBulletBase("Bullet_Fire", frames, matAdd, hitVfx, 18f, 0.72f);

            // Vệt tàn lửa mềm bay nổi lên (mỗi ~0.03s)
            var embers = CreateParticleChild(go.transform, "EmberTrail", matEmber, 14, true);
            var em = embers.main;
            em.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
            em.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.05f);
            em.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.30f);
            em.gravityModifier = -0.25f;
            em.startColor = Color.white;
            SetRateEmission(embers, 33f);
            Set2DCircleShape(embers, 0.15f);
            SetDrag(embers, 0.25f, 0.10f);
            SetSizeCurve(embers, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.4f)));
            SetAlphaFade(embers, 1f, 0f);

            return SavePrefab(go, "Bullet_Fire").GetComponent<Projectile>();
        }

        private static GameObject CreateFireHitPrefab(Material matAdd, Material matEmber)
        {
            var frames = LoadSprites($"{VfxRoot}/pháo lửa/vfx_fire_ignite_sheet_8f.png");
            var glowFrames = LoadSprites($"{VfxRoot}/pháo lửa/vfx_fire_glow_soft.png");

            var go = new GameObject("Hit_Fire");
            go.transform.localScale = Vector3.one * 1.0f;

            var sr = go.AddComponent<SpriteRenderer>();
            if (frames.Length > 0) sr.sprite = frames[0];
            sr.sharedMaterial = matAdd;
            sr.sortingOrder = 17;

            var vfx = go.AddComponent<TurretVfxSprite>();
            vfx.frames = frames;
            vfx.fps = 19f; // 8f / 0.42s
            vfx.loop = false;
            vfx.destroyOnFinish = true;
            vfx.keepAliveTime = 0.75f;
            vfx.randomFlipX = true;
            vfx.randomScaleJitter = 0.1f;

            if (glowFrames.Length > 0)
            {
                AddChildSprite(go.transform, "Glow", glowFrames, matAdd, 15, new Color(1f, 1f, 1f, 0.85f),
                    1.05f, 0.34f, true, 0.75f, 1.45f, TurretVfxSprite.ScaleEasing.Linear, true, TurretVfxSprite.FadeMode.Linear);
            }

            // 11 tàn lửa mềm bung 360 độ rồi bay bốc lên cao theo luồng nhiệt
            var embers = CreateParticleChild(go.transform, "RisingEmbers", matEmber, 18, false);
            var em = embers.main;
            em.duration = 0.75f;
            em.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.70f);
            em.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 4.2f);
            em.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
            em.gravityModifier = -0.32f;
            em.startColor = Color.white;
            SetSingleBurst(embers, 11);
            Set2DCircleShape(embers, 0.20f);
            SetVelocityOffset(embers, 0f, 1.4f);
            SetDrag(embers, 0.35f, 0.10f);
            SetSizeCurve(embers, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.4f)));
            SetAlphaFade(embers, 1f, 0f);

            return SavePrefab(go, "Hit_Fire");
        }

        // ============================================================ Ice (3)

        private static GameObject CreateIceMuzzlePrefab(Material matAdd, Material matMist)
        {
            var frames = LoadSprites($"{VfxRoot}/pháo băng/vfx_ice_muzzle_sheet_6f.png");

            var go = new GameObject("Muzzle_Ice");
            go.transform.localScale = Vector3.one * 0.85f;

            var sr = go.AddComponent<SpriteRenderer>();
            if (frames.Length > 0) sr.sprite = frames[0];
            sr.sharedMaterial = matAdd;
            sr.sortingOrder = 16;

            var vfx = go.AddComponent<TurretVfxSprite>();
            vfx.frames = frames;
            vfx.fps = 27f; // 6f / 0.22s
            vfx.loop = false;
            vfx.destroyOnFinish = true;
            vfx.keepAliveTime = 0.32f;
            vfx.randomFlipX = true;
            vfx.randomScaleJitter = 0.08f;

            // Sương lạnh phóng ra theo nòng và chìm nhẹ xuống (khí lạnh nặng)
            var mist = CreateParticleChild(go.transform, "CryoMist", matMist, 14, false);
            var mm = mist.main;
            mm.duration = 0.32f;
            mm.startLifetime = 0.26f;
            mm.startSpeed = 1.35f;
            mm.startSize = 0.60f;
            mm.gravityModifier = 0.12f;
            mm.startColor = new Color(1f, 1f, 1f, 0.45f);
            SetSingleBurst(mist, 1);
            Set2DConeShape(mist, 16f, 0.04f);
            SetSizeCurve(mist, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 1.65f)));
            SetAlphaFade(mist, 1f, 0f);

            return SavePrefab(go, "Muzzle_Ice");
        }

        private static Projectile CreateIceBulletPrefab(Material matAdd, Material matMist, GameObject hitVfx)
        {
            var frames = LoadSprites($"{VfxRoot}/pháo băng/vfx_ice_bullet_sheet_6f.png");
            var go = BuildBulletBase("Bullet_Ice", frames, matAdd, hitVfx, 16f, 0.72f);

            // Vệt sương băng chìm nhẹ xuống dọc đường bay (mỗi ~0.032s)
            var mist = CreateParticleChild(go.transform, "FrostMistTrail", matMist, 14, true);
            var mm = mist.main;
            mm.startLifetime = 0.24f;
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.55f);
            mm.startSize = 0.36f;
            mm.gravityModifier = 0.14f;
            mm.startColor = new Color(1f, 1f, 1f, 0.45f);
            SetRateEmission(mist, 31f);
            Set2DCircleShape(mist, 0.10f);
            SetSizeCurve(mist, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.9f)));
            SetAlphaFade(mist, 1f, 0f);

            return SavePrefab(go, "Bullet_Ice").GetComponent<Projectile>();
        }

        private static GameObject CreateIceHitPrefab(Material matAdd, Material matMist, Material matShard)
        {
            var frames = LoadSprites($"{VfxRoot}/pháo băng/vfx_ice_shatter_sheet_8f.png");

            var go = new GameObject("Hit_Ice");
            go.transform.localScale = Vector3.one * 0.95f;

            var sr = go.AddComponent<SpriteRenderer>();
            if (frames.Length > 0) sr.sprite = frames[0];
            sr.sharedMaterial = matAdd;
            sr.sortingOrder = 17;

            var vfx = go.AddComponent<TurretVfxSprite>();
            vfx.frames = frames;
            vfx.fps = 21f; // 8f / 0.38s
            vfx.loop = false;
            vfx.destroyOnFinish = true;
            vfx.keepAliveTime = 0.75f;
            vfx.randomRotation = true;
            vfx.randomScaleJitter = 0.09f;

            // Sương băng nặng trôi chầm chậm xuống dưới (alpha blend phía sau)
            var mists = CreateParticleChild(go.transform, "FrostMists", matMist, 14, false);
            var mm = mists.main;
            mm.duration = 0.75f;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.70f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.0f);
            mm.startSize = 0.95f;
            mm.gravityModifier = 0.14f;
            mm.startColor = new Color(1f, 1f, 1f, 0.45f);
            SetSingleBurst(mists, 3);
            Set2DCircleShape(mists, 0.25f);
            SetVelocityOffset(mists, 0f, -0.45f);
            SetSizeCurve(mists, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.85f)));
            SetAlphaFade(mists, 1f, 0f);

            // 8 mảnh tinh thể băng văng 360 độ, xoay tít và rơi theo trọng lực
            var shards = CreateParticleChild(go.transform, "IceShards", matShard, 18, false);
            var sm = shards.main;
            sm.duration = 0.65f;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.57f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 5.8f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.48f);
            sm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            sm.gravityModifier = 0.68f;
            sm.startColor = Color.white;
            SetSingleBurst(shards, 8);
            Set2DCircleShape(shards, 0.08f);
            SetVelocityOffset(shards, 0f, 0.85f);
            var rot = shards.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-12.5f, 12.5f); // rad/s (~ +-720 deg/s)
            SetSizeCurve(shards, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.55f)));
            SetAlphaFade(shards, 1f, 0f);

            return SavePrefab(go, "Hit_Ice");
        }

        // ============================================================ Prefab & Particle Helpers

        private static GameObject BuildBulletBase(string name, Sprite[] frames, Material matAdd, GameObject hitVfx, float fps, float scale)
        {
            var go = new GameObject(name);
            go.transform.localScale = Vector3.one * scale;

            var sr = go.AddComponent<SpriteRenderer>();
            if (frames.Length > 0) sr.sprite = frames[0];
            sr.sharedMaterial = matAdd;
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
            proj.useDefaultTrail = false;

            return go;
        }

        private static void AddChildSprite(Transform parent, string name, Sprite[] frames, Material mat, int sortingOrder,
            Color color, float localScale, float duration, bool animateScale, float startScale, float endScale,
            TurretVfxSprite.ScaleEasing easing, bool fadeOut, TurretVfxSprite.FadeMode fadeMode)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            child.transform.localScale = Vector3.one * localScale;

            var sr = child.AddComponent<SpriteRenderer>();
            if (frames.Length > 0) sr.sprite = frames[0];
            sr.sharedMaterial = mat;
            sr.color = color;
            sr.sortingOrder = sortingOrder;

            var vfx = child.AddComponent<TurretVfxSprite>();
            vfx.frames = frames;
            vfx.loop = false;
            vfx.destroyOnFinish = false;
            vfx.singleFrameDuration = duration;
            vfx.animateScale = animateScale;
            vfx.startScale = startScale;
            vfx.endScale = endScale;
            vfx.scaleEasing = easing;
            vfx.fadeOut = fadeOut;
            vfx.fadeMode = fadeMode;
        }

        private static ParticleSystem CreateParticleChild(Transform parent, string name, Material mat, int sortingOrder, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = loop;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 128;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.sortingOrder = sortingOrder;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;

            return ps;
        }

        private static void SetSingleBurst(ParticleSystem ps, short count)
        {
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
        }

        private static void SetRateEmission(ParticleSystem ps, float ratePerSecond)
        {
            var emission = ps.emission;
            emission.rateOverTime = ratePerSecond;
            emission.SetBursts(Array.Empty<ParticleSystem.Burst>());
        }

        private static void Set2DCircleShape(ParticleSystem ps, float radius)
        {
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.arc = 360f;
            shape.rotation = Vector3.zero;
        }

        /// <summary>Phát hình quạt phẳng trong mặt phẳng 2D XY hướng dọc theo +Y (góc 90 độ).</summary>
        private static void Set2DConeShape(ParticleSystem ps, float arcDeg, float radius)
        {
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.arc = arcDeg;
            shape.rotation = new Vector3(0f, 0f, 90f - arcDeg * 0.5f);
        }

        private static void SetVelocityOffset(ParticleSystem ps, float vx, float vy)
        {
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(vx);
            vel.y = new ParticleSystem.MinMaxCurve(vy);
            vel.z = new ParticleSystem.MinMaxCurve(0f);
        }

        private static void SetDrag(ParticleSystem ps, float limit, float dampen)
        {
            var lv = ps.limitVelocityOverLifetime;
            lv.enabled = true;
            lv.limit = limit;
            lv.dampen = dampen;
        }

        private static void SetSizeCurve(ParticleSystem ps, AnimationCurve curve)
        {
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, curve);
        }

        private static void SetAlphaFade(ParticleSystem ps, float startAlpha, float endAlpha, float midTime = -1f)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            var colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) };
            GradientAlphaKey[] alphaKeys = midTime > 0f
                ? new[] { new GradientAlphaKey(startAlpha, 0f), new GradientAlphaKey(startAlpha * 0.85f, midTime), new GradientAlphaKey(endAlpha, 1f) }
                : new[] { new GradientAlphaKey(startAlpha, 0f), new GradientAlphaKey(endAlpha, 1f) };
            grad.SetKeys(colorKeys, alphaKeys);
            col.color = grad;
        }

        private static void ConfigureStretchedRenderer(ParticleSystem ps, float velocityScale, float lengthScale)
        {
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = velocityScale;
            renderer.lengthScale = lengthScale;
        }

        private static GameObject SavePrefab(GameObject go, string name)
        {
            string savePath = $"{PrefabDir}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, savePath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        // ============================================================ Wire into DefenseRoot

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

                ConfigureCannon(turret);

                string[] labels = { "Pháo Năng Lượng (0)", "Pháo Axit (1)", "Pháo Lửa (2)", "Pháo Băng (3)" };
                float[] durations = { 0.095f, 0.23f, 0.24f, 0.22f };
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
