using TMPro;
using UnityEngine;

namespace StoryStage
{
    [CreateAssetMenu(menuName="Story Stage/Theme")]
    public sealed class StageSkin : ScriptableObject
    {
        public TMP_FontAsset body, title;
        public string emblem;
        public Sprite panel, button, icon, particle;
        public Color panelColor = new Color32(17,24,40,249);
        public Color textColor = new Color32(255,246,221,255);
        public Color accent = new Color32(235,191,109,255);
        public Color primary = new Color32(160,54,43,255);
        [Range(0,120)] public float lettersPerSecond = 40;
    }
}
