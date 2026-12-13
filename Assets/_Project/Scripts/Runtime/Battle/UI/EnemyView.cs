using System.Collections;
using TMPro;
using UnityEngine.UI;
using UnityEngine;

namespace JLPTQuest
{
    //The mojibake enemy: a face made of glyphs, its HP and attack countdown, and the damage number
    public class EnemyView : MonoBehaviour
    {
        [SerializeField] private TMP_Text eyes;
        [SerializeField] private TMP_Text nose;
        [SerializeField] private TMP_Text mouth;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text cooldownLabel;
        [SerializeField] private TMP_Text damageLabel;
        [SerializeField] private BarFill hpBar;
        [SerializeField] private CanvasGroup body; //The face, fades out when beaten
        [SerializeField] private float enterSeconds = 0.25f;
        [SerializeField] private float damageRise = 90f;
        [SerializeField] private float damageSeconds = 0.7f;

        private Image illustration;
        private Image brushMark;
        private Sprite slash, ring, stamp;
        private int strikeCount;
        private readonly Image[] flecks = new Image[7];

        private Vector2 damageStart;
        private Coroutine damageRoutine, cooldownPulse;
        private int lastCooldown = -1;

        void Awake()
        {
            illustration = AddImage("Yokai", body.transform);
            illustration.preserveAspect = true;
            RectTransform art = illustration.rectTransform;
            art.anchorMin = Vector2.zero;
            art.anchorMax = Vector2.one;
            art.offsetMin = art.offsetMax = Vector2.zero;
            brushMark = AddImage("Brush impact", art);
            brushMark.enabled = false;
            slash = Resources.Load<Sprite>("ImpactStroke");
            ring = Resources.Load<Sprite>("ImpactBrushRing");
            stamp = Resources.Load<Sprite>("ImpactHanko");
            for (int i = 0; i < flecks.Length; i++)
            {
                flecks[i] = AddImage("Ink fleck", art);
                flecks[i].enabled = false;
            }
            damageStart = damageLabel.rectTransform.anchoredPosition;
            damageLabel.alpha = 0f;
        }

        private static Image AddImage(string label, Transform parent)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        public void Show(EnemyData data, EnemyState state)
        {
            StopAllCoroutines();
            damageRoutine = cooldownPulse = null;
            lastCooldown = -1;
            cooldownLabel.transform.localScale = Vector3.one;

            brushMark.enabled = false;
            illustration.sprite = Resources.Load<Sprite>("Enemies/" + (string.IsNullOrEmpty(data.spriteKey) ? data.id : data.spriteKey));
            illustration.enabled = illustration.sprite != null;
            eyes.enabled = nose.enabled = mouth.enabled = !illustration.enabled;
            illustration.rectTransform.localRotation = Quaternion.identity;
            illustration.rectTransform.localScale = Vector3.one;
            foreach (Image fleck in flecks) fleck.enabled = false;
            eyes.text = data.faceEyes;
            nose.text = data.faceNose;
            mouth.text = data.faceMouth;
            nameLabel.text = NameLine(data);
            damageLabel.alpha = 0f;
            damageLabel.rectTransform.anchoredPosition = damageStart;
            Refresh(state);
            StartCoroutine(FadeBody(0f, 1f, 1f, 1f, enterSeconds));
        }

        public void ShowDefeated(float seconds)
        {
            StartCoroutine(FadeBody(1f, 0f, 1f, 0.85f, seconds));
        }

        //"Dokodemo  どこでも", with Elite or Boss in front when it's not a grunt
        public static string NameLine(EnemyData data)
        {
            string name = string.IsNullOrEmpty(data.nameJp) ? data.displayName : data.displayName + "  " + data.nameJp;
            if (data.kind == EnemyKind.Grunt) return name;
            return "<color=" + InkColors.ToTag(InkColors.VermilionGlow) + ">" + data.kind + "</color>  " + name;
        }

        public void Refresh(EnemyState state)
        {
            hpBar.Value = state.HpFraction;

            if (lastCooldown >= 0 && lastCooldown != state.CooldownLeft && !GameSettings.CalmMode)
            {
                if (cooldownPulse != null) StopCoroutine(cooldownPulse);
                cooldownPulse = StartCoroutine(PulseCountdown());
            }
            lastCooldown = state.CooldownLeft;
            //Red at 1 as a warning, "Attack!" while the parry is coming
            cooldownLabel.text = state.IsReadyToAttack ? "Attack!" : "CD " + state.CooldownLeft;
            cooldownLabel.color = state.CooldownLeft <= 1 ? InkColors.Vermilion : InkColors.Ink; //Ink, the tag is washi
        }

