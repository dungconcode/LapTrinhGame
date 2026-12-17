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
        private Transform icon;
        private float pullTime = float.NegativeInfinity;
        private float pullScale;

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
            if (collected) return;

            // Nếu túi đầy hoặc người chơi chạy ra xa, trả icon về kích thước ban đầu.
            float target = pullTime == Time.fixedTime ? pullScale : 1f;
            icon.localScale = Vector3.one * Mathf.MoveTowards(icon.localScale.x, target, Time.deltaTime * 6f);
        }

        internal void Pull(Vector2 toPlayer, CarrierConfig config)
        {
            pullTime = Time.fixedTime;
            pullScale = Mathf.Clamp01(toPlayer.magnitude / config.magnetRadius);
            col.attachedRigidbody.linearVelocity = toPlayer.normalized * config.magnetSpeed;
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
                case ResourceType.Iron: return "icon Iron";
                case ResourceType.Sulfur: return "icon s";
                case ResourceType.Magnesium: return "icon Mg";
                case ResourceType.KCl: return "icon kcl";
                case ResourceType.Ice: return RockArt.Or("Resource_Ice_Pickup", "item_ore_kcl");
                case ResourceType.Gold: return "icon_Gold";
                default: return "item_ore_iron";
            }
        }

        public static OrePickup Spawn(ResourceType type, int amount, Vector3 position, Collider2D ignore,
                                      float popSpeed = 2.5f, float pickupDelay = 0.25f)
        {
            var go = new GameObject($"Ore_{type}");
            go.transform.position = position;

            // Chỉ thu nhỏ hình, không thay đổi vùng va chạm và phạm vi hút.
            var visual = new GameObject("Icon");
            visual.transform.SetParent(go.transform, false);
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 8;
            var art = visual.AddComponent<ArtSprite>();
            art.Play(ItemArtId(type));

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 2f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = type == ResourceType.Gold ? 0.2f * 0.55f : 0.2f;
            if (ignore != null) Physics2D.IgnoreCollision(col, ignore);

            var p = go.AddComponent<OrePickup>();
            p.icon = visual.transform;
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

        public bool Collect(int amount, Transform receiver = null)
        {
            if (collected || amount <= 0) return false;
            if (amount < Amount)
            {
                Amount -= amount;
                return true;
            }
            collected = true;
            if (receiver) StartCoroutine(FinishPickup(receiver));
            else Destroy(gameObject);
            return true;
        }

        private System.Collections.IEnumerator FinishPickup(Transform receiver)
        {
            // Đã cộng vào túi. Cho hình bay nốt đến người kể cả khi quặng rơi ngay sát chân.
            col.attachedRigidbody.simulated = false;
            Vector3 start = icon.position;
            Vector3 scale = icon.localScale;
            const float duration = .12f;
            for (float t = 0f; receiver && t < 1f; t += Time.deltaTime / duration)
            {
                icon.position = Vector3.Lerp(start, receiver.position + Vector3.up * .4f, t);
                icon.localScale = scale * (1f - t);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
