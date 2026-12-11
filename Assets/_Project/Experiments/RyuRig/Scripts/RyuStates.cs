using System;
using UnityEngine;

namespace JLPTQuest.Experiments
{
    public enum RyuState { Idle, Talk, LookAround, Attack, Hurt, Cheer, Worried, Sleepy }

    /*
        Plays one state at a time on the rig, so each animation can be watched on its own.
        Attack, Hurt and Cheer play once and drop back to Idle (or repeat when Loop One-Shots is ticked),
        the rest loop. Switching crossfades for a moment so nothing pops. Blinks run on their own.
        Change State in the Inspector during play, or use the buttons in the test scene.
    */
    public class RyuStates : MonoBehaviour, ICompanionMotion
    {
        [SerializeField] private RyuRig rig;
        [SerializeField] private RyuState state = RyuState.Idle;
        [SerializeField] private bool loopOneShots;
        [SerializeField, Range(0.25f, 2f)] private float speed = 1f;
        [SerializeField] private float fadeSeconds = 0.18f;

        public event Action<RyuState> Changed;

        private RyuState playing = RyuState.Idle;
        private float time;
        private float fade = 1f;
        private RigPose from = RigPose.Rest;
        private float nextBlink = 2f;
        private float blinkTime = -1f;
        private float gap = -1f; //Rest between repeats of a looped one-shot

        public RyuState Current => playing;
        public bool LoopOneShots { get => loopOneShots; set => loopOneShots = value; }

        public static bool IsOneShot(RyuState s) => s == RyuState.Attack || s == RyuState.Hurt || s == RyuState.Cheer;

        public static float Length(RyuState s)
        {
            switch (s)
            {
                case RyuState.Attack: return 1.0f;
                case RyuState.Hurt: return 0.95f;
                case RyuState.Cheer: return 1.5f;
                default: return 0f;
            }
        }

        void Start()
        {
            Play(state);
        }

        //Inspector changes during play switch straight away
        void OnValidate()
        {
            if (Application.isPlaying && isActiveAndEnabled && state != playing) Play(state);
        }

        private RyuState resting = RyuState.Idle;

        public void SetPose(CompanionPose pose)
        {
            switch (pose)
            {
                case CompanionPose.Attack: Play(RyuState.Attack); break;
                case CompanionPose.Hurt: Play(RyuState.Hurt); break;
                case CompanionPose.Cheer: Play(RyuState.Cheer); break;
                default:
                    resting = pose == CompanionPose.Worried ? RyuState.Worried : RyuState.Idle;
                    if (!IsOneShot(playing)) Play(resting);
                    break;
            }
        }

        public void Play(RyuState next)
        {
            from = rig != null ? rig.Pose : RigPose.Rest;
            playing = next;
            state = next;
            time = 0f;
            fade = 0f;
            gap = -1f;
            Changed?.Invoke(next);
        }

        void Update()
        {
            if (rig == null) return;
            float dt = Time.deltaTime * speed;
            time += dt;
            fade = Mathf.Min(1f, fade + dt / Mathf.Max(0.01f, fadeSeconds));

            if (IsOneShot(playing) && time >= Length(playing))
            {
                if (!loopOneShots) Play(resting);
                else if (gap < 0f) gap = 0.5f;
            }

            RigPose target;
            if (gap >= 0f)
            {
                //Holding Idle between repeats, then go again
                target = IdlePose(time);
                gap -= dt;
                if (gap < 0f) { RyuState again = playing; Play(again); }
            }
            else target = Evaluate(playing, time);

            target.eyeOpen *= Blink(dt, playing);
            rig.Pose = RigPose.Lerp(from, target, Ease(fade));
        }

        //Quick blink every few seconds, skipped when the eyes are doing something else
        private float Blink(float dt, RyuState s)
        {
            if (s == RyuState.Hurt || s == RyuState.Cheer || s == RyuState.Sleepy) return 1f;
            nextBlink -= dt;
            if (blinkTime < 0f && nextBlink <= 0f)
            {
                blinkTime = 0f;
                nextBlink = UnityEngine.Random.Range(2.2f, 5.5f);
            }
            if (blinkTime < 0f) return 1f;
            blinkTime += dt;
            const float length = 0.16f;
            if (blinkTime >= length) { blinkTime = -1f; return 1f; }
            float k = blinkTime / length;
            return Mathf.Abs(1f - 2f * k); //Down and up again
        }

