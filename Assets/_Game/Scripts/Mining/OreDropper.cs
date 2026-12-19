using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Underlab.Art;
using Underlab.Core;
using Underlab.Player;

namespace Underlab.Mining
{
    /// <summary>
    /// Cuộn chuột để chọn ô quặng, nhấn G để vứt một cục ở ô đang chọn.
    /// </summary>
    [RequireComponent(typeof(Carrier), typeof(PlayerController))]
    public class OreDropper : MonoBehaviour
    {
        private static readonly ResourceType[] Order =
            { ResourceType.Iron, ResourceType.Sulfur, ResourceType.Magnesium, ResourceType.KCl, ResourceType.Ice, ResourceType.Gold };

        public static int SlotCount => Order.Length;
        public static ResourceType ResourceAt(int slot) => Order[slot];
        public int SelectedSlot { get; private set; }
        public event Action<int> SelectedChanged;

        private Carrier carrier;
        private PlayerController player;
        private Collider2D playerCollider;
        private ContactFilter2D dropFilter;
        private readonly List<RaycastHit2D> dropHits = new List<RaycastHit2D>();

        private void Awake()
        {
            carrier = GetComponent<Carrier>();
            player = GetComponent<PlayerController>();
            playerCollider = GetComponent<Collider2D>();
            dropFilter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));
            dropFilter.useTriggers = false;
        }

        private void Update()
        {
            if (Time.timeScale == 0f || !player.isActiveAndEnabled) return;
            float scroll = Mouse.current?.scroll.ReadValue().y ?? 0f;
            if (scroll != 0f)
            {
                int step = scroll > 0f ? 1 : -1;
                SelectedSlot = (SelectedSlot + step + SlotCount) % SlotCount;
                SelectedChanged?.Invoke(SelectedSlot);
            }
            if (Keyboard.current?.gKey.wasPressedThisFrame == true) DropOne();
        }

        public void DropOne()
        {
            var t = ResourceAt(SelectedSlot);
            if (carrier.Remove(t, 1) <= 0) return;

            var config = carrier.Config;
            var origin = transform.position + Vector3.up * 0.4f;
            Vector2 direction = Vector2.right * player.Facing;
            float distance = config.dropOffset;
            Physics2D.CircleCast(origin, OrePickup.ColliderRadius, direction, dropFilter, dropHits, distance);
            // Thu ngắn khoảng văng khi đứng sát vách để quặng không lọt vào đất.
            foreach (var hit in dropHits)
            {
                if (hit.collider == playerCollider || hit.collider.TryGetComponent<OrePickup>(out _)) continue;
                distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - 0.02f));
            }
            Vector3 pos = origin + (Vector3)(direction * distance);
            var ore = OrePickup.Spawn(t, 1, pos, playerCollider, 0f, config.droppedOrePickupDelay);
            ore.GetComponent<Rigidbody2D>().linearVelocity =
                new Vector2(player.Facing * config.dropVelocity.x, config.dropVelocity.y);
            if (TryGetComponent<MiningAudio>(out var sfx)) sfx.PlayDrop(); // không dùng ?. với component Unity
            FloatingText.Spawn($"-1 {CarrierFeedback.DisplayName(t)}", transform.position + Vector3.up * 1.1f,
                CarrierFeedback.DisplayColor(t), duration: 0.7f, size: 0.8f);
        }
    }
}
