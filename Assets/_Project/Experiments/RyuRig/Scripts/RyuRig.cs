using System.Collections.Generic;
using UnityEngine;

namespace JLPTQuest.Experiments
{
    /*
        Where things are in a rig's art, in art pixels (x right, y down). The defaults fit the first cut
        (683x660 battle art); the Gemini rig loads its own from rig.json when the test scene is built.
    */
    [System.Serializable]
    public class RigLandmarks
    {
        public Vector2 neck = new Vector2(380f, 240f); //Head tilts around this
        public Vector2 faceCentre = new Vector2(382f, 175f);
        public float faceRadius = 60f; //How far the face bulges out from its centre on a turn
        public Vector2 hip = new Vector2(390f, 640f); //Leans pivot here
        public Vector2 feet = new Vector2(390f, 660f); //Squash and stretch pivot here
        public Vector2 tailRoot = new Vector2(212f, 470f);
        public float tailLength = 260f;
        public Vector2 hand = new Vector2(508f, 352f); //The brush turns around this
        public bool floatingBrush; //The brush hovers beside her instead of being held
        public Vector2 mouthCentre = new Vector2(384f, 207f);
        public float lidL = 172f, lidR = 187f; //Lower lid lines, used when there are no half-closed eyes
        public float hairTop = 125f, hairLength = 115f; //Hair swings more toward its tips
        public float chestBottom = 430f, chestSpan = 190f; //Breathing lifts the chest above this
        public float bodyCentreX = 380f;
        public float sleeveTop = 420f, sleeveLength = 240f;
        public Vector2 sleeveLeft = new Vector2(320f, 210f); //x where the left sleeve starts to swing, and where it swings fully
        public Vector2 sleeveRight = new Vector2(470f, 545f);
    }

    /*
        A Live2D-style rig built in Unity, no Cubism: flat art cut into layers, each layer bent as a grid.
        The pose (head angles, breath, eyes, mouth, brush...) comes from RyuStates. The rig turns it into
        movement point by point, the way Cubism's deformers do:
        - the head turns by sliding its layers at different depths (eyes and mouth most, back hair least) and bulging the face
        - breathing lifts the shoulders, the body leans from the hips, squash and stretch pivot on the feet
        - hair, tail and sleeves swing on springs, so they lag behind the motion and settle
        - the brush pivots on the hand, or floats and bobs beside her
        - eyes and mouths crossfade between drawings (open, half, closed, happy, worried...)
        Positions come from the landmarks, in art pixels.
    */
    public class RyuRig : MonoBehaviour
    {
        [SerializeField] private List<RigPart> parts = new List<RigPart>();
        [SerializeField, Range(0f, 2f)] private float swayStrength = 1f;
        [SerializeField] private RigLandmarks marks = new RigLandmarks();

        private RigPose pose = RigPose.Rest;
        private Spring hair, tail, sleeves;
        private float lastHeadX, lastBodyX;
        private bool hasLast;
        private bool hasHalfEyes, hasWorriedEyes, hasGrin, hasBackHair;

        public RigPose Pose { get => pose; set => pose = value; }
        public RigLandmarks Marks => marks;

        private struct Spring
        {
            public float value, velocity;

            public void Step(float target, float stiffness, float damping, float dt)
            {
                velocity += (-(value - target) * stiffness - velocity * damping) * dt;
                value += velocity * dt;
            }
        }

        void OnEnable()
        {
            hasHalfEyes = hasWorriedEyes = hasGrin = hasBackHair = false;
            foreach (RigPart part in parts)
            {
                if (part == null) continue;
                part.Rig = this;
                bool eye = part.Role == RigRole.EyeL || part.Role == RigRole.EyeR;
                if (eye && part.Variant == RigVariant.Half) hasHalfEyes = true;
                if (eye && part.Variant == RigVariant.Worried) hasWorriedEyes = true;
                if (part.Role == RigRole.Mouth && part.Variant == RigVariant.Grin) hasGrin = true;
                if (part.Role == RigRole.BackHair) hasBackHair = true;
            }
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            StepPhysics(dt);

            //Each eye or mouth drawing is laid over the ones before it. Dividing its weight by the running
            //total makes the stack add up to a true blend, so the blank face never shows through mid-fade
            float sumL = 0f, sumR = 0f, sumMouth = 0f;
            foreach (RigPart part in parts)
            {
                if (part == null) continue;
                part.Rig = this;
                float alpha = 1f;
                switch (part.Role)
                {
                    case RigRole.EyeL: alpha = Stack(ref sumL, Weight(part)); break;
                    case RigRole.EyeR: alpha = Stack(ref sumR, Weight(part)); break;
                    case RigRole.Mouth: alpha = Stack(ref sumMouth, Weight(part)); break;
                }
                Color c = pose.tint;
                c.a = alpha;
                part.color = c;
                part.SetVerticesDirty();
            }
        }

