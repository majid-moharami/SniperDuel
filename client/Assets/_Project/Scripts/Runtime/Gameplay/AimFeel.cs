using SniperDuel.App;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// How a finger turns the aim. Slow movements are finer than the finger, so a head can be picked out; quick swipes
    /// cross the street in one go. The picture moves only when the finger does: no sway, no drift, no pull.
    /// </summary>
    public static class AimFeel
    {
        /// <param name="screensPerSecond">Speed of the finger in screen heights a second.</param>
        public static float Gain(float screensPerSecond)
        {
            float slow = Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(0.04f, 0.45f, screensPerSecond));
            return screensPerSecond < 1f ? slow : Mathf.Lerp(1f, 1.45f, Mathf.InverseLerp(1f, 2.6f, screensPerSecond));
        }

        /// <summary>Degrees for a drag in pixels. At gain 1 the world stays under the finger at any zoom.</summary>
        public static Vector2 Turn(Vector2 drag, float fov, float screenHeight, float dt)
        {
            if (drag == Vector2.zero) return drag;
            float h = Mathf.Max(1f, screenHeight);
            return drag * (fov / h * GameSettings.AimSpeed * Gain(drag.magnitude / h / Mathf.Max(dt, 0.001f)));
        }

        /// <summary>
        /// The aim gets a little heavier on a rival who is in plain sight, which makes up for a thumb being less exact
        /// than a mouse. It never moves the aim, and tells nothing about somebody behind cover.
        /// </summary>
        public static float Hold(Vector3 eye, Vector3 dir, CharacterAvatar rival)
        {
            if (rival == null || !rival.gameObject.activeInHierarchy) return 1f;
            return Mathf.Min(On(rival.HeadPosition), On(rival.ChestPosition));

            float On(Vector3 at)
            {
                Vector3 to = at - eye;
                float off = Vector3.Cross(dir.normalized, to).magnitude;    // metres beside the target
                if (off > 0.7f || Vector3.Dot(dir, to) < 0f || Physics.Linecast(eye, at, Layers.CoverMask, QueryTriggerInteraction.Ignore)) return 1f;
                return Mathf.Lerp(0.65f, 1f, Mathf.InverseLerp(0.25f, 0.7f, off));
            }
        }
    }
}
