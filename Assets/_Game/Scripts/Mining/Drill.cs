using System;
using UnityEngine;
using UnityEngine.Tilemaps;
using Underlab.Art;
using Underlab.Player;

namespace Underlab.Mining
{
    /// <summary>
    /// Khoan: giữ phím hướng vào 1 ô đất để phá nó.
    ///   A/D đẩy vào tường để khoan ngang, S/↓ để khoan xuống, W/↑ hoặc Space khi bay sát trần để khoan lên.
    /// Hiện vết nứt (tile_crack) theo HP còn lại, vỡ => fx_block_break + rơi quặng (OrePickup).
    /// Nâng cấp drill (A07): chỉnh DamageMultiplier.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    [DefaultExecutionOrder(18)]
    public class Drill : MonoBehaviour
    {
        internal const string DrillUpAnimation = "char_player_drill_up";

        [SerializeField] private DrillConfig config;
        [SerializeField] private TerrainGenerator terrain;
        [Tooltip("SpriteRenderer + ArtSprite (tile_crack) đặt lên ô đang khoan")]
        [SerializeField] private ArtSprite crackOverlay;

        [Tooltip("Dùng mảnh đá có mặt cắt theo màu hang thay cho tia lửa và bụi cam.")]
        [SerializeField] private bool facetedDebris;
        public bool FacetedDebris => facetedDebris;

        public float DamageMultiplier { get; set; } = 1f;
        /// <summary>Cấp mũi khoan (MiningUpgrades đặt) — so với TerrainCell.requiredDrillLevel.</summary>
        public int Level { get; set; }
        public bool IsDrilling { get; private set; }
        /// <summary>Đang giữ dáng khoan xuống trong khoảng rơi ngắn qua 1 ô vừa phá để đào liên tục.</summary>
        public bool IsHoldingDownDrillPose { get; private set; }
        /// <summary>Đang khoan vào đá vượt cấp mũi khoan (không gây sát thương).</summary>
        public bool IsBlocked { get; private set; }
        /// <summary>Vật liệu đang khoan (âm thanh dùng).</summary>
        public RockMaterial TargetMaterial { get; private set; }
        public Vector3Int TargetCell { get; private set; }

        /// <summary>Phát khi khoan vỡ 1 ô (cell, dữ liệu ô trước khi vỡ).</summary>
        public event Action<Vector3Int, TerrainCell> OnCellBroken;