        private IEnumerator PulseCountdown()
        {
            for (float t = 0; t < 0.2f; t += Time.deltaTime)
            {
                cooldownLabel.transform.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Mathf.PI * t / 0.2f));
                yield return null;
            }
            cooldownLabel.transform.localScale = Vector3.one;
            cooldownPulse = null;
        }

        //counter is the hit back after a blocked attack
        public void ShowHit(DamageBreakdown hit, bool counter = false, int variant = 0, float delay = 0f)
        {
            //The number stays big, the words around it are small so they never crowd the face
            string text = hit.total.ToString();
            if (counter) text = "<size=55%>Counter </size>" + text;
            if (hit.perfect) text += "<size=55%> 会心</size>";
            damageLabel.text = text;
            damageLabel.color = hit.perfect ? InkColors.GoldLight : InkColors.Moon;
            if (damageRoutine != null) StopCoroutine(damageRoutine);
            damageRoutine = StartCoroutine(FloatDamage(counter, hit.perfect, variant, delay));
        }

        private IEnumerator FloatDamage(bool counter, bool perfect, int variant, float delay)
        {
            RectTransform rect = damageLabel.rectTransform;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            float diagonal = (++strikeCount % 2 == 0) ? 32f : -25f;
            brushMark.sprite = counter || variant == 1 ? ring : variant == 2 ? stamp : slash;
            brushMark.color = counter ? InkColors.Matcha : perfect ? InkColors.GoldLight : InkColors.VermilionGlow;
            for (float t = 0f; t < damageSeconds; t += Time.deltaTime)
            {
                float k = t / damageSeconds;
                float impact = Mathf.Clamp01(t / 0.24f);
                float kick = Mathf.Sin(impact * Mathf.PI) * (1f - impact);
                illustration.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -11f * kick);
                illustration.rectTransform.localScale = new Vector3(1f + kick * 0.12f, 1f - kick * 0.08f, 1f);
                float size = Mathf.Min(illustration.rectTransform.rect.width, illustration.rectTransform.rect.height);
                float sweep = 1f - (1f - impact) * (1f - impact);
                brushMark.enabled = impact < 1f;
                brushMark.rectTransform.sizeDelta = counter || variant == 1 ? Vector2.one * size * (0.45f + sweep * 0.8f)
                    : variant == 2 ? Vector2.one * size * Mathf.Lerp(1.1f, 0.65f, sweep)
                    : new Vector2(size * 1.45f * sweep, size * 0.22f * (1f - impact));
                brushMark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, counter || variant == 1 ? 130f * sweep : variant == 2 ? -8f : diagonal);
                brushMark.canvasRenderer.SetAlpha(1f - impact * impact);
                for (int i = 0; i < flecks.Length; i++)
                {
                    Image fleck = flecks[i];
                    fleck.enabled = impact < 1f;
                    if (!fleck.enabled) continue;
                    float angle = i * 51f + 19f;
                    Vector2 dir = Quaternion.Euler(0f, 0f, angle) * Vector2.right;
                    fleck.rectTransform.anchoredPosition = dir * size * (0.08f + impact * 0.43f);
                    fleck.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                    fleck.rectTransform.sizeDelta = new Vector2(0.14f, 0.018f) * size * (1f - impact);
                    fleck.color = counter || perfect ? InkColors.GoldLight : InkColors.VermilionGlow;
                }
                rect.anchoredPosition = damageStart + Vector2.up * (damageRise * k);
                damageLabel.alpha = 1f - k * k;
                yield return null;
            }
            damageLabel.alpha = 0f;
            rect.anchoredPosition = damageStart;
            brushMark.enabled = false;
            illustration.rectTransform.localRotation = Quaternion.identity;
            illustration.rectTransform.localScale = Vector3.one;
            foreach (Image fleck in flecks) fleck.enabled = false;
        }

        private IEnumerator FadeBody(float fromAlpha, float toAlpha, float fromScale, float toScale, float seconds)
        {
            Transform face = body.transform;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                body.alpha = Mathf.Lerp(fromAlpha, toAlpha, k);
                face.localScale = Vector3.one * Mathf.Lerp(fromScale, toScale, k);
                yield return null;
            }
            body.alpha = toAlpha;
            face.localScale = Vector3.one * toScale;
        }
    }
}
