using UnityEngine;

namespace Underlab.Art
{
    /// <summary>Nháy trắng: lớp phủ cùng sprite, shader "GUI/Text Shader" tô kín bằng màu đỉnh (trắng).</summary>
    public class HitFlash : MonoBehaviour
    {
        private static Material mat;
        private SpriteRenderer src, overlay;
        private float until, length;

        public void Flash(float seconds)
        {
            if (overlay == null)
            {
                src = GetComponent<SpriteRenderer>();
                if (mat == null)
                {
                    var sh = Shader.Find("GUI/Text Shader");
                    mat = sh != null ? new Material(sh) : null;
                }
                if (mat == null) return;
                var go = new GameObject("HitFlash");
                go.transform.SetParent(transform, false);
                overlay = go.AddComponent<SpriteRenderer>();
                overlay.sharedMaterial = mat;
            }
            length = seconds; until = Time.time + seconds;
            overlay.enabled = true;
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (overlay == null) return;
            if (Time.time >= until || src == null || !src.enabled) { overlay.enabled = false; return; }
            overlay.sprite = src.sprite;
            overlay.flipX = src.flipX; overlay.flipY = src.flipY;
            overlay.sortingLayerID = src.sortingLayerID;
            overlay.sortingOrder = src.sortingOrder + 1;
            overlay.color = new Color(1f, 1f, 1f, 0.9f * Mathf.Clamp01((until - Time.time) / Mathf.Max(0.001f, length)) + 0.1f);
        }

        private void OnDisable() { if (overlay != null) overlay.enabled = false; }
    }
}
