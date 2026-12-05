using Underlab.Art;
using UnityEngine;
using UnityEngine.UI;

namespace Underlab.UI
{
    [ExecuteAlways, RequireComponent(typeof(Image))]
    public sealed class MenuArt : MonoBehaviour
    {
        [SerializeField] private string artId;
        private void OnEnable() => GetComponent<Image>().overrideSprite = ArtDatabase.GetSprite(artId);
        private void OnDisable() => GetComponent<Image>().overrideSprite = null;
    }
}
