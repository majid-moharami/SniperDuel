using System.Collections;
using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Content;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>Lightweight placeholder VFX/SFX: tracers, flashes and explosion spheres. Replace with real VFX later.</summary>
    public sealed class Fx : MonoBehaviour
    {
        public static Fx Instance { get; private set; }

        readonly Queue<LineRenderer> tracers = new Queue<LineRenderer>();
        Material fxMaterial;
        AudioSource audioSource;
        GameContent content;

        public static Fx Create(Transform parent, GameContent content)
        {
            var go = new GameObject("Fx");
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<Fx>();
            fx.content = content;
            fx.fxMaterial = content.fxMaterial != null ? content.fxMaterial : MaterialFactory.Unlit(Color.white);
            fx.audioSource = go.AddComponent<AudioSource>();
            fx.audioSource.playOnAwake = false;
            for (int i = 0; i < 6; i++)
            {
                var lr = new GameObject("Tracer").AddComponent<LineRenderer>();
                lr.transform.SetParent(go.transform, false);
                lr.sharedMaterial = fx.fxMaterial;
                lr.positionCount = 2;
                lr.widthMultiplier = 0.03f;
                lr.enabled = false;
                fx.tracers.Enqueue(lr);
            }
            Instance = fx;
            return fx;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Tracer(Vector3 from, Vector3 to, Color color)
        {
            var lr = tracers.Dequeue();
            tracers.Enqueue(lr);
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            lr.startColor = color;
            lr.endColor = new Color(color.r, color.g, color.b, 0.2f);
            lr.enabled = true;
            StartCoroutine(FadeLine(lr, 0.25f));
        }

        IEnumerator FadeLine(LineRenderer lr, float time)
        {
            float t = 0f;
            while (t < time)
            {
                t += Time.deltaTime;
                lr.widthMultiplier = Mathf.Lerp(0.04f, 0f, t / time);
                yield return null;
            }
            lr.enabled = false;
        }

        public void Explosion(Vector3 at, float radius)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(s.GetComponent<Collider>());
            s.layer = Layers.Character;
            s.transform.position = at;
            var m = MaterialFactory.Unlit(new Color(1f, 0.55f, 0.1f, 1f), fxMaterial);
            s.GetComponent<Renderer>().sharedMaterial = m;
            StartCoroutine(GrowAndFade(s, m, radius));
            Play(content.explosionSfx, 1f);
            CameraShake.Kick(0.35f);
        }

        public void Flash(Vector3 at, Color color, float size = 0.25f)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(s.GetComponent<Collider>());
            s.layer = Layers.Character;
            s.transform.position = at;
            var m = MaterialFactory.Unlit(color, fxMaterial);
            s.GetComponent<Renderer>().sharedMaterial = m;
            StartCoroutine(GrowAndFade(s, m, size));
        }

        IEnumerator GrowAndFade(GameObject go, Material m, float radius)
        {
            float t = 0f;
            const float dur = 0.45f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = t / dur;
                go.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, radius * 2f, Mathf.Sqrt(k));
                yield return null;
            }
            Destroy(go);
            Destroy(m);
        }

        public void Play(AudioClip clip, float volume = 0.8f)
        {
            if (clip != null) audioSource.PlayOneShot(clip, volume);
        }
    }

    /// <summary>Additive camera shake read by the CameraRig.</summary>
    public static class CameraShake
    {
        public static float Trauma { get; private set; }
        public static void Kick(float amount) => Trauma = Mathf.Clamp01(Trauma + amount);
        public static void Decay(float dt) => Trauma = Mathf.Max(0f, Trauma - dt * 1.5f);
    }
}
