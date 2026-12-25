using SniperDuel.App;
using UnityEngine;

namespace SniperDuel.Destruction
{
    /// <summary>
    /// A piece that broke off a standing wall is heard when it lands, once. Pieces of cover that falls as a whole stay
    /// silent: their landing is already part of that sound.
    /// </summary>
    public sealed class Clatter : MonoBehaviour
    {
        bool heard;

        void OnCollisionEnter(Collision hit)
        {
            float speed = hit.relativeVelocity.magnitude;
            if (heard || speed < 1.6f) return;
            heard = true;
            Sfx.Landing(Mathf.Clamp01(speed / 7f) * Mathf.Lerp(0.5f, 1f, GetComponent<Rigidbody>().mass / 150f), transform.position);
        }
    }
}