        private static float Ease(float t) => t * t * (3f - 2f * t);
        private static float Phase(float t, float start, float end) => Mathf.Clamp01((t - start) / (end - start));

        public static RigPose Evaluate(RyuState s, float t)
        {
            switch (s)
            {
                case RyuState.Talk: return TalkPose(t);
                case RyuState.LookAround: return LookPose(t);
                case RyuState.Attack: return AttackPose(t);
                case RyuState.Hurt: return HurtPose(t);
                case RyuState.Cheer: return CheerPose(t);
                case RyuState.Worried: return WorriedPose(t);
                case RyuState.Sleepy: return SleepyPose(t);
                default: return IdlePose(t);
            }
        }

        //Breathing, a slow drift of the head, a happy face
        public static RigPose IdlePose(float t)
        {
            RigPose p = RigPose.Rest;
            p.breath = 0.5f + 0.5f * Mathf.Sin(t * 1.6f);
            p.angleX = 0.15f * Mathf.Sin(t * 0.35f);
            p.angleY = 0.08f * Mathf.Sin(t * 0.5f + 1f);
            p.angleZ = 0.1f * Mathf.Sin(t * 0.3f);
            return p;
        }

        //Mouth flaps in syllables with little pauses, small nods
        private static RigPose TalkPose(float t)
        {
            RigPose p = IdlePose(t);
            float words = Mathf.PerlinNoise(t * 0.6f, 3f) > 0.32f ? 1f : 0f;
            float syllable = Mathf.Clamp01(Mathf.PerlinNoise(t * 7f, 0f) * 1.6f - 0.3f);
            p.mouthOpen = syllable * words;
            p.angleY += 0.12f * Mathf.Sin(t * 4.5f) * words;
            p.angleX = 0.25f * Mathf.Sin(t * 0.8f);
            p.angleZ += 0.08f * Mathf.Sin(t * 2.1f);
            return p;
        }

        //Left, hold, right, hold, back to the middle. The hair lags behind on its spring
        private static RigPose LookPose(float t)
        {
            RigPose p = IdlePose(t);
            float c = t % 6f;
            float x;
            if (c < 0.6f) x = -Ease(c / 0.6f);
            else if (c < 2f) x = -1f;
            else if (c < 2.9f) x = Mathf.Lerp(-1f, 1f, Ease((c - 2f) / 0.9f));
            else if (c < 4.5f) x = 1f;
            else if (c < 5.2f) x = Mathf.Lerp(1f, 0f, Ease((c - 4.5f) / 0.7f));
            else x = 0f;
            p.angleX = x;
            p.angleY = -0.15f * Mathf.Abs(x);
            p.angleZ = 0.2f * x;
            p.tailWag = 1.6f;
            return p;
        }

        //Wind up (lean back, brush up), strike (lunge right, brush down, shout), recover
        private static RigPose AttackPose(float t)
        {
            RigPose rest = IdlePose(t);
            RigPose wind = rest;
            wind.bodyAngle = -0.7f; wind.brushSwing = 0.85f; wind.offset = new Vector2(-12f, 0f);
            wind.squash = -0.04f; wind.angleX = -0.2f; wind.eyeOpen = 0.72f; wind.mouthForm = 0f;
            RigPose strike = rest;
            strike.bodyAngle = 1f; strike.brushSwing = -1f; strike.offset = new Vector2(48f, 4f);
            strike.squash = 0.03f; strike.angleX = 0.75f; strike.angleY = 0.1f; strike.mouthOpen = 0.75f; strike.mouthForm = 0f;

            if (t < 0.25f) return RigPose.Lerp(rest, wind, Ease(Phase(t, 0f, 0.25f)));
            if (t < 0.4f)
            {
                float k = Phase(t, 0.25f, 0.4f);
                return RigPose.Lerp(wind, strike, k * k);
            }
            return RigPose.Lerp(strike, rest, Ease(Phase(t, 0.4f, 1f)));
        }

