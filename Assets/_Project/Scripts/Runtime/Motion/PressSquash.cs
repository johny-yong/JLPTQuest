using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JLPTQuest
{
    //Buttons squash a touch when pressed and spring back with a little overshoot when let go
    [DisallowMultipleComponent]
    public class PressSquash : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private const float Pressed = 0.93f;
        private Selectable selectable;
        private bool down;

        void Awake()
        {
            selectable = GetComponent<Selectable>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (selectable != null && !selectable.IsInteractable()) return;
            down = true;
            Vector3 from = transform.localScale;
            Motion.Tween(transform, 0.08f, t => transform.localScale = Vector3.Lerp(from, Vector3.one * Pressed, Motion.OutCubic(t)));
        }

        public void OnPointerUp(PointerEventData eventData) => Release();
        public void OnPointerExit(PointerEventData eventData) => Release();

        private void Release()
        {
            if (!down) return;
            down = false;
            Vector3 from = transform.localScale;
            Motion.Tween(transform, 0.3f, t => transform.localScale = Vector3.LerpUnclamped(from, Vector3.one, Motion.OutBack(t, 2.6f)));
        }

        /*
            Gives every real button under root the squash. Buttons with no visual transition are invisible hit areas
            (tapping the companion, the sentence glossary) and keep their own scale, so they're skipped.
        */
        public static void AddTo(Transform root)
        {
            if (root == null) return;
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (button.transition == Selectable.Transition.None) continue;
                if (button.transform.localScale != Vector3.one) continue; //Flipped or scaled art, leave it be
                if (button.GetComponent<PressSquash>() == null) button.gameObject.AddComponent<PressSquash>();
            }
        }
    }
}
