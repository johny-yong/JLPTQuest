using TMPro;
using UnityEngine;

namespace JLPTQuest
{
    /*
        The sprites and fonts the prefabs use, for UI that gets built from code (the study card, the word cards).
        One asset in Resources/InkKit, so code-built screens can't drift away from the Night ink look.
    */
    [CreateAssetMenu(menuName = "JLPT Quest/Ink Kit")]
    public class InkKit : ScriptableObject
    {
        public Sprite underline;
        public Sprite card;    //ScrollPaper, the washi card
        public Sprite tile;    //TileShade, tinted lacquer for normal buttons
        public Sprite button;  //Vermilion, the main button
        public TMP_FontAsset bold;    //M PLUS Rounded Bold, kickers and buttons
        public TMP_FontAsset body;    //M PLUS Rounded Medium, hints and English
        public TMP_FontAsset study;   //Klee One SemiBold, kana, words and sentences

        private static InkKit loaded;

        public static InkKit Get()
        {
            if (loaded == null) loaded = Resources.Load<InkKit>("InkKit");
            return loaded;
        }
    }
}
