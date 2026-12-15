using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    //The equipped companion's card: art, name, what they do and their skill, all read from their CompanionData
    public class CompanionsScreen : MenuPanel
    {
        [SerializeField] private Image art;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text role;
        [SerializeField] private TMP_Text about;
        [SerializeField] private TMP_Text skillGlyph;
        [SerializeField] private TMP_Text skillName;
        [SerializeField] private TMP_Text skillText;

        public override void Init(MenuRouter router)
        {
            base.Init(router);
            if (art != null)
            {
                var inset = new GameObject("Chibi inset", typeof(RectTransform), typeof(Image));
                chibi = inset.GetComponent<Image>();
                chibi.transform.SetParent(art.transform, false);
                chibi.rectTransform.anchorMin = new Vector2(0f, 0.66f);
                chibi.rectTransform.anchorMax = new Vector2(0.30f, 1f);
                chibi.rectTransform.offsetMin = chibi.rectTransform.offsetMax = Vector2.zero;
                chibi.preserveAspect = true;
                chibi.raycastTarget = false;
                art.raycastTarget = true;
                var button = art.GetComponent<Button>() ?? art.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() =>
                {
                    string line = Router.Companion?.NextConversation(ref conversationIndex);
                    if (line != null) about.text = line;
                });
            }
        }

        private Image chibi;
        private int conversationIndex;
        private float idleTime;
        private FrameBlend blend;
        void Update()
        {
            if (!IsOpen) return;
            var frames = Router?.Companion?.idleFrames;
            if (art == null || frames == null || frames.Length == 0) return;
            var data = Router.Companion;
            var pose = data.Animation(data.slots.pageIdle);
            idleTime += Time.deltaTime * Mathf.Max(1f, data.animationSpeeds.companionPageIdle);
            int index = pose.FrameAt((int)idleTime);
            if (blend == null) blend = new FrameBlend(chibi);
            blend.Show(frames[index], Router.Companion.blendIdleFrames && frames.Length > 1 ? frames[pose.FrameAt((int)idleTime + 1)] : null, idleTime - Mathf.Floor(idleTime));
        }

        public override void Open()
        {
            base.Open();
            CompanionData companion = Router.Companion;
            if (companion == null) return;

            if (art != null)
            {
                chibi.enabled = companion.idleFrames?.Length > 0;
                if (chibi.enabled) chibi.sprite = companion.idleFrames[0];
            blend?.Hide();
                art.sprite = companion.portrait;
                art.enabled = companion.portrait != null;
                art.preserveAspect = true;
                art.rectTransform.localScale = new Vector3(companion.artFacesLeft ? -1f : 1f, 1f, 1f);
            }
            nameLabel.text = companion.displayName + "  <size=70%><color=" + InkColors.ToTag(InkColors.MoonSoft) + ">" + companion.kana + "  ·  " + companion.glyph + "</color></size>";
            if (role != null) role.text = companion.role.ToUpperInvariant();
            about.text = companion.blurb;
            if (skillGlyph != null) skillGlyph.text = companion.skillGlyph;
            if (skillName != null) skillName.text = companion.skillName;
            if (skillText != null) skillText.text = companion.skillText;
        }
    }
}
