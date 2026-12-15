using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    /*
        Your shikigami, big on the left behind the HUD, facing the enemy.
        The art comes from the equipped companion's CompanionData. With no art it falls back to a panel with a glyph,
        hurt and worried tint whichever is showing.
        Real art and Feel players come in Phase 8 through these same calls, so the battle code never changes.

        Rule: big moves only happen after an answer (attack, block, hurt, cheer).
        While the clock runs the only change is the worried tint, so it never pulls eyes off the question.
    */
    public enum CompanionPose { Idle, Attack, Hurt, Cheer, Worried }

    public interface ICompanionMotion { void SetPose(CompanionPose pose); }

    public class CompanionView : MonoBehaviour
    {
        [SerializeField] private RectTransform body;
        [SerializeField] private Image bodyImage;
        [SerializeField] private TMP_Text glyph;
        [SerializeField] private Image portrait;
        [SerializeField] private CompanionRoster roster;
        [SerializeField] private bool flipArt; //Tick if the art faces left, the companion should face the enemy
        [SerializeField, Range(0f, 1f)] private float worriedTint = 0.5f;
        [SerializeField] private TMP_Text popup;
        [SerializeField] private float moveSeconds = 0.3f;
        [SerializeField] private Vector2 lunge = new Vector2(60f, 50f); //Toward the enemy

        private CompanionData companion;
        private Sprite[][] frames;
        private int sequence;
        private int nextAttack;
        private float frameTime;
        private FrameBlend blend;
        private Vector2 artAnchorsX; //Horizontal anchors of the art box for a square frame
        private float artAspect = 1f;

        private Vector2 restPosition;
        private Vector2 popupStart;
        private Color restColor;
        private Graphic tintTarget; //The art when there is some, the stand-in panel when not
        private bool worried;
        private Coroutine moveRoutine;
        private Coroutine popupRoutine;

        void Awake()
        {
            companion = roster != null ? roster.Equipped : null;
            if (companion != null && companion.portrait != null)
            {
                portrait.sprite = companion.portrait;
                flipArt = companion.artFacesLeft;
                glyph.text = companion.glyph;
            }
            bool hasArt = portrait.sprite != null;
            portrait.enabled = hasArt;
            glyph.enabled = !hasArt;
            bodyImage.enabled = !hasArt;
            portrait.rectTransform.localScale = new Vector3(flipArt ? -1f : 1f, 1f, 1f);
            tintTarget = hasArt ? (Graphic)portrait : bodyImage;

            if (companion != null)
            {
                frames = new[] { companion.idleFrames, companion.attackFrames, companion.blockFrames, companion.hurtFrames, companion.cheerFrames,
                    companion.risingFrames?.Length > 0 ? companion.risingFrames : companion.attackFrames,
                    companion.sealFrames?.Length > 0 ? companion.sealFrames : companion.attackFrames };
                sequence = 0;
                frameTime = 0f;
                if (frames[0].Length > 0)
                {
                    portrait.sprite = frames[0][0];
                    portrait.preserveAspect = true;
                    var bounds = portrait.rectTransform;
                    bounds.anchorMin = new Vector2(0.39f, 0.28f);
                    bounds.anchorMax = new Vector2(1f, 0.93f);
                    bounds.offsetMin = bounds.offsetMax = Vector2.zero;
                    artAnchorsX = new Vector2(bounds.anchorMin.x, bounds.anchorMax.x);
                }
                else frames = null;
            }
            restPosition = body.anchoredPosition;
            popupStart = popup.rectTransform.anchoredPosition;
            restColor = tintTarget.color;
            popup.alpha = 0f;
        }

        void Update()
        {
            if (frames == null) return;
            frameTime += Time.deltaTime * BattleFps();
            int index = (int)frameTime;
            if (sequence != 0 && index >= frames[sequence].Length)
            {
                float excess = (frameTime - frames[sequence].Length) / BattleFps();
                sequence = 0;
                frameTime = excess * BattleFps();
                index = (int)frameTime;
            }
            var idle = companion.Animation(companion.slots.battleIdle);
            if (sequence == 0) index = idle.FrameAt((int)frameTime);
            bool blendIdle = sequence == 0 && companion.blendIdleFrames && frames[0].Length > 1;
            if (blend == null) blend = new FrameBlend(portrait);
            blend.Show(frames[sequence][index], blendIdle ? frames[0][idle.FrameAt((int)frameTime + 1)] : null, frameTime - Mathf.Floor(frameTime));
            FitAspect(frames[sequence][index]);
        }

        private float BattleFps()
        {
            var speeds = companion.animationSpeeds;
            switch (sequence)
            {
                case 5:
                case 6:
                case 1: return Mathf.Max(1f, speeds.attack);
                case 2: return Mathf.Max(1f, speeds.block);
                case 3: return Mathf.Max(1f, speeds.hurt);
                case 4: return Mathf.Max(1f, speeds.cheer);
                default: return Mathf.Max(1f, speeds.battleIdle);
            }
        }

        private bool PlayFrames(int clip)
        {
            if (frames == null || frames[clip].Length == 0) return false;
            sequence = clip;
            frameTime = 0f;
            portrait.sprite = frames[clip][0];
            FitAspect(portrait.sprite);
            blend?.Hide();
            return true;
        }

        //Some clips use wider frames (padding left and right) so big swings are not cut off.
        //Widen the art box around its centre by the same ratio, so the character keeps its size and spot.
        private void FitAspect(Sprite sprite)
        {
            if (sprite == null || artAnchorsX == Vector2.zero) return;
            float aspect = sprite.rect.width / sprite.rect.height;
            if (Mathf.Approximately(aspect, artAspect)) return;
            artAspect = aspect;
            float centre = (artAnchorsX.x + artAnchorsX.y) * 0.5f, half = (artAnchorsX.y - artAnchorsX.x) * 0.5f * aspect;
            var bounds = portrait.rectTransform;
            bounds.anchorMin = new Vector2(centre - half, bounds.anchorMin.y);
            bounds.anchorMax = new Vector2(centre + half, bounds.anchorMax.y);
            bounds.offsetMin = bounds.offsetMax = Vector2.zero;
        }

        public float ContactDelay
        {
            get
            {
                if (frames == null || (sequence != 1 && sequence != 5 && sequence != 6)) return 0f;
                Vector3Int contact = companion.attackContactFrames;
                int frame = sequence == 5 ? contact.y : sequence == 6 ? contact.z : contact.x;
                return Mathf.Clamp(frame, 0, frames[sequence].Length - 1) / BattleFps();
            }
        }
        public Sprite Art => portrait.sprite;
        public string Glyph => glyph.text;

        public void ResetPose()
        {
            StopAllCoroutines();
            moveRoutine = null;
            popupRoutine = null;
            body.anchoredPosition = restPosition;
            body.localScale = Vector3.one;
            popup.alpha = 0f;
            worried = false;
            PlayFrames(0);
            tintTarget.color = restColor;
        }

        public int Attack()
        {
            int variant = nextAttack;
            nextAttack = (nextAttack + 1) % 3;
            if (!PlayFrames(variant == 0 ? 1 : variant + 4)) Move(Lunge());
            return variant;
        }

        public void Block()
        {
            if (!PlayFrames(2)) Move(Pulse());
            Pop("Blocked!", InkColors.Matcha);
        }

        public void Hurt(int damage)
        {
            if (!PlayFrames(3)) Move(Shake());
            Pop("-" + damage, InkColors.VermilionGlow);
        }

        public void ShowHeart(int healed) => Pop(healed > 0 ? "+" + healed + " HP" : "Heart review ✓", InkColors.Matcha);

        public void Cheer()
        {
            if (!PlayFrames(4)) Move(Hop());
        }

        //Low HP or the last seconds of the clock. A tint, no movement
        public void SetWorried(bool value)
        {
            if (value == worried) return;
            worried = value;
            tintTarget.color = RestingColor();
        }

        private Color RestingColor()
        {
            return worried ? Color.Lerp(restColor, InkColors.WrongTint, worriedTint) : restColor;
        }

        private void Move(IEnumerator routine)
        {
            if (moveRoutine != null) StopCoroutine(moveRoutine);
            body.anchoredPosition = restPosition;
            body.localScale = Vector3.one;
            moveRoutine = StartCoroutine(routine);
        }

        private IEnumerator Lunge()
        {
            for (float t = 0f; t < moveSeconds; t += Time.deltaTime)
            {
                float k = Mathf.Sin(t / moveSeconds * Mathf.PI); //Out and back
                body.anchoredPosition = restPosition + lunge * k;
                yield return null;
            }
            body.anchoredPosition = restPosition;
        }

        private IEnumerator Pulse()
        {
            for (float t = 0f; t < moveSeconds; t += Time.deltaTime)
            {
                body.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(t / moveSeconds * Mathf.PI));
                yield return null;
            }
            body.localScale = Vector3.one;
        }

        private IEnumerator Shake()
        {
            Color hurtColor = InkColors.WrongTint;
            for (float t = 0f; t < moveSeconds * 1.3f; t += Time.deltaTime)
            {
                float fade = 1f - t / (moveSeconds * 1.3f);
                body.anchoredPosition = restPosition + Vector2.right * (Mathf.Sin(t * 60f) * 14f * fade);
                tintTarget.color = Color.Lerp(RestingColor(), hurtColor, fade);
                yield return null;
            }
            body.anchoredPosition = restPosition;
            tintTarget.color = RestingColor();
        }

        private IEnumerator Hop()
        {
            for (int hop = 0; hop < 2; hop++)
            {
                for (float t = 0f; t < moveSeconds * 0.7f; t += Time.deltaTime)
                {
                    body.anchoredPosition = restPosition + Vector2.up * (36f * Mathf.Sin(t / (moveSeconds * 0.7f) * Mathf.PI));
                    yield return null;
                }
            }
            body.anchoredPosition = restPosition;
        }

        private void Pop(string text, Color color)
        {
            popup.text = text;
            popup.color = color;
            if (popupRoutine != null) StopCoroutine(popupRoutine);
            popupRoutine = StartCoroutine(FloatPopup());
        }

        private IEnumerator FloatPopup()
        {
            RectTransform rect = popup.rectTransform;
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                float k = t / 0.8f;
                rect.anchoredPosition = popupStart + Vector2.up * (60f * k);
                popup.alpha = 1f - k * k;
                yield return null;
            }
            popup.alpha = 0f;
            rect.anchoredPosition = popupStart;
            popupRoutine = null;
        }
    }
}
