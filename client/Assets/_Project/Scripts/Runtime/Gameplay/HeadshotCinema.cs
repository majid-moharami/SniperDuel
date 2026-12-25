using System;
using System.Collections;
using SniperDuel.App;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// The reward for hitting the head: time almost stops, the camera flies behind the bullet, cuts to the impact and
    /// lets go. About a second and a half in real time. Game time crawls meanwhile, so the rules simply wait.
    /// </summary>
    public sealed class HeadshotCinema : MonoBehaviour
    {
        const float Flight = 0.75f, Impact = 0.55f, Release = 0.3f;
        const float Frozen = 0.02f, Slow = 0.14f;

        public static bool Playing { get; private set; }
        static HeadshotCinema current;
        Transform flying;

        float normalSpeed = 1f;

        /// <param name="from">Muzzle.</param>
        /// <param name="hit">Where the bullet meets the head.</param>
        /// <param name="head">Middle of the head that was hit; the camera follows it while it reacts.</param>
        /// <param name="onImpact">Show hit effects and the reaction.</param>
        /// <param name="onDone">Give the camera and the screen back.</param>
        public static void Play(CameraRig cam, GameObject bulletPrefab, Material trail, Vector3 from, Vector3 hit, Func<Vector3> head, Action onImpact, Action onDone)
        {
            var c = new GameObject("HeadshotCinema").AddComponent<HeadshotCinema>();
            current = c;
            Playing = true;
            c.normalSpeed = Time.timeScale;
            c.StartCoroutine(c.Run(cam, bulletPrefab, trail, from, hit, head, onImpact, onDone));
        }

        IEnumerator Run(CameraRig cam, GameObject bulletPrefab, Material trail, Vector3 from, Vector3 hit, Func<Vector3> head, Action onImpact, Action onDone)
        {
            Vector3 dir = (hit - from).normalized, right = Vector3.Cross(Vector3.up, dir).normalized;
            var bullet = flying = MakeBullet(bulletPrefab, trail);
            Time.timeScale = Frozen * normalSpeed;
            Sfx.Ui("bullet_fly");

            for (float t = 0f; t < Flight; t += Step)
            {
                float k = t / Flight;
                // Leaves the barrel slowly enough to be admired, then races away from the muzzle flash.
                float way = Mathf.Lerp(0.02f * k, 1f, Mathf.Pow(k, 2.6f));
                Vector3 at = Vector3.Lerp(from + dir * 0.3f, hit - dir * 0.12f, way);
                bullet.SetPositionAndRotation(at, Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, t * 900f));
                float swing = Mathf.Lerp(74f, 9f, Mathf.SmoothStep(0f, 1f, k)), away = Mathf.Lerp(0.3f, 0.7f, k);
                Vector3 back = Quaternion.AngleAxis(swing, Vector3.up) * -dir;
                Vector3 eye = at + back * away + Vector3.up * 0.07f;
                eye.y = Mathf.Max(eye.y, 0.15f);
                cam.Cinema(eye, Quaternion.LookRotation(at + dir * Mathf.Lerp(0.01f, 0.5f, k * k) - eye) * Quaternion.Euler(0f, 0f, Mathf.Lerp(-7f, 2f, k)), Mathf.Lerp(46f, 60f, k));
                yield return null;
            }
            Destroy(bullet.gameObject);

            // The impact, from the clearest side.
            Vector3 start = head(), look = start - Vector3.up * 0.05f, side = ClearSide(look, dir, right);
            Time.timeScale = Slow * normalSpeed;
            onImpact?.Invoke();
            Sfx.Ui("headshot");
            CameraShake.Kick(0.45f);
            for (float t = 0f; t < Impact + Release; t += Step)
            {
                float k = t / (Impact + Release);
                if (t > Impact) Time.timeScale = Mathf.Lerp(Slow, 1f, (t - Impact) / Release) * normalSpeed;
                // Follows the head as it is thrown back, a little late, so it stays the subject of the picture.
                look = Vector3.Lerp(look, start + Vector3.ClampMagnitude(head() - start, 0.6f) - Vector3.up * 0.05f, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime));
                Vector3 eye = look + Quaternion.AngleAxis(k * 16f, Vector3.up) * side * Mathf.Lerp(1f, 1.18f, k);
                cam.Cinema(eye, Quaternion.LookRotation(look - eye) * Quaternion.Euler(0f, 0f, Mathf.Lerp(5f, 1f, k)), Mathf.Lerp(38f, 44f, k));
                yield return null;
            }
            Stop();
            onDone?.Invoke();
            Destroy(gameObject);
        }

        /// <summary>One slow frame must not skip the scene.</summary>
        static float Step => Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        static Vector3 ClearSide(Vector3 look, Vector3 dir, Vector3 right)
        {
            Vector3 best = Vector3.zero;
            float room = -1f;
            foreach (var way in new[] { right * 1.05f - dir * 0.75f, -right * 1.05f - dir * 0.75f, right * 1.2f + dir * 0.45f, -right * 1.2f + dir * 0.45f, dir * 1.1f + right * 0.5f, -dir * 0.9f + Vector3.up * 0.9f })
            {
                Vector3 v = way + Vector3.up * 0.16f;
                float free = Physics.SphereCast(look, 0.12f, v.normalized, out var h, v.magnitude + 0.15f, Layers.ShotMask, QueryTriggerInteraction.Ignore) ? h.distance : 9f;
                if (free > 8f) return v;
                if (free > room) { room = free; best = v.normalized * Mathf.Max(0.35f, free - 0.1f); }
            }
            return best;
        }

        static Transform MakeBullet(GameObject prefab, Material trail)
        {
            var root = new GameObject("Bullet").transform;
            if (prefab != null)
            {
                var body = Instantiate(prefab, root);
                foreach (var c in body.GetComponentsInChildren<Collider>()) Destroy(c);
                foreach (var rb in body.GetComponentsInChildren<Rigidbody>()) Destroy(rb);
                // Whatever its size and axis in the pack: lying along +Z, eleven centimetres long.
                var rs = body.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    Quaternion turn = b.size.y >= b.size.x && b.size.y >= b.size.z ? Quaternion.Euler(90f, 0f, 0f) : b.size.x > b.size.z ? Quaternion.Euler(0f, -90f, 0f) : Quaternion.identity;
                    float scale = 0.11f / Mathf.Max(b.size.x, b.size.y, b.size.z);
                    body.transform.localScale *= scale;
                    body.transform.localRotation = turn * body.transform.localRotation;
                    body.transform.localPosition = -(turn * b.center) * scale;
                }
            }
            // A thin hot streak and two threads of disturbed air winding around it, all fading away behind.
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("Trail");
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(i == 0 ? 0f : i == 1 ? 0.016f : -0.016f, 0f, -0.05f);
                var line = go.AddComponent<TrailRenderer>();
                line.sharedMaterial = trail;
                line.time = 0.012f; // game time is almost standing still
                line.minVertexDistance = 0.02f;
                line.widthMultiplier = 1f;
                line.widthCurve = i == 0 ? new AnimationCurve(new Keyframe(0f, 0.009f), new Keyframe(1f, 0.001f)) : new AnimationCurve(new Keyframe(0f, 0.002f), new Keyframe(1f, 0.008f));
                var g = new Gradient();
                Color hot = i == 0 ? new Color(1f, 0.72f, 0.32f) : new Color(0.85f, 0.93f, 1f);
                g.SetKeys(new[] { new GradientColorKey(i == 0 ? new Color(1f, 0.95f, 0.8f) : hot, 0f), new GradientColorKey(hot, 0.3f) },
                    new[] { new GradientAlphaKey(i == 0 ? 0.5f : 0.22f, 0f), new GradientAlphaKey(i == 0 ? 0.14f : 0.08f, 0.35f), new GradientAlphaKey(0f, 1f) });
                line.colorGradient = g;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return root;
        }

        /// <summary>The duel is gone: normal speed again at once, and nobody is told about the impact.</summary>
        public static void Cancel()
        {
            if (current == null) return;
            current.StopAllCoroutines();
            current.Stop();
            if (current.flying != null) Destroy(current.flying.gameObject);
            Destroy(current.gameObject);
            current = null;
        }

        void Stop()
        {
            if (!Playing) return;
            Playing = false;
            Time.timeScale = normalSpeed;
        }

        void OnDestroy() => Stop();
    }
}
