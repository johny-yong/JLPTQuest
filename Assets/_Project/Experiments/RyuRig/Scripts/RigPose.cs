using UnityEngine;

namespace JLPTQuest.Experiments
{
    /*
        Every slider the rig has, like Live2D parameters. States write a pose, the rig reads it.
        Angles and swings run -1..1, opens run 0..1, offset is in art pixels (x right, y down).
    */
    [System.Serializable]
    public struct RigPose
    {
        public float angleX; //Head turn, + looks right (toward the enemy)
        public float angleY; //Head nod, + looks down
        public float angleZ; //Head tilt, + tilts right
        public float bodyAngle; //Lean from the hips, + leans right
        public float breath; //0 out, 1 in
        public float eyeOpen; //0 shut, 1 open
        public float eyeSmile; //1 swaps in happy ^ ^ eyes
        public float worry; //1 swaps in worried eyes and brows, when the rig has them
        public float mouthOpen;
        public float mouthForm; //-1 frown, 1 smile
        public float brushSwing; //+ raises the brush back, - swings it forward
        public float squash; //- squashes down, + stretches up
        public float tailWag; //How lively the tail's idle wave is
        public Vector2 offset;
        public Color tint;

        public static RigPose Rest => new RigPose { eyeOpen = 1f, mouthForm = 1f, tailWag = 1f, breath = 0.5f, tint = Color.white };

        public static RigPose Lerp(RigPose a, RigPose b, float t)
        {
            return new RigPose
            {
                angleX = Mathf.Lerp(a.angleX, b.angleX, t),
                angleY = Mathf.Lerp(a.angleY, b.angleY, t),
                angleZ = Mathf.Lerp(a.angleZ, b.angleZ, t),
                bodyAngle = Mathf.Lerp(a.bodyAngle, b.bodyAngle, t),
                breath = Mathf.Lerp(a.breath, b.breath, t),
                eyeOpen = Mathf.Lerp(a.eyeOpen, b.eyeOpen, t),
                eyeSmile = Mathf.Lerp(a.eyeSmile, b.eyeSmile, t),
                worry = Mathf.Lerp(a.worry, b.worry, t),
                mouthOpen = Mathf.Lerp(a.mouthOpen, b.mouthOpen, t),
                mouthForm = Mathf.Lerp(a.mouthForm, b.mouthForm, t),
                brushSwing = Mathf.Lerp(a.brushSwing, b.brushSwing, t),
                squash = Mathf.Lerp(a.squash, b.squash, t),
                tailWag = Mathf.Lerp(a.tailWag, b.tailWag, t),
                offset = Vector2.Lerp(a.offset, b.offset, t),
                tint = Color.Lerp(a.tint, b.tint, t)
            };
        }
    }
}
