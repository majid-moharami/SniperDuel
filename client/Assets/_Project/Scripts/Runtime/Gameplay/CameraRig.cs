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

        Vector3 desiredPos;
        Quaternion desiredRot;
        // Moving into the scope takes a moment; after that the camera IS the aim, so the crosshair never lies.
        const float ScopeIn = 0.22f;
        float scopeTime = ScopeIn;
        Vector3 fromPos;
        Quaternion fromRot;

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
            desiredRot = Quaternion.LookRotation(look - desiredPos);
            TargetFov = 58f;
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

        public void FrameScope(Vector3 eye, Quaternion aim, float fov)
        {
            if (CurrentView != View.Scope)
            {
                CurrentView = View.Scope;
                scopeTime = 0f;
                fromPos = transform.position;
                fromRot = transform.rotation;
            }
            desiredPos = eye;
            desiredRot = aim;
            TargetFov = fov;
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
            if (CurrentView == View.Scope)
            {
                scopeTime += dt;
                float t = Mathf.SmoothStep(0f, 1f, scopeTime / ScopeIn);
                transform.SetPositionAndRotation(Vector3.Lerp(fromPos, desiredPos, t), Quaternion.Slerp(fromRot, desiredRot, t));
            }
            else
            {
                float t = 1f - Mathf.Exp(-6f * dt);
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, desiredPos, t), Quaternion.Slerp(transform.rotation, desiredRot, t));
            }
            Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, TargetFov, 1f - Mathf.Exp(-12f * dt));

            float trauma = CameraShake.Trauma;
            if (trauma > 0f)
            {
                float s = trauma * trauma * (CurrentView == View.Scope ? Camera.fieldOfView / 90f : 1f); // same on screen at any zoom
                transform.position += Random.insideUnitSphere * 0.15f * s;
                transform.rotation *= Quaternion.Euler(Random.Range(-2f, 2f) * s, Random.Range(-2f, 2f) * s, 0f);
            }
        }

        public void SnapNow()
        {
            scopeTime = ScopeIn;
            transform.SetPositionAndRotation(desiredPos, desiredRot);
            Camera.fieldOfView = TargetFov;
        }
    }
}
