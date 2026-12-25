using System;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// Where the hands go on a rifle, in gun space (+Z to the target, +Y up). Every rifle has its own; the numbers are
    /// surfaces of the model, so palms lie on it and fingers close around it.
    /// </summary>
    public struct GunHold
    {
        public Vector3 Grip;        // middle of the pistol grip, at the height of the middle finger
        public float GripWide;      // half its width
        public float GripDeep;      // half its depth
        public float GripLean;      // degrees the grip leans back
        public Vector3 TriggerAt;   // where the pad of the first finger rests
        public Vector3 Fore;        // middle of the fore-end's underside, where the other palm lies
        public float ForeWide;      // half its width

        public static readonly GunHold Standard = new GunHold
        {
            Grip = new Vector3(0f, -0.011f, -0.0575f), GripWide = 0.0118f, GripDeep = 0.0185f, GripLean = 0f, TriggerAt = new Vector3(0.001f, 0.021f, 0.002f),
            Fore = new Vector3(0f, 0.047f, 0.245f), ForeWide = 0.029f,
        };
    }

    /// <summary>
    /// One arm with its hand. The rig's own axes don't matter: directions are measured from the knuckles, and fingers
    /// bend from the straight pose they have in the prefab.
    /// </summary>
    public sealed class Arm
    {
        static readonly string[] Fingers = { "index", "middle", "ring", "pinky" };

        public readonly Transform Upper, Lower, Hand;
        readonly Transform[][] fingers = new Transform[4][];
        readonly Transform[] thumb = new Transform[3];
        readonly Quaternion[][] straight = new Quaternion[4][];
        readonly Quaternion[] thumbRest = new Quaternion[3];
        readonly Quaternion frame;          // from (thumb side = up, fingers = forward) to the hand bone's axes
        readonly Vector3 knuckle;           // of the middle finger, in the hand's space
        readonly float side;                // 1 right, -1 left
        public readonly bool Ready;

        public Arm(Transform root, string s)
        {
            Transform Bone(string n) => Array.Find(root.GetComponentsInChildren<Transform>(true), t => t.name == n);
            side = s == "r" ? 1f : -1f;
            Upper = Bone("upperarm_" + s);
            Lower = Bone("lowerarm_" + s);
            Hand = Bone("hand_" + s);
            if (Upper == null || Lower == null || Hand == null) return;
            for (int f = 0; f < 4; f++)
            {
                fingers[f] = new Transform[3];
                straight[f] = new Quaternion[3];
                for (int i = 0; i < 3; i++)
                {
                    fingers[f][i] = Bone($"{Fingers[f]}_0{i + 1}_{s}");
                    if (fingers[f][i] == null) return;
                    straight[f][i] = fingers[f][i].localRotation;
                }
            }
            for (int i = 0; i < 3; i++)
            {
                thumb[i] = Bone($"thumb_0{i + 1}_{s}");
                if (thumb[i] == null) return;
                thumbRest[i] = thumb[i].localRotation;
            }
            knuckle = Hand.InverseTransformPoint(fingers[1][0].position);
            Vector3 along = knuckle.normalized, up = Hand.InverseTransformPoint(fingers[0][0].position) - Hand.InverseTransformPoint(fingers[3][0].position);
            frame = Quaternion.LookRotation(along, up);
            Ready = true;
        }

        /// <summary>Hand rotation for fingers pointing along <paramref name="point"/> and the thumb side towards <paramref name="thumbSide"/>.</summary>
        public Quaternion Facing(Vector3 point, Vector3 thumbSide) => Quaternion.LookRotation(point, thumbSide) * Quaternion.Inverse(frame);

        /// <summary>Wrist position that puts the middle knuckle on a point.</summary>
        public Vector3 WristFor(Vector3 knuckleAt, Quaternion hand) => knuckleAt - hand * Vector3.Scale(knuckle, Hand.lossyScale);

        /// <summary>Middle of a closed fist.</summary>
        public Vector3 PalmPoint(float depth)
        {
            Quaternion b = Hand.rotation * frame;
            Vector3 palm = Vector3.Cross(b * Vector3.forward, b * Vector3.up) * side;
            return Hand.TransformPoint(knuckle * 0.92f) + palm * depth;
        }

        /// <summary>Bends shoulder and elbow so the wrist gets to a point. The elbow keeps its side, pulled towards a hint.</summary>
        public void Reach(Vector3 to, Quaternion hand, float weight, Vector3 elbowHint = default)
        {
            if (weight <= 0f) return;
            Quaternion goal = Quaternion.Slerp(Hand.rotation, hand, weight);
            Limb(Upper, Lower, Hand, Vector3.Lerp(Hand.position, to, weight), elbowHint);
            Hand.rotation = goal;
        }

        /// <summary>Two-bone chain; the end keeps its rotation.</summary>
        public static void Limb(Transform a, Transform b, Transform c, Vector3 to, Vector3 hint = default)
        {
            Quaternion end = c.rotation;
            float upper = Vector3.Distance(a.position, b.position), lower = Vector3.Distance(b.position, c.position);
            Vector3 dir = to - a.position;
            float d = Mathf.Clamp(dir.magnitude, Mathf.Abs(upper - lower) + 0.01f, (upper + lower) * 0.997f);
            dir.Normalize();
            Vector3 joint = Vector3.ProjectOnPlane((b.position - a.position).normalized + hint, dir).normalized;
            float cos = Mathf.Clamp((upper * upper + d * d - lower * lower) / (2f * upper * d), -1f, 1f);
            Vector3 bend = dir * (cos * upper) + joint * (Mathf.Sqrt(1f - cos * cos) * upper);
            to = a.position + dir * d;
            a.rotation = Quaternion.FromToRotation(b.position - a.position, bend) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, to - b.position) * b.rotation;
            c.rotation = end;
        }

        // ---------------------------------------------------------------- fingers

        const float Skin = 0.0085f; // half the thickness of a finger
        static readonly float[] Splay = { -5f, 7f, 14f, 20f }; // what brings the spread fingers of the bind pose side by side
        readonly Quaternion[,] held = new Quaternion[5, 3];
        object heldFor;

        Vector3 Along => Hand.rotation * frame * Vector3.forward;
        Vector3 ThumbSide => Hand.rotation * frame * Vector3.up;
        Vector3 Palm => Vector3.Cross(Along, ThumbSide) * side;

        /// <summary>
        /// Works out how the fingers lie on something, once per thing held. The hand is put in place, every finger is
        /// closed joint by joint until it touches, and the result is kept.
        /// </summary>
        public void Learn(object key, Vector3 wrist, Quaternion hand, Action shape)
        {
            if (Equals(heldFor, key)) return;
            heldFor = key;
            Vector3 p = Hand.position;
            Quaternion q = Hand.rotation;
            var was = new Quaternion[5, 3];
            for (int f = 0; f < 5; f++) for (int i = 0; i < 3; i++) { was[f, i] = Bone(f, i).localRotation; Bone(f, i).localRotation = f < 4 ? straight[f][i] : thumbRest[i]; }
            Hand.SetPositionAndRotation(wrist, hand);
            shape();
            for (int f = 0; f < 5; f++) for (int i = 0; i < 3; i++) { held[f, i] = Bone(f, i).localRotation; Bone(f, i).localRotation = was[f, i]; }
            Hand.SetPositionAndRotation(p, q);
        }

        /// <summary>Joints of a finger in gun space, for checking.</summary>
        public string Trace(int f, Vector3 gun, Quaternion rot)
        {
            string s = "";
            for (int i = 0; i < 3; i++) s += (Quaternion.Inverse(rot) * (Bone(f, i).position - gun) * 1000f).ToString("F0") + " ";
            return s + (Quaternion.Inverse(rot) * (Bone(f, 2).position + Bone(f, 2).up * 0.026f - gun) * 1000f).ToString("F0");
        }

        Transform Bone(int f, int i) => f < 4 ? fingers[f][i] : thumb[i];

        /// <summary>Fingers as learned, blended over what the clip does.</summary>
        public void Grasp(float weight)
        {
            for (int f = 0; f < 5; f++) for (int i = 0; i < 3; i++) Bone(f, i).localRotation = Quaternion.Slerp(Bone(f, i).localRotation, held[f, i], weight);
        }

        static float Length(int f, int i, Transform a, Transform next) => next != null ? Vector3.Distance(a.position, next.position) : f == 3 ? 0.02f : 0.026f;

        /// <param name="distance">How far a point is from the surface of the thing held.</param>
        /// <param name="spread">Degrees the finger leans towards the thumb side.</param>
        /// <returns>Degrees every joint was bent.</returns>
        public Vector3 Wrap(int f, Func<Vector3, float> distance, float spread, float max0 = 88f, float max1 = 108f, float max2 = 84f)
        {
            spread += Splay[f];
            fingers[f][0].rotation = Quaternion.AngleAxis(spread, Vector3.Cross(Along, ThumbSide)) * fingers[f][0].rotation;
            Vector3 bent = Vector3.zero;
            for (int i = 0; i < 3; i++)
            {
                Transform bone = fingers[f][i], next = i < 2 ? fingers[f][i + 1] : null;
                float len = Length(f, i, bone, next), max = i == 0 ? max0 : i == 1 ? max1 : max2;
                Vector3 axis = Vector3.Cross(Along, Palm);
                for (float a = 0f; a < max; a += 2f, bent[i] = a)
                {
                    var before = bone.rotation;
                    bone.rotation = Quaternion.AngleAxis(2f, axis) * before;
                    Vector3 to = next != null ? next.position - bone.position : bone.up * len;
                    bool touch = false;
                    for (int k = 1; k <= 4 && !touch; k++) touch = distance(bone.position + to * (k / 4f)) < (k == 1 ? Skin - 0.006f : Skin - 0.0015f); // the joint itself may press in
                    if (!touch) continue;
                    bone.rotation = before;
                    break;
                }
            }
            return bent;
        }

        /// <summary>Bends a finger like its neighbour.</summary>
        public void Follow(int f, Vector3 bent, float spread)
        {
            var axis = Vector3.Cross(Along, Palm);
            fingers[f][0].rotation = Quaternion.AngleAxis(spread + Splay[f], Vector3.Cross(Along, ThumbSide)) * fingers[f][0].rotation;
            for (int i = 0; i < 3; i++) fingers[f][i].rotation = Quaternion.AngleAxis(bent[i], axis) * fingers[f][i].rotation;
        }

        /// <summary>Bends a finger so that its pad rests on a point, the knuckles staying on the outside.</summary>
        public void Touch(int f, Vector3 point)
        {
            Transform a = fingers[f][0], b = fingers[f][1], c = fingers[f][2];
            Vector3 axis = Vector3.Cross(Along, Palm);
            Quaternion b0 = b.localRotation, c0 = c.localRotation;
            float best = float.MaxValue, bend = 0f, want = Vector3.Distance(a.position, point);
            void Set(float d)
            {
                b.localRotation = b0;
                c.localRotation = c0;
                b.rotation = Quaternion.AngleAxis(d, axis) * b.rotation;
                c.rotation = Quaternion.AngleAxis(d * 0.6f, axis) * c.rotation;
            }
            Vector3 Tip() => c.position + c.up * 0.019f;
            for (float d = -10f; d <= 100f; d += 2f)
            {
                Set(d);
                float off = Mathf.Abs(Vector3.Distance(a.position, Tip()) - want);
                if (off < best) { best = off; bend = d; }
            }
            Set(bend);
            // Coming in from the side, a little arched.
            a.rotation = Quaternion.FromToRotation(Tip() - a.position, point - a.position) * a.rotation;
        }

        /// <summary>Lays the three bones of the thumb along directions in the world.</summary>
        public void LayThumb(params Vector3[] way)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 now = i < 2 ? thumb[i + 1].position - thumb[i].position : thumb[2].up;
                thumb[i].rotation = Quaternion.FromToRotation(now, way[i]) * thumb[i].rotation;
            }
        }

        /// <summary>An empty fist, the thumb across the fingers.</summary>
        public void Fist()
        {
            Learn("fist", Hand.position, Hand.rotation, () =>
            {
                for (int f = 0; f < 4; f++) Wrap(f, _ => 1f, f == 3 ? 2f : 0f, 78f, 96f, 62f);
                Vector3 l = Along, p = Palm, u = ThumbSide;
                LayThumb(l * 0.75f + p * 0.6f + u * 0.1f, l * 0.55f + p * 0.55f - u * 0.6f, l * 0.05f - p * 0.1f - u);
            });
            Grasp(1f);
        }
    }

    /// <summary>The poses hands take on a rifle.</summary>
    public static class GunGrip
    {
        /// <summary>Right hand around the pistol grip, first finger on the trigger.</summary>
        public static void Trigger(Arm arm, Vector3 gun, Quaternion rot, GunHold h, float weight, Vector3 elbow = default)
        {
            if (!arm.Ready || weight <= 0f) return;
            Quaternion lean = Quaternion.Euler(-h.GripLean, 0f, 0f);
            Vector3 up = lean * Vector3.up;
            // The forearm comes from straight behind, so the grip sits in the web of the thumb and the knuckles on the right.
            Vector3 point = lean * (Quaternion.AngleAxis(20f, Vector3.up) * Vector3.forward);
            Quaternion hand = arm.Facing(rot * point, rot * up);
            Vector3 wrist = arm.WristFor(gun + rot * (h.Grip + lean * new Vector3(h.GripWide + 0.0145f, 0f, -0.008f)), hand);
            arm.Learn(h, wrist, hand, () =>
            {
                var back = Quaternion.Inverse(rot * lean);
                float Surface(Vector3 p)
                {
                    Vector3 q = back * (p - gun) - Quaternion.Inverse(lean) * h.Grip;
                    return Round(q.x, q.z, h.GripWide, h.GripDeep, 0.010f);
                }
                for (int f = 1; f < 4; f++) arm.Wrap(f, Surface, f == 3 ? 3f : f - 1f);
                arm.Touch(0, gun + rot * h.TriggerAt);
                arm.LayThumb(rot * new Vector3(-0.42f, 0.10f, 0.90f), rot * new Vector3(-0.16f, -0.02f, 1f), rot * new Vector3(0.10f, -0.22f, 1f));
            });
            arm.Reach(wrist, hand, weight, elbow != default ? elbow : rot * new Vector3(0.5f, -0.5f, 0f));
            arm.Grasp(weight);
        }

        /// <summary>Left hand under the fore-end: palm up, fingers around one side and the thumb along the other.</summary>
        public static void Support(Arm arm, Vector3 gun, Quaternion rot, GunHold h, float weight)
        {
            if (!arm.Ready || weight <= 0f) return;
            Vector3 point = new Vector3(0.90f, 0.14f, 0.40f).normalized, thumbSide = new Vector3(-0.4f, 0.04f, 0.9f);
            Quaternion hand = arm.Facing(rot * point, rot * thumbSide);
            Vector3 wrist = arm.WristFor(gun + rot * (h.Fore + new Vector3(h.ForeWide * 0.5f + 0.001f, -0.0155f, 0.012f)), hand);
            arm.Learn(h, wrist, hand, () =>
            {
                var back = Quaternion.Inverse(rot);
                float Surface(Vector3 p)
                {
                    Vector3 q = back * (p - gun) - h.Fore;
                    return Round(q.x, q.y - 0.034f, h.ForeWide, 0.034f, 0.006f);
                }
                for (int f = 0; f < 4; f++) arm.Wrap(f, Surface, f == 0 ? -1f : f == 3 ? 3f : f - 1f, 84f, 62f, 40f); // each finger finds the gun itself
                float o = 0.1f + (h.ForeWide - 0.029f) * 42f; // the wider the gun, the further out the thumb
                arm.LayThumb(rot * new Vector3(0.52f - o, 0.45f, 0.72f), rot * new Vector3(0.30f - o, 0.62f, 0.70f), rot * new Vector3(0.22f - o * 0.5f, 0.72f, 0.62f));
            });
            arm.Reach(wrist, hand, weight, rot * new Vector3(-0.35f, -0.8f, 0f));
            arm.Grasp(weight);
        }

        /// <summary>Distance to a bar with rounded corners.</summary>
        static float Round(float x, float y, float hx, float hy, float r)
        {
            float dx = Mathf.Abs(x) - hx + r, dy = Mathf.Abs(y) - hy + r;
            return new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
        }
    }
}
