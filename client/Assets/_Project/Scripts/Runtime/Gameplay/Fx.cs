using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Content;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// Pooled visual effects: muzzle flashes, tracers, impacts, decals, explosions, smoke and casings. Purely
    /// cosmetic. Anything the content registry doesn't provide is skipped.
    /// </summary>
    public sealed class Fx : MonoBehaviour
    {
        const int MaxDecals = 40;

        public static Fx Instance { get; private set; }

        sealed class Live
        {
            public GameObject Go, Prefab;
            public float Until;
        }

        sealed class Shot
        {
            public GameObject Go;
            public Vector3 From, To;
            public float Travelled, Length;
        }

        readonly Dictionary<GameObject, Stack<GameObject>> pool = new Dictionary<GameObject, Stack<GameObject>>();
        readonly List<Live> live = new List<Live>();
        readonly List<Shot> shots = new List<Shot>();
        readonly Queue<GameObject> decals = new Queue<GameObject>();
        readonly Stack<LineRenderer> lines = new Stack<LineRenderer>();
        readonly List<(LineRenderer line, float left)> fading = new List<(LineRenderer, float)>();
        GameContent content;
        Material lineMaterial;

        public static Fx Create(Transform parent, GameContent content)
        {
            var go = new GameObject("Fx");
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<Fx>();
            fx.content = content;
            fx.lineMaterial = content.fxMaterial != null ? content.fxMaterial : MaterialFactory.Unlit(Color.white);
            Instance = fx;
            return fx;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        // ---------------------------------------------------------------- pool

        public GameObject Spawn(GameObject prefab, Vector3 at, Quaternion rot, float seconds, float scale = 1f)
        {
            if (prefab == null) return null;
            GameObject go = null;
            if (pool.TryGetValue(prefab, out var free)) while (free.Count > 0 && go == null) go = free.Pop();
            if (go == null)
            {
                go = Instantiate(prefab, transform);
                foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
                foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layers.Character;
            }
            go.transform.SetPositionAndRotation(at, rot);
            go.transform.localScale = prefab.transform.localScale * scale;
            go.SetActive(true);
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>()) { ps.Clear(); ps.Play(); }
            if (seconds > 0f) live.Add(new Live { Go = go, Prefab = prefab, Until = Time.time + seconds });
            return go;
        }

        public void Release(GameObject prefab, GameObject go)
        {
            if (go == null) return;
            go.SetActive(false);
            if (!pool.TryGetValue(prefab, out var free)) pool[prefab] = free = new Stack<GameObject>();
            free.Push(go);
        }

        /// <summary>Removes everything left from the last match.</summary>
        public void ClearAll()
        {
            foreach (var l in live) Release(l.Prefab, l.Go);
            live.Clear();
            foreach (var s in shots) if (s.Go != null) Release(content.tracer, s.Go);
            shots.Clear();
            while (decals.Count > 0) { var d = decals.Dequeue(); if (d != null) Destroy(d); }
        }

        void Update()
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                if (Time.time < live[i].Until) continue;
                Release(live[i].Prefab, live[i].Go);
                live.RemoveAt(i);
            }
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i];
                s.Travelled += 160f * Time.deltaTime;
                if (s.Travelled >= s.Length)
                {
                    if (s.Go != null) Release(content.tracer, s.Go);
                    shots.RemoveAt(i);
                    continue;
                }
                if (s.Go != null) s.Go.transform.position = Vector3.Lerp(s.From, s.To, s.Travelled / s.Length);
            }
            for (int i = fading.Count - 1; i >= 0; i--)
            {
                var (line, left) = fading[i];
                left -= Time.deltaTime;
                line.widthMultiplier = 0.035f * Mathf.Clamp01(left / 0.3f);
                if (left <= 0f) { line.enabled = false; lines.Push(line); fading.RemoveAt(i); }
                else fading[i] = (line, left);
            }
        }

        // ---------------------------------------------------------------- effects

        public void Muzzle(Vector3 at, Vector3 dir)
        {
            Spawn(content.muzzleFlash, at, Quaternion.LookRotation(dir), 1.2f);
        }

        /// <summary>Removes every tracer in flight: slow motion shows its own bullet.</summary>
        public void ClearTracers()
        {
            foreach (var s in shots) if (s.Go != null) Release(content.tracer, s.Go);
            shots.Clear();
            foreach (var (line, _) in fading) { line.enabled = false; lines.Push(line); }
            fading.Clear();
        }

        /// <summary>A fast glowing round plus a thin trail that lingers just long enough to read where the shot came from.</summary>
        public void Tracer(Vector3 from, Vector3 to, Color color)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 0.5f) return;
            var go = Spawn(content.tracer, from, Quaternion.LookRotation(d), 0f);
            if (go != null) shots.Add(new Shot { Go = go, From = from, To = to, Length = length });

            LineRenderer line;
            if (lines.Count > 0) line = lines.Pop();
            else
            {
                line = new GameObject("Trail").AddComponent<LineRenderer>();
                line.transform.SetParent(transform, false);
                line.gameObject.layer = Layers.Character;
                line.sharedMaterial = lineMaterial;
                line.positionCount = 2;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.startColor = new Color(color.r, color.g, color.b, 0.15f);
            line.endColor = new Color(color.r, color.g, color.b, 0.7f);
            line.enabled = true;
            fading.Add((line, 0.3f));
        }

        public void Impact(Surface surface, Vector3 at, Vector3 normal, Transform decalParent = null)
        {
            var art = content.GetSurface(surface);
            Sfx.Play("impact_" + (surface == Surface.Brick ? "concrete" : surface.ToString().ToLowerInvariant()), 0.8f, at);
            if (art == null) return;
            var rot = normal.sqrMagnitude > 0.01f ? Quaternion.LookRotation(normal) : Quaternion.identity;
            Spawn(art.impact, at + normal * 0.02f, rot, 2f);
            if (decalParent != null && art.decals != null && art.decals.Length > 0) Decal(art.decals[Random.Range(0, art.decals.Length)], at, normal, decalParent);
        }

        void Decal(GameObject prefab, Vector3 at, Vector3 normal, Transform parent)
        {
            if (prefab == null) return;
            var d = Instantiate(prefab, at + normal * 0.012f, Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            foreach (var c in d.GetComponentsInChildren<Collider>()) Destroy(c);
            d.transform.SetParent(parent, true);
            decals.Enqueue(d);
            while (decals.Count > MaxDecals) { var old = decals.Dequeue(); if (old != null) Destroy(old); }
        }

        public void Explosion(Vector3 at, Transform decalParent)
        {
            at.y = Mathf.Max(0.02f, at.y);
            var ground = new Vector3(at.x, 0.02f, at.z);
            Spawn(content.explosion, ground, Quaternion.identity, 6f, 0.85f);
            if (decalParent != null) Decal(content.scorch, ground, Vector3.up, decalParent);
            Sfx.Play("explosion", 1f, at);
            CameraShake.Kick(0.45f);
        }

        public void Fire(Vector3 at) => Spawn(content.fireLoop, at, Quaternion.identity, 7f, 0.7f);
        public void Collapse(Vector3 at) => Spawn(content.collapseDust, at + Vector3.up * 0.3f, Quaternion.identity, 3f);
        public void Dust(Vector3 at) => Spawn(content.footDust, at + Vector3.up * 0.05f, Quaternion.identity, 1.5f, 1.8f);
        public void Heal(Vector3 at) => Spawn(content.heal, at, Quaternion.identity, 3f);

        public void Footstep(Vector3 at)
        {
            Spawn(content.footDust, at + Vector3.up * 0.03f, Quaternion.identity, 1.2f);
            Sfx.Footstep(at);
        }

        public void Casing(Vector3 at, Vector3 right)
        {
            if (content.casing == null) return;
            var go = Spawn(content.casing, at, Random.rotation, 2f);
            if (!go.TryGetComponent<Tossed>(out var t)) t = go.AddComponent<Tossed>();
            t.Launch(at, right * 1.6f + Vector3.up * 2f, 700f);
            Sfx.Play("casing", 0.35f, at);
        }

        /// <summary>Throws a grenade model so it lands exactly at the given point after the given time.</summary>
        public void Throw(GameObject prefab, Vector3 from, Vector3 to, float seconds)
        {
            if (prefab == null) return;
            var go = Spawn(prefab, from, Random.rotation, seconds, 1.6f);
            if (!go.TryGetComponent<Tossed>(out var t)) t = go.AddComponent<Tossed>();
            float air = Mathf.Max(0.2f, seconds * 0.75f);
            Vector3 v = (to - from) / air;
            v.y = (to.y - from.y) / air + 0.5f * 9.81f * air;
            t.Launch(from, v, 420f);
        }
    }

    /// <summary>Additive camera shake read by the CameraRig.</summary>
    public static class CameraShake
    {
        public static float Trauma { get; private set; }
        public static void Kick(float amount) => Trauma = Mathf.Clamp01(Trauma + amount);
        public static void Decay(float dt) => Trauma = Mathf.Max(0f, Trauma - dt * 1.5f);
        public static void Reset() => Trauma = 0f;
    }
}