        private static float Stack(ref float sum, float weight)
        {
            sum += weight;
            return sum > 0.0001f ? weight / sum : 0f;
        }

        //Hair, tail and sleeves are pushed the opposite way the head and body move, plus a little breeze
        private void StepPhysics(float dt)
        {
            if (dt <= 0f) return;
            float headX = pose.angleX * 6f + pose.offset.x + pose.angleZ * 4f + pose.bodyAngle * 10f;
            float bodyX = pose.offset.x + pose.bodyAngle * 12f;
            if (!hasLast) { lastHeadX = headX; lastBodyX = bodyX; hasLast = true; }
            float headVelocity = (headX - lastHeadX) / dt;
            float bodyVelocity = (bodyX - lastBodyX) / dt;
            lastHeadX = headX;
            lastBodyX = bodyX;

            float t = Time.time;
            float breeze = Mathf.Sin(t * 0.9f) * 0.25f + Mathf.Sin(t * 2.3f + 1f) * 0.1f;
            hair.Step(-headVelocity * 0.012f + breeze, 60f, 7f, dt);
            tail.Step(-bodyVelocity * 0.01f + breeze * 0.5f, 25f, 4f, dt);
            sleeves.Step(-bodyVelocity * 0.012f + breeze * 0.6f, 40f, 6f, dt);
            hair.value = Mathf.Clamp(hair.value, -2.5f, 2.5f);
            tail.value = Mathf.Clamp(tail.value, -2.5f, 2.5f);
            sleeves.value = Mathf.Clamp(sleeves.value, -2.5f, 2.5f);
        }

