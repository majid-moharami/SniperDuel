using SniperDuel.App;
using UnityEngine;

namespace SniperDuel.Destruction
{
    /// <summary>Broken pieces are heard where and when they really land. Louder when fast and heavy; at most three times each.</summary>
    public sealed class Clatter : MonoBehaviour
    {
        string sound;
        int kinds, left = 3;

        public static void On(GameObject piece, bool wood)
        {
            var c = piece.AddComponent<Clatter>();
            c.sound = wood ? "plank" : "brick";
            c.kinds = wood ? 3 : 5;
        }

        void OnCollisionEnter(Collision hit)
        {
            float speed = hit.relativeVelocity.magnitude;
            if (left <= 0 || speed < 1.1f) return;
            left--;
            float mass = hit.rigidbody == null ? GetComponent<Rigidbody>().mass : Mathf.Min(GetComponent<Rigidbody>().mass, hit.rigidbody.mass);
            Sfx.Clatter(sound, kinds, Mathf.Clamp01(speed / 7f) * Mathf.Lerp(0.5f, 1f, mass / 20f), transform.position);
        }
    }
}
