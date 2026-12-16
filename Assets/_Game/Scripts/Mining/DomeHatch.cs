using System.Collections.Generic;
using Underlab.Player;
using UnityEngine;

namespace Underlab.Mining
{
    public sealed class DomeHatch : MonoBehaviour
    {
        private const float SlideSeconds = .2f;
        private const float ClearanceMargin = .025f;
        private const float SensorHeight = .65f;

        [Tooltip("Giữ nguyên vị trí, kích thước collider và 2 cánh cửa đã căn tay trong Scene khi vào Play Mode.")]
        [SerializeField] private bool useSceneLayout;
        [SerializeField] private Vector2 lowerOpening = new Vector2(.5f, -2.35f);
        [SerializeField] private float baseHalfWidth = 5f;

        private readonly List<Collider2D> overlaps = new List<Collider2D>();
        private PlayerController player;
        private CapsuleCollider2D playerCollider;
        private BoxCollider2D floor, sensor;
        private Transform left, right;
        private Vector3 leftClosedPos, rightClosedPos;
        private float slide, leftOpenDistance, rightOpenDistance;

        private void Initialize(float width, float thickness)
        {
            floor = Part<BoxCollider2D>("HatchFloorCollider");
            floor.gameObject.layer = gameObject.layer;
            floor.transform.localPosition = Vector3.down * (thickness * .5f);
            floor.offset = Vector2.zero;
            floor.size = new Vector2(width, thickness);
            floor.isTrigger = false;
            floor.enabled = true;

            sensor = Part<BoxCollider2D>("HatchAscentSensor");
            sensor.gameObject.layer = gameObject.layer;
            sensor.transform.localPosition = Vector3.down * (thickness + SensorHeight * .5f);
            sensor.offset = Vector2.zero;
            sensor.size = new Vector2(width, SensorHeight);
            sensor.isTrigger = true;
            sensor.enabled = true;

            left = BindLeaf("DomeHatch_Left", width, thickness);
            right = BindLeaf("DomeHatch_Right", width, thickness);
            leftClosedPos = rightClosedPos = floor.transform.localPosition;
            leftOpenDistance = rightOpenDistance = width * .5f;
            slide = 0f;
        }

        private void InitializeFromScene()
        {
            floor = Part<BoxCollider2D>("HatchFloorCollider");
            floor.gameObject.layer = gameObject.layer;
            floor.isTrigger = false;
            floor.enabled = true;

            sensor = Part<BoxCollider2D>("HatchAscentSensor");
            sensor.gameObject.layer = gameObject.layer;
            sensor.isTrigger = true;
            sensor.enabled = true;

            left = BindSceneLeaf("DomeHatch_Left", out leftClosedPos, out leftOpenDistance);
            right = BindSceneLeaf("DomeHatch_Right", out rightClosedPos, out rightOpenDistance);
            slide = 0f;
        }

        private void Start()
        {
            TerrainGenerator terrain = null;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (!terrain) terrain = root.GetComponentInChildren<TerrainGenerator>();
                if (!player) player = root.GetComponent<PlayerController>();
            }
            if (!terrain || !terrain.Config.carveBaseEntrance) return;
            if (player) playerCollider = player.GetComponent<CapsuleCollider2D>();
            gameObject.layer = terrain.Tilemap.gameObject.layer;

            if (useSceneLayout) InitializeFromScene();
            else
            {
                var map = terrain.Tilemap.transform;
                var anchor = map.TransformPoint(new Vector3(terrain.EntranceCenterX, terrain.EntranceDeckY));
                transform.position = new Vector3(anchor.x, anchor.y, transform.position.z);
                var scale = transform.lossyScale;
                var mapScale = map.lossyScale;
                Initialize(terrain.EntranceOpeningWidth * Mathf.Abs(mapScale.x / scale.x),
                    Mathf.Max(.01f, terrain.Config.entranceFloorThickness) * Mathf.Abs(mapScale.y / scale.y));
            }
            if (player && useSceneLayout)
                player.BindBase(lowerOpening, baseHalfWidth, floor.bounds.max.y);
        }

        private void FixedUpdate()
        {
            if (!floor) return;
            if (!playerCollider || !playerCollider.isActiveAndEnabled || !player.isActiveAndEnabled)
            {
                floor.isTrigger = false;
                return;
            }

            var body = playerCollider.bounds;
            Vector3 floorCenter = floor.transform.TransformPoint(floor.offset);
            float halfW = floor.size.x * Mathf.Abs(floor.transform.lossyScale.x) * .5f;
            float surface = floorCenter.y + floor.size.y * Mathf.Abs(floor.transform.lossyScale.y) * .5f;
            bool fits = Mathf.Abs(body.center.x - floorCenter.x) + body.extents.x <= halfW;
            bool wantsDown = fits && player.IsGrounded && !player.IsThrusting && player.MoveInput.y < -.5f &&
                body.min.y >= surface - ClearanceMargin && body.min.y <= surface + .08f;
            bool wantsUp = fits && player.IsThrusting && body.min.y < surface &&
                PlayerOverlaps(sensor, Vector2.zero);

            // Đỡ chân ngay khi khe đã trống, kể cả lúc hai cánh còn đang trượt về.
            bool occupied = floor.isTrigger && body.min.y < surface &&
                PlayerOverlaps(floor, Vector2.up * (2f * ClearanceMargin));
            floor.isTrigger = wantsDown || wantsUp || occupied;
        }

        private bool PlayerOverlaps(BoxCollider2D box, Vector2 extraSize)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(1 << playerCollider.gameObject.layer);
            Vector2 scale = box.transform.lossyScale;
            Vector2 size = Vector2.Scale(box.size + extraSize, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
            Physics2D.OverlapBox(box.transform.TransformPoint(box.offset), size, box.transform.eulerAngles.z, filter, overlaps);
            return overlaps.Contains(playerCollider);
        }

        private void Update()
        {
            if (!floor) return;
            slide = Mathf.MoveTowards(slide, floor.isTrigger ? 1f : 0f, Time.deltaTime / SlideSeconds);
            left.localPosition = leftClosedPos + Vector3.left * (slide * leftOpenDistance);
            right.localPosition = rightClosedPos + Vector3.right * (slide * rightOpenDistance);
        }

        private Transform BindLeaf(string partName, float width, float thickness)
        {
            var leaf = Part<SpriteRenderer>(partName);
            if (player && player.VisualRenderer)
                leaf.sortingLayerID = player.VisualRenderer.sortingLayerID;
            leaf.sortingOrder = 9;
            var size = leaf.sprite.bounds.size;
            leaf.transform.localScale = new Vector3(width * .5f / size.x, thickness / size.y, 1f);
            leaf.transform.localPosition = floor.transform.localPosition;
            return leaf.transform;
        }

        private Transform BindSceneLeaf(string partName, out Vector3 closedPos, out float openDistance)
        {
            var leaf = Part<SpriteRenderer>(partName);
            if (player && player.VisualRenderer)
                leaf.sortingLayerID = player.VisualRenderer.sortingLayerID;
            leaf.sortingOrder = 9;
            closedPos = leaf.transform.localPosition;
            float spriteWidth = leaf.sprite ? leaf.sprite.bounds.size.x : floor.size.x * .5f;
            openDistance = Mathf.Abs(spriteWidth * leaf.transform.localScale.x);
            return leaf.transform;
        }

        private T Part<T>(string partName) where T : Component => transform.Find(partName).GetComponent<T>();
    }
}
