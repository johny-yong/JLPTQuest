using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace JLPTQuest
{
    //Sits on the prompt text: a tap on a marked word (or near one, for thumbs) opens that word
    [RequireComponent(typeof(TMP_Text))]
    public class WordTapper : MonoBehaviour, IPointerClickHandler
    {
        public Action<int> onWord;

        public void OnPointerClick(PointerEventData eventData)
        {
            var label = GetComponent<TMP_Text>();
            int link = TMP_TextUtilities.FindIntersectingLink(label, eventData.position, eventData.pressEventCamera);
            if (link < 0) link = TMP_TextUtilities.FindNearestLink(label, eventData.position, eventData.pressEventCamera);
            if (link < 0 || link >= label.textInfo.linkCount) return;
            string id = label.textInfo.linkInfo[link].GetLinkID();
            if (id.Length > 1 && id[0] == 'w' && int.TryParse(id.Substring(1), out int index)) onWord?.Invoke(index);
        }
    }
}