        //How much of each eye and mouth drawing the pose asks for, like Cubism's opacity keys
        private float Weight(RigPart part)
        {
            float smile = Mathf.Clamp01(pose.eyeSmile);
            float talk = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.4f, pose.mouthOpen));
            float frown = Mathf.Clamp01(-pose.mouthForm);
            switch (part.Role)
            {
                case RigRole.EyeL:
                case RigRole.EyeR:
                {
                    float open, half;
                    if (hasHalfEyes)
                    {
                        open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.85f, pose.eyeOpen));
                        half = (1f - open) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.35f, pose.eyeOpen));
                    }
                    else
                    {
                        open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.32f, pose.eyeOpen));
                        half = 0f;
                    }
                    float worry = hasWorriedEyes ? Mathf.Clamp01(pose.worry) : 0f;
                    switch (part.Variant)
                    {
                        case RigVariant.Happy: return smile;
                        case RigVariant.Half: return half * (1f - smile);
                        case RigVariant.Closed: return (1f - open - half) * (1f - smile);
                        case RigVariant.Worried: return open * (1f - smile) * worry;
                        default: return open * (1f - smile) * (1f - worry);
                    }
                }
                case RigRole.Mouth:
                {
                    float grin = hasGrin ? smile : 0f;
                    switch (part.Variant)
                    {
                        case RigVariant.Open: return talk * (1f - grin);
                        case RigVariant.Grin: return talk * grin;
                        case RigVariant.Frown: return (1f - talk) * frown;
                        default: return (1f - talk) * (1f - frown);
                    }
                }
                default:
                    return 1f;
            }
        }

        private static bool IsHead(RigRole role)
        {
            return role == RigRole.Face || role == RigRole.Hair || role == RigRole.BackHair || role == RigRole.Horns
                || role == RigRole.EyeL || role == RigRole.EyeR || role == RigRole.Mouth;
        }

        //Where a point of a layer goes for the current pose, as an offset in art pixels
        public Vector2 Offset(RigPart part, Vector2 p)
        {
            Vector2 q = p;
            RigRole role = part.Role;

            if (IsHead(role)) q = Head(part, q);
            else if (role == RigRole.Body) q = Body(q);
            else if (role == RigRole.Tail) q = Tail(q);
            else if (role == RigRole.Brush) q = Brush(q);

            //The whole figure: lean from the hips, squash on the feet, then move
            q = Rotate(q, marks.hip, pose.bodyAngle * 5f);
            q.y = marks.feet.y + (q.y - marks.feet.y) * (1f + pose.squash);
            q.x = marks.feet.x + (q.x - marks.feet.x) * (1f - pose.squash * 0.5f);
            q += pose.offset;
            return q - p;
        }

        private Vector2 Head(RigPart part, Vector2 p)
        {
            Vector2 q = p;
            RigRole role = part.Role;

            //Without a half-closed drawing, the open eye squashes down onto the lower lid
            if (!hasHalfEyes && (role == RigRole.EyeL || role == RigRole.EyeR) && part.Variant == RigVariant.Normal)
            {
                float lid = role == RigRole.EyeL ? marks.lidL : marks.lidR;
                q.y = lid + (q.y - lid) * Mathf.Max(0.12f, pose.eyeOpen);
            }
            //Open mouths open from their middle
            if (role == RigRole.Mouth && (part.Variant == RigVariant.Open || part.Variant == RigVariant.Grin))
                q.y = marks.mouthCentre.y + (q.y - marks.mouthCentre.y) * (0.35f + 0.65f * Mathf.Clamp01(pose.mouthOpen));

            //Depth: things nearer the viewer slide further when the head turns
            float depth;
            switch (role)
            {
                case RigRole.EyeL:
                case RigRole.EyeR: depth = 8f; break;
                case RigRole.Mouth: depth = 9f; break;
                case RigRole.Face: depth = 5f; break;
                case RigRole.Horns: depth = 6.5f; break;
                case RigRole.BackHair: depth = 2.5f; break;
                default: depth = hasBackHair || FrontHair(p) ? 6.5f : 2.5f; break;
            }
            float bulge = Mathf.Clamp01(1f - Vector2.Distance(p, marks.faceCentre) / marks.faceRadius);
            if (role == RigRole.Face) depth += 4f * bulge;
            q.x += pose.angleX * depth;
            q.y += pose.angleY * depth * 0.7f;

            //Hair tips swing, the roots stay put. Back hair hangs a little looser
            if (role == RigRole.Hair || role == RigRole.BackHair)
            {
                float hang = Mathf.Pow(Mathf.Clamp01((p.y - marks.hairTop) / marks.hairLength), 1.5f);
                float reach = role == RigRole.BackHair ? 8.5f : 7f;
                q.x += hair.value * reach * hang * swayStrength;
                q.y -= Mathf.Abs(hair.value) * 1.2f * hang * swayStrength;
            }

            //Tilt around the neck, and follow the shoulders when breathing
            q = Rotate(q, marks.neck, pose.angleZ * 7f);
            q.y -= pose.breath * 2.2f;
            return q;
        }

        //The first cut has all the hair in one layer, so the part over the face counts as front hair
        private static bool FrontHair(Vector2 p)
        {
            return p.x > 330f && p.x < 440f && p.y > 100f;
        }

        private Vector2 Body(Vector2 p)
        {
            Vector2 q = p;
            //Breathing lifts the chest and shoulders, most at the top
            float chest = Mathf.Clamp01((marks.chestBottom - p.y) / marks.chestSpan);
            q.y -= pose.breath * 3f * chest;
            q.x += (p.x - marks.bodyCentreX) / 140f * pose.breath * 1.2f * chest;

            //Both big sleeves hang and swing from the elbow down
            float low = Mathf.Pow(Mathf.Clamp01((p.y - marks.sleeveTop) / marks.sleeveLength), 1.6f);
            float left = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(marks.sleeveLeft.x, marks.sleeveLeft.y, p.x));
            float right = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(marks.sleeveRight.x, marks.sleeveRight.y, p.x));
            q.x += sleeves.value * 7f * low * (left + right) * swayStrength;
            return q;
        }

        //An idle wave that runs from the root to the tip, plus the spring
        private Vector2 Tail(Vector2 p)
        {
            float d = Vector2.Distance(p, marks.tailRoot);
            float reach = Mathf.Pow(Mathf.Clamp01(d / marks.tailLength), 1.3f);
            float phase = Time.time * 1.7f - d * 0.018f;
            Vector2 q = p;
            q.x += (Mathf.Sin(phase) * 7f * pose.tailWag + tail.value * 10f) * reach * swayStrength;
            q.y += Mathf.Cos(phase) * 4f * pose.tailWag * reach * swayStrength;
            q.y -= pose.breath * 1.5f * Mathf.Clamp01((marks.tailRoot.y - p.y) / 200f);
            return q;
        }

        //A held brush turns on the hand. A floating one bobs, sways, and rises as it winds up
        private Vector2 Brush(Vector2 p)
        {
            if (!marks.floatingBrush)
            {
                Vector2 held = Rotate(p, marks.hand, -pose.brushSwing * 28f);
                held.y -= pose.breath * 1.5f;
                return held;
            }
            float t = Time.time;
            Vector2 q = Rotate(p, marks.hand, -pose.brushSwing * 32f + Mathf.Sin(t * 0.9f) * 3f);
            q.y += Mathf.Sin(t * 1.4f) * 6f - pose.brushSwing * 24f;
            return q;
        }

        //Art space has y pointing down, so a positive angle turns clockwise on screen
        private static Vector2 Rotate(Vector2 p, Vector2 pivot, float degrees)
        {
            if (Mathf.Abs(degrees) < 0.0001f) return p;
            float a = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            Vector2 d = p - pivot;
            return pivot + new Vector2(d.x * cos - d.y * sin, d.x * sin + d.y * cos);
        }

        public void SetParts(List<RigPart> newParts)
        {
            parts = newParts;
            OnEnable();
        }
    }
}
