using UnityEngine;

namespace Underlab.Art
{
    /// <summary>Chạy coroutine cho Fx (khựng hình). Tự gắn vào object [Fx].</summary>
    public class FxRunner : MonoBehaviour
    {
        // Rời scene giữa lúc khựng hình => trả lại tốc độ thời gian
        private void OnDestroy() { if (Mathf.Approximately(Time.timeScale, 0.05f)) Time.timeScale = 1f; }
    }
}
