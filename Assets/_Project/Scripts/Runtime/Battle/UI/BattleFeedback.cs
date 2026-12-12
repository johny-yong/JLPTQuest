using System;
using System.Collections.Generic;
using UnityEngine;
using Lofelt.NiceVibrations;

namespace JLPTQuest
{
    public enum BattleCue { Tap, Correct, Perfect, Combo, Wrong, Countdown, Parry, Block, Hurt, Heart, DefeatEnemy, Timer }

    // Short, non-blocking cues. The score and the question clock never wait for audio.
    public sealed class BattleFeedback : MonoBehaviour
    {
        private AudioSource voice;
        private readonly Dictionary<BattleCue, AudioClip> clips = new Dictionary<BattleCue, AudioClip>();

        void Awake()
        {
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            foreach (BattleCue cue in Enum.GetValues(typeof(BattleCue)))
                clips[cue] = Resources.Load<AudioClip>("BattleCues/" + cue);
        }

        public void Play(BattleCue cue)
        {
            if (cue == BattleCue.Timer && GameSettings.CalmMode) return;
            if (Application.isMobilePlatform && !GameSettings.CalmMode)
            {
                switch (cue)
                {
                    case BattleCue.Tap: HapticPatterns.PlayPreset(HapticPatterns.PresetType.Selection); break;
                    case BattleCue.Perfect:
                    case BattleCue.Block: HapticPatterns.PlayPreset(HapticPatterns.PresetType.MediumImpact); break;
                    case BattleCue.Wrong:
                    case BattleCue.Hurt: HapticPatterns.PlayPreset(HapticPatterns.PresetType.SoftImpact); break;
                }
            }
            if (clips.TryGetValue(cue, out var clip) && clip != null)
                voice.PlayOneShot(clip, GameSettings.EffectsVolume);
        }

        public void Answer(RoundResult result)
        {
            if (!result.correct)
                Play(result.round.isParry ? BattleCue.Hurt : BattleCue.Wrong);
            else if (result.round.isParry) Play(BattleCue.Block);
            else Play(result.damage.perfect ? BattleCue.Perfect : BattleCue.Correct);
            if (result.correct && result.round.isHeart) Play(BattleCue.Heart);
            if (result.correct && (result.streak == 3 || result.streak == 5 || result.streak == 10))
                Play(BattleCue.Combo);
        }

        // Reserve room for the transition that follows the reveal.
        public static float RevealBudget(float reveal, float transition) =>
            Mathf.Clamp(reveal, 0f, 1.15f - Mathf.Clamp(transition, 0f, 0.8f));
    }
}
