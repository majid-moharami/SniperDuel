using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// One camera, three framings: Cover (third person behind your own character), Scope (first person from the
    /// firing step) and Overview (looking at the enemy side while they hide).
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public enum View { Cover, Scope, Overview }

        public Camera Camera { get; private set; }
        public View CurrentView { get; private set; } = View.Overview;
        public float TargetFov { get; set; } = 55f;

        Vector3 desiredPos;
        Quaternion desiredRot;
        float snapTimer;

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
            rig.Camera.farClipPlane = 200f;
            rig.Camera.clearFlags = CameraClearFlags.SolidColor;
            rig.Camera.backgroundColor = new Color(0.55f, 0.7f, 0.85f);
            return rig;
        }

        public void FrameCover(CharacterAvatar self)
        {
            CurrentView = View.Cover;
            Vector3 f = self.Facing;
            Vector3 basePos = self.transform.position;
            desiredPos = new Vector3(basePos.x * 0.6f, 2.6f, basePos.z) - f * 4.2f;
            Vector3 look = new Vector3(basePos.x * 0.4f, 1.1f, basePos.z) + f * 6f;
            desiredRot = Quaternion.LookRotation(look - desiredPos);
            TargetFov = 58f;
        }

        public void FrameOverview(CharacterAvatar self, float firingZ)
        {
            CurrentView = View.Overview;
            Vector3 f = self.Facing;
            desiredPos = new Vector3(self.transform.position.x * 0.3f, 2.2f, self.Side == 0 ? -firingZ - 1.5f : firingZ + 1.5f);
            Vector3 look = new Vector3(0f, 1.0f, self.Side == 0 ? 14f : -14f);
            desiredRot = Quaternion.LookRotation(look - desiredPos);
            TargetFov = 45f;
        }

        public void FrameScope(Vector3 eye, Quaternion aim, float fov)
        {
            CurrentView = View.Scope;
            desiredPos = eye;
            desiredRot = aim;
            TargetFov = fov;
            snapTimer = 0.05f; // scope follows aim exactly
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            CameraShake.Decay(dt);
            if (CurrentView == View.Scope || snapTimer > 0f)
            {
                snapTimer -= dt;
                float t = CurrentView == View.Scope ? 1f - Mathf.Exp(-25f * dt) : 1f;
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, desiredPos, t), Quaternion.Slerp(transform.rotation, desiredRot, t));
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
                float s = trauma * trauma;
                transform.position += Random.insideUnitSphere * 0.15f * s;
                transform.rotation *= Quaternion.Euler(Random.Range(-2f, 2f) * s, Random.Range(-2f, 2f) * s, 0f);
            }
        }

        public void SnapNow()
        {
            transform.SetPositionAndRotation(desiredPos, desiredRot);
            Camera.fieldOfView = TargetFov;
        }
    }
}
