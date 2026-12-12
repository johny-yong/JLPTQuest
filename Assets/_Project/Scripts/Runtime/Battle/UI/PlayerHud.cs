using System.Collections;
using TMPro;
using UnityEngine;

namespace JLPTQuest
{
    //Your HP, in the band between the enemy and the question. Hint buttons join it in step 4
    public class PlayerHud : MonoBehaviour
    {
        [SerializeField] private TMP_Text hpLabel;
        [SerializeField] private BarFill hpBar;
        [SerializeField] private float flashSeconds = 0.6f;

        private Coroutine flashRoutine;

        public void Refresh(PlayerState player)
        {
            hpBar.Value = player.HpFraction;
            hpLabel.text = "HP " + player.Hp;
        }

        public void ShowHeal(PlayerState player, int amount)
        {
            if (amount <= 0) return;
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(FillHeart(player, amount));
        }

        private IEnumerator FillHeart(PlayerState player, int amount)
        {
            float from = (player.Hp - amount) / (float)player.MaxHp;
            hpLabel.color = InkColors.Matcha;
            for (float t = 0; t < 0.22f; t += Time.deltaTime)
            {
                hpBar.Value = Mathf.Lerp(from, player.HpFraction, t / 0.22f);
                yield return null;
            }
            hpBar.Value = player.HpFraction;
            hpLabel.color = InkColors.Moon;
            flashRoutine = null;
        }

        public void ShowHit()
        {
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(Flash());
        }

        private IEnumerator Flash()
        {
            hpLabel.color = InkColors.VermilionGlow;
            yield return new WaitForSeconds(flashSeconds);
            hpLabel.color = InkColors.Moon;
            flashRoutine = null;
        }
    }
}
