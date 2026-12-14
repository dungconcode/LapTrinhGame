using System.Collections.Generic;
using UnityEngine;
using Underlab.Art;
using Underlab.Core;

namespace Underlab.Mining
{
    /// <summary>
    /// Cục quặng rơi ra khi phá ô quặng. Có vật lý (rơi, lăn), không va chạm với player.
    /// Carrier (A04) sẽ nhặt: kiểm tra CanPickup rồi gọi Collect().
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public class OrePickup : MonoBehaviour
    {
        public ResourceType Type { get; private set; }
        public int Amount { get; private set; } = 1;
        public bool CanPickup => Time.time >= pickupAt && !collected && waitLeave == null;

        private float pickupAt;
        private bool collected;
        private Collider2D col;

        // Mọi cục quặng đang có trong map — để áp lại "bỏ va chạm với player".
        private static readonly HashSet<OrePickup> All = new HashSet<OrePickup>();

        /// <summary>
        /// Bỏ va chạm giữa mọi cục quặng và collider này.
        /// Phải gọi lại mỗi khi player được bật lại: Unity tự xoá IgnoreCollision khi collider bị tắt
        /// (vd lên/xuống pháo của Dev B tắt/bật Player).
        /// </summary>
        public static void IgnoreAll(Collider2D other)
        {
            if (other == null) return;
            foreach (var ore in All)
                if (ore != null && ore.col != null) Physics2D.IgnoreCollision(ore.col, other, true);
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);
        private Transform waitLeave;   // quặng do player tự vứt: chờ player đi xa rồi mới cho nhặt lại
        private float leaveDistance;

        /// <summary>Không cho nhặt lại cho tới khi 'who' đi xa hơn 'distance'.</summary>
        public void BlockUntilLeave(Transform who, float distance)
        {
            waitLeave = who;
            leaveDistance = distance;
        }

        private void Update()
        {
            if (waitLeave != null && Vector2.Distance(waitLeave.position, transform.position) > leaveDistance)
                waitLeave = null;
        }

        internal static Underlab.Game.GameSaveData.Drop[] Capture(UnityEngine.SceneManagement.Scene scene)
        {
            var drops = new List<Underlab.Game.GameSaveData.Drop>();
            foreach (var ore in All)
            {
                if (!ore || ore.collected || ore.gameObject.scene != scene) continue;
                drops.Add(new Underlab.Game.GameSaveData.Drop
                {
                    position = ore.transform.position,
                    velocity = ore.GetComponent<Rigidbody2D>().linearVelocity,
                    resource = ore.Type,
                    amount = ore.Amount,
                    pickupDelay = Mathf.Max(0f, ore.pickupAt - Time.time),
                    leaveDistance = ore.waitLeave ? ore.leaveDistance : 0f
                });
            }
            return drops.ToArray();
        }

        internal static void Restore(Underlab.Game.GameSaveData.Drop drop, Collider2D player)
        {
            var ore = Spawn(drop.resource, drop.amount, drop.position, player, 0f, drop.pickupDelay);
            var body = ore.GetComponent<Rigidbody2D>();
            body.linearVelocity = drop.velocity;
            body.angularVelocity = 0f;
            if (player && drop.leaveDistance > 0f)
                ore.BlockUntilLeave(player.transform, drop.leaveDistance);
        }

        public static string ItemArtId(ResourceType t)
        {
            switch (t)
            {
                case ResourceType.Iron: return "item_ore_iron";
                case ResourceType.Sulfur: return "item_ore_sulfur";
                case ResourceType.Magnesium: return "item_ore_mg";
                case ResourceType.KCl: return "item_ore_kcl";
                case ResourceType.Ice: return RockArt.Or("Resource_Ice_Pickup", "item_ore_kcl");
                case ResourceType.Gold: return RockArt.Or("Gold_ore", "item_ore_sulfur");
                default: return "item_ore_iron";
            }
        }

        public static OrePickup Spawn(ResourceType type, int amount, Vector3 position, Collider2D ignore,
                                      float popSpeed = 2.5f, float pickupDelay = 0.25f)
        {
            var go = new GameObject($"Ore_{type}");
            go.transform.position = position;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 8;
            var art = go.AddComponent<ArtSprite>();
            art.Play(ItemArtId(type));
            if (type == ResourceType.Gold) go.transform.localScale = Vector3.one * 0.55f;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 2f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.2f;
            if (ignore != null) Physics2D.IgnoreCollision(col, ignore);

            var p = go.AddComponent<OrePickup>();
            p.col = col;
            p.Type = type;
            p.Amount = Mathf.Max(1, amount);
            p.pickupAt = Time.time + pickupDelay;

            rb.linearVelocity = new Vector2(Random.Range(-0.6f, 0.6f), 1f) * popSpeed;
            rb.angularVelocity = Random.Range(-180f, 180f);
            return p;
        }

        /// <summary>Gọi khi được nhặt. Trả về false nếu đã bị nhặt rồi.</summary>
        public bool Collect() => Collect(Amount);

        public bool Collect(int amount)
        {
            if (collected || amount <= 0) return false;
            if (amount < Amount)
            {
                Amount -= amount;
                return true;
            }
            collected = true;
            Destroy(gameObject);
            return true;
        }
    }
}
