using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>Keeps scenery moving: windmill sails, a ferris wheel, gears, radar dishes, swinging signs.</summary>
    public sealed class Turning : MonoBehaviour
    {
        public Vector3 axis = Vector3.forward;
        public float speed = 10f;       // degrees per second
        public float swing;             // instead of turning: degrees to each side, speed = swings per second
        public Transform[] upright;     // hang straight down while the rest turns (gondolas)
        Quaternion rest;

        void Awake() => rest = transform.localRotation;

        void Update()
        {
            float a = swing > 0f ? Mathf.Sin(Time.time * speed * Mathf.PI * 2f) * swing : Time.time * speed % 360f;
            transform.localRotation = rest * Quaternion.AngleAxis(a, axis);
            if (upright != null) foreach (var t in upright) if (t != null) t.localRotation = Quaternion.AngleAxis(-a, axis);
        }
    }
}
