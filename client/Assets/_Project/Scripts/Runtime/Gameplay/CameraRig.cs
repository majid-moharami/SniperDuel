using SniperDuel.App;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// One camera, three framings: Cover (third person behind your own character), Scope (first person from the
    /// firing step) and Overview (looking at the enemy side while they hide).
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public enum View { Cover, Scope, Overview, Free, Cinema }

        public Camera Camera { get; private set; }
        public View CurrentView { get; private set; } = View.Overview;
        public float TargetFov { get; set; } = 55f;

        /// <summary>Degrees from the top to the bottom of the screen, also while only the round part of the scope is drawn.</summary>
        public float Fov { get; private set; } = 55f;
        float scopeShare = 1f;

        Vector3 desiredPos;
        Quaternion desiredRot;

        public static CameraRig Create()
        {
            var existing = Camera.main;
            GameObject go = existing != null ? existing.gameObject : new GameObject("Main Camera");
            if (existing == null)
            {
                go.tag = "MainCamera";
                go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            var rig = go.GetComponent<CameraRig>();
            if (rig == null) rig = go.AddComponent<CameraRig>();
            rig.Camera = go.GetComponent<Camera>();
            rig.Camera.nearClipPlane = 0.05f;
            rig.Camera.farClipPlane = 320f;
            rig.Camera.clearFlags = CameraClearFlags.Skybox;
            rig.Camera.backgroundColor = new Color(0.55f, 0.7f, 0.85f);
            GraphicsQuality.Use(rig.Camera);
            return rig;
        }

        public void FrameCover(CharacterAvatar self)
        {
            CurrentView = View.Cover;
            Vector3 f = self.Facing;
            Vector3 basePos = self.transform.position;
            // Portrait screens are narrow: keep the character near the centre line, slightly below middle.
            float low = Mathf.InverseLerp(1.8f, 0.6f, self.CurrentHeight);
            desiredPos = new Vector3(basePos.x * 0.9f, 3.0f - 0.5f * low, basePos.z) - f * 4.8f;
            Vector3 look = new Vector3(basePos.x * 0.75f, 0.9f - 0.35f * low, basePos.z) + f * 7f;
            // Something big behind the hero would fill the screen: look over it instead, from higher up and closer.
            Vector3 hero = basePos + Vector3.up * Mathf.Max(0.5f, self.CurrentHeight * 0.75f);
            if (Blocked(hero, desiredPos)) Climb(basePos, hero, f, ref desiredPos, ref look);
            desiredRot = Quaternion.LookRotation(look - desiredPos);
            TargetFov = 58f;
        }

        /// <summary>First view that is free, from the usual height up to almost straight above, then from beside the hero.</summary>
        static void Climb(Vector3 feet, Vector3 hero, Vector3 f, ref Vector3 from, ref Vector3 look)
        {
            foreach (float side in sides)
                for (float t = 0f; t <= 1.01f; t += 0.2f)
                {
                    from = new Vector3(feet.x * 0.9f + side, Mathf.Lerp(3.4f, 6.2f, t), feet.z) - f * Mathf.Lerp(4.4f, 1.7f, t);
                    look = feet + Vector3.up * 0.8f + f * Mathf.Lerp(6f, 2.4f, t);
                    if (!Blocked(hero, from)) return;
                }
        }

        static readonly float[] sides = { 0f, 1.6f, -1.6f, 3f, -3f };

        static bool Blocked(Vector3 hero, Vector3 camera)
        {
            Vector3 way = camera - hero;
            // The line misses nothing the hero touches, the ball nothing that only just covers them.
            return Physics.Linecast(camera, hero, Layers.CoverMask, QueryTriggerInteraction.Ignore)
                || Physics.SphereCast(hero, 0.18f, way.normalized, out _, way.magnitude, Layers.CoverMask, QueryTriggerInteraction.Ignore);
        }

        public void FrameOverview(CharacterAvatar self, float firingZ)
        {
            CurrentView = View.Overview;
            Vector3 f = self.Facing;
            desiredPos = new Vector3(self.transform.position.x * 0.3f, 3.4f, self.Side == 0 ? -firingZ - 1.5f : firingZ + 1.5f);
            Vector3 look = new Vector3(0f, 2.0f, self.Side == 0 ? 14f : -14f);
            desiredRot = Quaternion.LookRotation(look - desiredPos);
            TargetFov = 45f;
        }

        /// <param name="share">Height of the scope picture as a part of the screen. The black around it is not drawn at all.</param>
        public void FrameScope(Vector3 eye, Quaternion aim, float fov, float share)
        {
            scopeShare = share;
            // In the scope the camera IS the aim. It cuts there: any travel would look like the aim drifting by itself.
            bool entering = CurrentView != View.Scope;
            CurrentView = View.Scope;
            desiredPos = eye;
            desiredRot = aim;
            TargetFov = fov;
            if (entering) SnapNow();
        }

        /// <summary>Menu and cutscene framing.</summary>
        public void Frame(Vector3 from, Vector3 lookAt, float fov)
        {
            CurrentView = View.Free;
            desiredPos = from;
            desiredRot = Quaternion.LookRotation(lookAt - from);
            TargetFov = fov;
        }

        /// <summary>Exactly here, now. For moments that direct the camera themselves.</summary>
        public void Cinema(Vector3 at, Quaternion rot, float fov)
        {
            CurrentView = View.Cinema;
            desiredPos = at;
            desiredRot = rot;
            TargetFov = fov;
        }

        void LateUpdate()
        {
            float dt = CurrentView == View.Cinema ? Time.unscaledDeltaTime : Time.deltaTime;
            CameraShake.Decay(dt);
            if (CurrentView == View.Cinema) SnapNow();
            else
            if (CurrentView == View.Scope) transform.SetPositionAndRotation(desiredPos, desiredRot);
            else
            {
                float t = 1f - Mathf.Exp(-6f * dt);
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, desiredPos, t), Quaternion.Slerp(transform.rotation, desiredRot, t));
            }
            Fov = Mathf.Lerp(Fov, TargetFov, 1f - Mathf.Exp(-12f * dt));
            Crop();

            float trauma = CameraShake.Trauma;
            if (trauma > 0f)
            {
                float s = trauma * trauma * (CurrentView == View.Scope ? Fov / 90f : 1f); // same on screen at any zoom
                transform.position += Random.insideUnitSphere * 0.15f * s;
                transform.rotation *= Quaternion.Euler(Random.Range(-2f, 2f) * s, Random.Range(-2f, 2f) * s, 0f);
            }
        }

        public void SnapNow()
        {
            transform.SetPositionAndRotation(desiredPos, desiredRot);
            Fov = TargetFov;
            Crop();
        }

        void Crop()
        {
            int all = Mathf.Max(1, Screen.height), off = CurrentView == View.Scope ? Mathf.Max(0, Mathf.FloorToInt(all * (1f - scopeShare) * 0.5f)) : 0;
            float h = (all - 2 * off) / (float)all; // whole pixels, the same above and below: the cross must stay on the target
            var rect = new Rect(0f, off / (float)all, 1f, h);
            if (Camera.rect != rect) Camera.rect = rect;
            Camera.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) * h);
        }
    }
}