        //Flinch back with eyes squeezed shut, shake, a red flash, recover
        private static RigPose HurtPose(float t)
        {
            RigPose rest = IdlePose(t);
            RigPose hit = rest;
            hit.offset = new Vector2(-30f, 2f); hit.bodyAngle = -0.9f; hit.angleZ = -0.6f; hit.angleY = 0.2f;
            hit.eyeOpen = 0f; hit.mouthOpen = 0.45f; hit.mouthForm = -1f; hit.squash = -0.03f;
            hit.tint = new Color(1f, 0.6f, 0.55f);

            RigPose p;
            if (t < 0.08f) p = RigPose.Lerp(rest, hit, Phase(t, 0f, 0.08f));
            else if (t < 0.55f)
            {
                p = hit;
                float decay = 1f - Phase(t, 0.08f, 0.55f);
                p.offset.x += Mathf.Sin(t * 55f) * 8f * decay;
                p.tint = Color.Lerp(Color.white, hit.tint, decay);
            }
            else
            {
                RigPose after = hit;
                after.tint = Color.white;
                p = RigPose.Lerp(after, rest, Ease(Phase(t, 0.55f, 0.95f)));
            }
            return p;
        }

        //Two hops with squash and stretch, happy eyes, brush up
        private static RigPose CheerPose(float t)
        {
            RigPose p = IdlePose(t);
            p.eyeSmile = 1f; p.mouthOpen = 0.8f; p.mouthForm = 1f; p.brushSwing = 0.5f; p.angleY = -0.2f;
            p.angleZ = 0.3f * Mathf.Sin(t * 8f);
            float hop = (t % 0.7f) / 0.7f;
            if (t < 1.4f)
            {
                if (hop < 0.15f) p.squash = -0.06f * Mathf.Sin(hop / 0.15f * Mathf.PI); //Crouch to jump
                else
                {
                    float air = Phase(hop, 0.15f, 0.95f);
                    p.offset.y = -42f * Mathf.Sin(air * Mathf.PI);
                    p.squash = 0.05f * Mathf.Sin(air * Mathf.PI) - (air > 0.9f ? 0.05f : 0f);
                }
            }
            //Ease out of the pose at the very end
            float settle = Phase(t, 1.35f, 1.5f);
            return RigPose.Lerp(p, IdlePose(t), Ease(settle));
        }

        //Looking down, half-lidded, frowning, a nervous tremble and quick breaths
        private static RigPose WorriedPose(float t)
        {
            RigPose p = IdlePose(t);
            p.angleY = 0.35f; p.angleX = -0.15f + 0.05f * Mathf.Sin(t * 0.7f); p.angleZ = -0.15f;
            p.eyeOpen = 0.85f; p.worry = 1f; p.mouthForm = -1f; p.mouthOpen = 0.05f;
            p.breath = 0.5f + 0.5f * Mathf.Sin(t * 3.2f);
            p.offset.x = 1.2f * Mathf.Sin(t * 31f);
            p.brushSwing = 0.1f;
            p.tailWag = 0.4f;
            return p;
        }

        //Head droops, eyes drift shut, snaps awake, slow deep breaths
        private static RigPose SleepyPose(float t)
        {
            RigPose p = IdlePose(t);
            float c = t % 4.2f;
            float droop = c < 3.2f ? Ease(c / 3.2f) : 1f - Ease(Phase(c, 3.2f, 3.45f));
            p.angleY = 0.65f * droop;
            p.angleZ = 0.35f * droop;
            p.eyeOpen = c < 3.2f ? Mathf.Lerp(0.38f, 0f, droop) : Mathf.Lerp(0.95f, 0.38f, Phase(c, 3.45f, 4.2f));
            p.breath = 0.5f + 0.5f * Mathf.Sin(t * 1.0f);
            p.mouthOpen = 0.12f; p.mouthForm = 0f;
            p.tailWag = 0.3f;
            return p;
        }
    }
}
