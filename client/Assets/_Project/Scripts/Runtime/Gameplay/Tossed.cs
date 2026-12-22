using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>Simple ballistic flight for casings and grenades (no physics body, never affects gameplay).</summary>
    public sealed class Tossed : MonoBehaviour
    {
        Vector3 velocity, spinAxis;
        float spin;
        bool resting;

        public void Launch(Vector3 from, Vector3 v, float spinDegPerSecond)
        {
            transform.position = from;
            velocity = v;
            spin = spinDegPerSecond;
            spinAxis = Random.onUnitSphere;
            resting = false;
        }

        void Update()
        {
            if (resting) return;
            float dt = Time.deltaTime;
            velocity += Vector3.down * (9.81f * dt);
            var p = transform.position + velocity * dt;
            transform.Rotate(spinAxis, spin * dt, Space.World);
            if (p.y < 0.04f && velocity.y < 0f)
            {
                p.y = 0.04f;
                velocity = new Vector3(velocity.x * 0.35f, -velocity.y * 0.3f, velocity.z * 0.35f);
                spin *= 0.4f;
                if (velocity.magnitude < 0.5f) resting = true;
            }
            transform.position = p;
        }
    }
}
