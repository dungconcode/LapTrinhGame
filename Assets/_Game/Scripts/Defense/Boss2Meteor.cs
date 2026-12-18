using Underlab.Art;
using UnityEngine;

namespace Underlab.Defense
{
    public sealed class Boss2Meteor : MonoBehaviour
    {
        [SerializeField] private Boss2ProjectileVfxRefs visual;
        private Boss2Config settings;
        private BaseHealth target;
        private int remaining, damage;
        private Vector3 destination;
        private GameObject warning;
        private float launchAt;
        public bool Flying { get; private set; }
        public bool Finished { get; private set; }
        public float ResolvedAt { get; private set; }

        internal float WarningRadius
        {
            get
            {
                var warn = visual.warnPrefab;
                if (!warn || !warn.TryGetComponent<SpriteRenderer>(out var sr) || !sr.sprite) return 0;
                var size = Vector2.Scale(sr.sprite.rect.size, warn.transform.localScale);
                return Mathf.Max(size.x, size.y) * .5f / sr.sprite.pixelsPerUnit;
            }
        }

        internal void Begin(Boss2Config config, BaseHealth home, int impactDamage)
        {
            settings = config;
            target = home;
            damage = impactDamage;
            remaining = settings.meteor.total;
            destination = home.transform.position;
            var dome = home.GetComponent<DomeVisual>();
            if (dome) destination = dome.transform.TransformPoint(DomeVisual.ArcCenter);
            else destination += Vector3.up;
            var direction = destination - transform.position;
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            var circle = visual.GetComponent<CircleCollider2D>();
            if (circle) circle.radius = settings.meteorRadius;
            visual.gameObject.SetActive(false);
            if (visual.warnPrefab) warning = Instantiate(visual.warnPrefab, transform.position, Quaternion.identity);
            launchAt = Time.time + settings.warnSeconds;
        }

        private void Update()
        {
            if (Finished || !settings || Time.time < launchAt) return;
            if (!target || target.Current <= 0) { Cancel(); return; }
            if (!Flying)
            {
                if (warning) Destroy(warning);
                Flying = true;
                visual.gameObject.SetActive(true);
            }
            var from = transform.position;
            var next = Vector3.MoveTowards(from, destination, settings.meteorSpeed * Time.deltaTime);
            // Quét tới mép trước cầu lửa, không để tâm cầu xuyên qua kính.
            var tip = Vector3.MoveTowards(next, destination, settings.meteorRadius);
            if (target.TryTraceHit(from, tip, out var contact) || next == destination)
            {
                if (next == destination) contact = destination;
                Finish();
                Spawn(visual.impactPrefab, contact);
                Fx.Shake(settings.impactShake, settings.impactSeconds);
                target.DamageAtGlass(damage, contact);
            }
            else transform.position = next;
        }

        internal static bool TraceCircle(Vector2 from, Vector2 to, Vector2 center, float radius, out float fraction)
        {
            Vector2 d = to - from, offset = from - center;
            fraction = 0;
            float c = offset.sqrMagnitude - radius * radius;
            if (c <= 0) return true;
            float a = d.sqrMagnitude, b = Vector2.Dot(offset, d);
            float disc = b * b - a * c;
            if (b >= 0 || disc < 0 || a <= 0) return false;
            fraction = (-b - Mathf.Sqrt(disc)) / a;
            return fraction <= 1;
        }

        internal bool Trace(Vector3 from, Vector3 to, out float fraction)
        {
            fraction = 0;
            return Flying && TraceCircle(from, to, transform.position, settings.meteorRadius, out fraction);
        }

        internal void Hit(int ammo, Vector3 contact)
        {
            if (!Flying) return;
            Spawn(visual.hitPrefab, contact);
            remaining -= settings.meteor.Cost(ammo);
            if (remaining > 0) return;
            Spawn(visual.shatterPrefab, transform.position);
            Finish();
        }

        private static void Spawn(GameObject effect, Vector3 point)
        {
            if (effect) Instantiate(effect, point, Quaternion.identity);
        }

        private void Finish()
        {
            Flying = false;
            Finished = true;
            ResolvedAt = Time.time;
            gameObject.SetActive(false);
        }

        internal void Cancel()
        {
            if (warning) Destroy(warning);
            if (!Finished) Finish();
            Destroy(gameObject);
        }
    }
}

