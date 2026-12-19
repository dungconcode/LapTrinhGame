using Underlab.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Underlab.Game
{
    public partial class GameManager
    {
        private const float EntryFadeSeconds = .75f;
        private Image entryCover;
        private EventSystem entryEventSystem;
        private float entryFadeTime = -1f;
        internal bool EntryInProgress => entryCover != null;

        private void Awake()
        {
            if (!IsGameplayScene && gameObject.scene.name != "Demo_Scene") return;

            var root = new GameObject("Gameplay Entry Fade", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;

            var panel = new GameObject("Black Panel", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)panel.transform;
            rect.SetParent(root.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            entryCover = panel.GetComponent<Image>();
            entryCover.color = Color.black;
            entryCover.raycastTarget = false;
            Time.timeScale = 0f;
        }

        private void LockEntryUi()
        {
            if (!EntryInProgress || !EventSystem.current) return;
            entryEventSystem = EventSystem.current;
            entryEventSystem.enabled = false;
        }

        private void LateUpdate()
        {
            if (!EntryInProgress) return;
            if (entryCover.enabled)
            {
                // Frame đầu của scene phải phủ đen hoàn toàn.
                if (entryFadeTime < 0f)
                {
                    entryFadeTime = 0f;
                    return;
                }

                entryFadeTime += Mathf.Min(Time.unscaledDeltaTime, .05f);
                float t = Mathf.Clamp01(entryFadeTime / EntryFadeSeconds);
                entryCover.color = new Color(0f, 0f, 0f, 1f - Mathf.SmoothStep(0f, 1f, t));
                if (t < 1f) return;

                entryCover.enabled = false;
                if (playerIntro) playerIntro.Play();
            }

            if (PlayerSpawning) return;
            ReleaseEntryUi();
            if (Started && !Paused && Phase < GamePhase.Victory) Time.timeScale = 1f;
        }

        private void ReleaseEntryUi()
        {
            if (entryCover) Destroy(entryCover.transform.parent.gameObject);
            entryCover = null;
            if (entryEventSystem) entryEventSystem.enabled = true;
            entryEventSystem = null;
        }
    }
}
