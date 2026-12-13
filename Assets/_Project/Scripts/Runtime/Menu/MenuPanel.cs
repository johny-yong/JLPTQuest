using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    //One full screen of the menu. Only the MenuRouter opens and closes these
    [RequireComponent(typeof(CanvasGroup))]
    public class MenuPanel : MonoBehaviour
    {
        [SerializeField] private Button settingsButton; //The 設 button in the header, leave empty if the screen has none

        private CanvasGroup group;
        private Vector2 travel;

        // Apply only our own displacement so interrupted transitions cannot shift the resting layout.
        private void Offset(Vector2 value)
        {
            ((RectTransform)transform).anchoredPosition += value - travel;
            travel = value;
        }

        public void Arrive(float side)
        {
            Motion.Stop(this);
            var size = ((RectTransform)transform).rect.size;
            Vector2 start = side == 0f ? Vector2.down * (size.y * .031f) : Vector2.right * (side * size.x * .045f);
            Offset(start);
            group.alpha = 0f;
            Motion.Tween(this, .28f, t =>
            {
                Offset(start * (1f - Motion.OutCubic(t)));
                group.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.65f));
            });
            Motion.Stagger(transform, .04f, .014f, 6);
        }

        public void Depart(float side)
        {
            Motion.Stop(this);
            IsOpen = false;
            group.blocksRaycasts = group.interactable = false;
            float alpha = group.alpha;
            Vector2 start = travel;
            var size = ((RectTransform)transform).rect.size;
            Vector2 exit = side == 0f ? Vector2.up * (size.y * .009f) : Vector2.right * (side * size.x * .022f);
            Motion.Tween(this, .115f, t =>
            {
                group.alpha = alpha * (1f - t);
                Offset(start + exit * t);
            }, () => Offset(Vector2.zero));
        }

        protected MenuRouter Router { get; private set; }
        public bool IsOpen { get; private set; }

        public virtual void Init(MenuRouter router)
        {
            Router = router;
            group = GetComponent<CanvasGroup>();
            if (settingsButton != null) settingsButton.onClick.AddListener(() => Router.Show(MenuScreen.Settings));
        }

        //Screens refresh what they show in here, so it's always up to date when it appears
        public virtual void Open()
        {
            bool wasOpen = IsOpen;
            SetVisible(true);
            PressSquash.AddTo(transform);
            //Sheets slide up over the screen with a blur, full screens get theirs from the router's swap
            if (!wasOpen && Entrance != Vector2.zero && Application.isPlaying)
            {
                PanelStreak.In((RectTransform)transform, Entrance);
                Motion.Stagger(transform, 0.16f);
            }
        }

        //Where a sheet comes in from, zero for full screens
        protected virtual Vector2 Entrance => Vector2.zero;

        public void Close()
        {
            SetVisible(false);
        }

        private void SetVisible(bool visible)
        {
            Motion.Stop(this);
            if (travel != Vector2.zero) Offset(Vector2.zero);
            IsOpen = visible;
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
        }
    }
}
