using TMPro;
using UnityEngine;

namespace Underlab.UI
{
    public static class GameFonts
    {
        private static TMP_FontAsset mainTmp;

        public static Font Main => MainTMP.sourceFontFile;

        public static TMP_FontAsset MainTMP
        {
            get
            {
                if (!mainTmp) mainTmp = Resources.Load<TMP_FontAsset>("Fonts/Oxanium-Bold SDF");
                return mainTmp;
            }
        }
    }
}