        private PlayerController player;
        private Collider2D playerCollider;
        private SpriteRenderer playerVisual;
        private Animator playerAnimator;
        private TerrainCell sparkData;
        private Vector3 drillDirection;
        private readonly RaycastHit2D[] floorHits = new RaycastHit2D[4];
        private readonly RaycastHit2D[] drillHits = new RaycastHit2D[8];
        private ContactFilter2D floorFilter;
        private Collider2D tileCollider;
        private bool drillingUp;
        private Vector3Int? ceilingCell;
        private float downDrillHoldUntil;
        private float downDrillBrokeAt = float.NegativeInfinity;
        private const float DownDrillGraceDuration = 0.42f;
        private const float DownDrillBreakBuffer = 0.06f;
        private const float DownDrillMaxDropDistance = 1.45f;
        internal Vector3 CeilingContact { get; set; }

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            playerCollider = GetComponent<Collider2D>();
            playerVisual = player.VisualRenderer;
            playerAnimator = GetComponent<Animator>();
            floorFilter = new ContactFilter2D { useTriggers = false };
            floorFilter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));
            floorFilter.SetNormalAngle(60f, 120f);
            if (terrain == null) terrain = FindFirstObjectByType<TerrainGenerator>();
            if (terrain && terrain.Tilemap.TryGetComponent<TilemapCollider2D>(out var mapCollider))
                tileCollider = mapCollider.composite ? (Collider2D)mapCollider.composite : mapCollider;
            ShowCrack(false);
        }

        private void OnDisable()
        {
            ShowCrack(false);
            IsBlocked = false;
            drillingUp = false;
            ceilingCell = null;
            downDrillHoldUntil = 0f;
            downDrillBrokeAt = float.NegativeInfinity;
            SetDrilling(false, null);
        }

        private void Update()
        {
            if (Time.timeScale == 0f) return;
            TerrainCell data = default;
            bool drilling = TryPickTarget(out var cell, out var animationId) && terrain.TryGetCell(cell, out data) && data.IsBreakable;
            drillingUp = drilling && animationId == DrillUpAnimation;
            drillDirection = drillingUp ? Vector3.up :
                animationId == "char_player_drill_down" ? Vector3.down : Vector3.right * player.Facing;
            if (drillingUp)
            {
                ceilingCell = cell;
                Vector3 bottom = terrain.Tilemap.CellToWorld(cell);
                CeilingContact = new Vector3(playerCollider.bounds.center.x, bottom.y, transform.position.z);
            }

            IsBlocked = drilling && data.requiredDrillLevel > Level;
            if (drilling)
            {
                sparkData = data;
                if (cell != TargetCell) TargetCell = cell;
                TargetMaterial = RockArt.MaterialOf(data);
            }

            bool brokeDown = false;
            if (IsBlocked)
            {
                ShowCrack(false);
                ShowDeniedText(data.requiredDrillLevel);
            }
            else if (drilling)
            {
                bool broke = terrain.Damage(cell, config.damagePerSecond * DamageMultiplier * Time.deltaTime);
                if (broke)
                {
                    brokeDown = animationId == "char_player_drill_down";
                    Break(cell, data);
                    if (drillingUp) drilling = drillingUp = false;
                }
                else UpdateCrack(cell);
            }
            else ShowCrack(false);

            // Khi vừa đào vỡ ô bên dưới, mở cửa sổ ngắn giữ dáng DigDown để rơi qua khoảng trống 1 ô mà không nháy sang Fall.
            if (drilling && animationId == "char_player_drill_down")
            {
                if (brokeDown)
                {
                    downDrillBrokeAt = Time.time;
                    downDrillHoldUntil = Time.time + DownDrillGraceDuration;
                }
            }
            else if (drilling)
            {
                downDrillHoldUntil = 0f;
            }

            SetDrilling(drilling, animationId);
        }

        internal bool TryGetCeilingFace(out Vector3 bottomLeft, out float right)
        {
            bottomLeft = default;
            right = 0f;
            if (!ceilingCell.HasValue || !terrain.IsSolid(ceilingCell.Value)) return false;

            var cell = ceilingCell.Value;
            bottomLeft = terrain.Tilemap.CellToWorld(cell);
            right = terrain.Tilemap.CellToWorld(cell + Vector3Int.right).x;
            return true;
        }

        internal float FindFloorBelow(float distance)
        {
            int count = playerCollider.Cast(Vector2.down, floorFilter, floorHits, distance);
            float floor = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
                floor = Mathf.Max(floor, floorHits[i].point.y);
            return floor;
        }

        private void LateUpdate()
        {
            // Đọc frame đã được Animator cập nhật và đã căn đầu khoan lên trần.
            if (!IsDrilling || Time.timeScale == 0f) return;
            Vector3 contact = drillingUp ? CeilingContact : DrillContact(TargetCell, drillDirection);
            if (IsBlocked) DeniedSparkTick(contact, drillDirection);
            else SparkTick(contact, drillDirection, sparkData);
        }

        /// <summary>Chọn ô mục tiêu theo phím hướng đang giữ. False nếu không khoan.</summary>
        private bool TryPickTarget(out Vector3Int cell, out string animationId)
        {
            cell = default;
            animationId = "char_player_drill";
            if (terrain == null) return false;

            var input = player.MoveInput;
            float t = config.inputThreshold;
            if (input.y < -t && player.IsGrounded)
            {
                animationId = "char_player_drill_down";
                return TryTouchTile(Vector2.down, out cell);
            }
            if (player.WantsUpwardDrill && config.allowDrillUp && TryTouchTile(Vector2.up, out cell))
            {
                if (terrain.TryGetCell(cell, out var ceiling) && ceiling.IsBreakable)
                {
                    animationId = DrillUpAnimation;
                    return true;
                }
            }
            if (Mathf.Abs(input.x) > t)
                return TryTouchTile(Vector2.right * Mathf.Sign(input.x), out cell);
            return false;
        }

        private bool TryTouchTile(Vector2 direction, out Vector3Int cell)
        {
            cell = default;
            if (!tileCollider) return false;

            var filter = floorFilter;
            filter.useNormalAngle = false;
            int count = playerCollider.Cast(direction, filter, drillHits, .1f);
            for (int i = 0; i < count; i++)
            {
                var hit = drillHits[i];
                if (Vector2.Dot(hit.normal, -direction) < .7f) continue;
                if (hit.collider != tileCollider) return false;

                Vector2 point = hit.point - hit.normal * .025f;
                cell = terrain.WorldToCell(point);
                if (terrain.IsSolid(cell)) return true;
                // Contact trên đường nối hai ô có thể làm WorldToCell chọn bên đã rỗng.
                Vector2 tangent = new Vector2(-direction.y, direction.x) * .01f;
                cell = terrain.WorldToCell(point + tangent);
                if (terrain.IsSolid(cell)) return true;
                cell = terrain.WorldToCell(point - tangent);
                if (terrain.IsSolid(cell)) return true;
            }
            return false;
        }

        private float nextSpark;

        private Vector3 DrillContact(Vector3Int cell, Vector3 dir)
        {
            var min = terrain.Tilemap.CellToWorld(cell);
            var max = terrain.Tilemap.CellToWorld(cell + new Vector3Int(1, 1, 0));
            var body = playerCollider.bounds.center;
            const float horizontalSparkLift = 0.1f;
            if (dir.y < 0f)
                return new Vector3(Mathf.Clamp(body.x, min.x, max.x), max.y, transform.position.z);

            float tipX = TryGetHorizontalTip(dir.x, out float visualTip) ? visualTip : dir.x > 0f ? min.x : max.x;
            return new Vector3(tipX, Mathf.Clamp(body.y + horizontalSparkLift, min.y, max.y), transform.position.z);
        }

        internal float HorizontalVisualRetreat()
        {
            float direction = drillDirection.x;
            if (!IsDrilling || direction == 0f || !terrain.IsSolid(TargetCell) ||
                !TryGetHorizontalTip(direction, out float tipX)) return 0f;

            var faceCell = direction > 0f ? TargetCell : TargetCell + Vector3Int.right;
            float faceX = terrain.Tilemap.CellToWorld(faceCell).x;
            float penetration = Mathf.Max(0f, (tipX - faceX) * direction);
            return -direction * penetration;
        }

        private bool TryGetHorizontalTip(float direction, out float tipX)
        {
            tipX = 0f;
            if (!playerVisual || !playerVisual.sprite || !playerAnimator || !playerAnimator.isInitialized)
                return false;

            var pose = playerAnimator.GetCurrentAnimatorStateInfo(0);
            if (!pose.IsName("Dig") && !pose.IsName("DigFly")) return false;

            var bounds = playerVisual.bounds;
            tipX = direction > 0f ? bounds.max.x : bounds.min.x;
            return true;
        }

        private void SparkTick(Vector3 contact, Vector3 dir, TerrainCell data)
        {
            if (Time.time < nextSpark) return;
            nextSpark = Time.time + 0.18f;
            if (facetedDebris)
            {
                Fx.CutRock(contact, dir, RockTint(data));
                return;
            }
            SpawnDirectionalSpark(RockArt.MiningSpark(data), contact, dir, 0.8f);
            Fx.DrillSpark(contact, dir, DirtColor(data));
        }

        private static void SpawnDirectionalSpark(string id, Vector3 contact, Vector3 dir, float scale)
        {
            // Hai sprite tia lửa có trục gốc chéo lên phải. Hạt băng bung quanh tâm.
            bool radial = id == "VFX_Ice_MiningParticles";
            float authoredAngle = radial ? 0f : 45f;
            float angle = Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg - authoredAngle;
            var effect = ArtFx.Spawn(id, contact, 21, scale, rotationZ: angle);
            if (!effect || radial) return;

            // Đặt gốc chùm tia ở điểm chạm thay vì đặt tâm sprite ở đó.
            var bounds = effect.GetComponent<SpriteRenderer>().sprite.bounds;
            var origin = new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, .22f),
                Mathf.Lerp(bounds.min.y, bounds.max.y, .22f));
            effect.transform.position -= effect.transform.TransformVector(origin);
        }

        private float nextDenied, nextDeniedText;

        private void ShowDeniedText(int required)
        {
            if (Time.time >= nextDeniedText)
            {
                nextDeniedText = Time.time + config.deniedTextInterval;
                FloatingText.Spawn($"Đá quá cứng! Cần KHOAN cấp {required}", transform.position + Vector3.up * 1.4f,
                    new Color(1f, 0.55f, 0.3f), duration: 1.4f, size: 0.8f);
            }
        }

        private void DeniedSparkTick(Vector3 contact, Vector3 direction)
        {
            if (Time.time < nextDenied) return;
            nextDenied = Time.time + config.deniedSparkInterval;
            SpawnDirectionalSpark(RockArt.Denied, contact, direction, 1f);
        }

        /// <summary>Màu bụi/mảnh vụn theo tầng đất (khớp tông tile).</summary>
        // Các tầng dùng cùng bộ viền hang #3C2434 và #4A2F40. Nâng sáng mặt vỡ để thấy trên nền tối.
        private static Color RockTint(TerrainCell cell)
        {
            if (cell.kind == TileKind.Ore && cell.ore == Underlab.Core.ResourceType.Ice)
                return new Color32(136, 211, 238, 255);
            if (cell.hardRock) return new Color32(103, 123, 147, 255);
            return new Color32(113, 72, 96, 255);
        }

        private static Color DirtColor(TerrainCell data) => data.kind switch
        {
            TileKind.Surface => new Color(0.62f, 0.45f, 0.36f),
            TileKind.Layer1  => new Color(0.55f, 0.4f, 0.32f),
            TileKind.Layer2  => new Color(0.42f, 0.33f, 0.36f),
            TileKind.Layer3  => new Color(0.4f, 0.26f, 0.3f),
            _                => new Color(0.45f, 0.38f, 0.36f),
        };

        private static Color OreColor(Underlab.Core.ResourceType ore) => ore switch
        {
            Underlab.Core.ResourceType.Iron      => new Color(1f, 0.62f, 0.4f),
            Underlab.Core.ResourceType.Sulfur    => new Color(1f, 0.92f, 0.3f),
            Underlab.Core.ResourceType.Magnesium => new Color(0.92f, 0.95f, 1f),
            _                                    => new Color(0.95f, 0.5f, 0.9f),
        };

        private void Break(Vector3Int cell, TerrainCell data)
        {
            ShowCrack(false);
            var center = terrain.CellCenter(cell);
            if (facetedDebris)
            {
                Color? mineral = data.kind == TileKind.Ore ? data.ore switch
                {
                    Underlab.Core.ResourceType.Ice => RockTint(data),
                    Underlab.Core.ResourceType.Gold => new Color32(242, 196, 87, 255),
                    Underlab.Core.ResourceType.Iron => new Color32(173, 99, 100, 255),
                    _ => OreColor(data.ore)
                } : null;
                Fx.ShatterRock(center, RockTint(data), mineral);
            }
            else
            {
                ArtFx.Spawn(RockArt.Break(RockArt.MaterialOf(data)), center, 20);
                Fx.BlockBreak(center, DirtColor(data), data.kind == TileKind.Ore, OreColor(data.ore));
            }

            if (data.kind == TileKind.Ore)
                OrePickup.Spawn(data.ore, data.oreAmount, center, playerCollider, config.dropPopSpeed, config.dropPickupDelay);

            OnCellBroken?.Invoke(cell, data);
        }

        private void UpdateCrack(Vector3Int cell)
        {
            if (crackOverlay == null) return;
            ShowCrack(true);
            string crackId = RockArt.Crack(TargetMaterial);
            if (crackOverlay.CurrentId != crackId) crackOverlay.Play(crackId);
            crackOverlay.transform.position = terrain.CellCenter(cell);
            int frames = Mathf.Max(1, crackOverlay.FrameCount);
            float damaged = 1f - terrain.HpRatio(cell);
            crackOverlay.SetFrame(Mathf.Min(frames - 1, Mathf.FloorToInt(damaged * frames)));
        }

        private void ShowCrack(bool show)
        {
            if (crackOverlay != null && crackOverlay.gameObject.activeSelf != show)
                crackOverlay.gameObject.SetActive(show);
        }

        private bool ShouldHoldDownwardDrillPose()
        {
            if (Time.time > downDrillHoldUntil || !player || player.IsFlying) return false;
            if (player.MoveInput.y >= -config.inputThreshold) return false;
            if (player.Body && player.Body.linearVelocity.y > 0.05f) return false;

            // Đệm vài frame ngay sau khi vỡ gạch trước khi collider Tilemap và IsGrounded kịp cập nhật.
            if (Time.time - downDrillBrokeAt <= DownDrillBreakBuffer) return true;

            // Chỉ giữ dáng khoan khi vẫn đang lơ lửng và phía dưới có sàn kế tiếp (tránh giữ dáng khoan khi rơi vào hang sâu).
            return !player.IsGrounded && FindFloorBelow(DownDrillMaxDropDistance) > float.NegativeInfinity;
        }

        private void SetDrilling(bool drilling, string animationId)
        {
            IsDrilling = drilling;
            bool holdDown = !drilling && ShouldHoldDownwardDrillPose();
            if (!drilling && !holdDown) downDrillHoldUntil = 0f;
            IsHoldingDownDrillPose = holdDown;

            bool animDrilling = drilling || holdDown;
            int direction = holdDown ? -1
                : animationId == DrillUpAnimation ? 1
                : animationId == "char_player_drill_down" ? -1 : 0;
            if (player) player.SetDrilling(animDrilling, direction);
        }
    }
}
