using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>Trigger collider on the Hitbox layer that identifies which player and which zone a ray hit.</summary>
    public sealed class HitZone : MonoBehaviour
    {
        public string OwnerId;
        public bool IsHead;
        public CharacterAvatar Avatar;
    }
}
