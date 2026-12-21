using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Destruction;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// Pooled, purely cosmetic rubble. Never synced, never hit by bullets (Debris layer, see Layers).
    /// Not spawned while replaying impact history after a reconnect.
    /// </summary>
    public sealed class DebrisPool : MonoBehaviour
    {
        const int PoolSize = 40;
        const float Lifetime = 2.6f;

        sealed class Piece
        {
            public GameObject Go;
            public Rigidbody Body;
            public float Age;
            public Vector3 Scale;
            public bool Active;
        }

        readonly List<Piece> pieces = new List<Piece>(PoolSize);
        int cursor;

        public static DebrisPool Create(Transform parent, Material material)
        {
            var root = new GameObject("DebrisPool");
            root.transform.SetParent(parent, false);
            var pool = root.AddComponent<DebrisPool>();
            for (int i = 0; i < PoolSize; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Debris";
                go.layer = Layers.Debris;
                go.transform.SetParent(root.transform, false);
                go.GetComponent<Renderer>().sharedMaterial = material;
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 0.5f;
                go.SetActive(false);
                pool.pieces.Add(new Piece { Go = go, Body = rb });
            }
            return pool;
        }

        public void Burst(Vector3 point, Vector3 normal, float radius, int seed)
        {
            int count = Mathf.Clamp(Mathf.RoundToInt(radius * 30f), 4, 16);
            var rng = new DeterministicRandom(seed);
            for (int i = 0; i < count; i++)
            {
                Vector3 jitter = new Vector3(rng.NextFloat() - 0.5f, rng.NextFloat() - 0.5f, rng.NextFloat() - 0.5f) * radius;
                Vector3 dir = (normal + new Vector3(rng.NextFloat() - 0.5f, rng.NextFloat() * 0.8f, rng.NextFloat() - 0.5f)).normalized;
                Spawn(point + jitter, dir * (2f + rng.NextFloat() * 4f), 0.05f + rng.NextFloat() * 0.09f);
            }
        }

        public void Spawn(Vector3 position, Vector3 velocity, float size)
        {
            var p = pieces[cursor];
            cursor = (cursor + 1) % pieces.Count;
            p.Go.SetActive(true);
            p.Go.transform.SetPositionAndRotation(position, Random.rotationUniform);
            p.Scale = Vector3.one * size;
            p.Go.transform.localScale = p.Scale;
            p.Body.linearVelocity = velocity;
            p.Body.angularVelocity = Random.insideUnitSphere * 10f;
            p.Age = 0f;
            p.Active = true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var p in pieces)
            {
                if (!p.Active) continue;
                p.Age += dt;
                if (p.Age >= Lifetime)
                {
                    p.Active = false;
                    p.Go.SetActive(false);
                    continue;
                }
                float fade = Mathf.Clamp01((Lifetime - p.Age) / 0.6f);
                p.Go.transform.localScale = p.Scale * fade;
            }
        }
    }
}
