using UnityEngine;

namespace SniperDuel.Content
{
    /// <summary>
    /// Body measurements shared by every hero. Heroes are cosmetic, so there is exactly one set of hitboxes:
    /// the looks come from Resources/Heroes (see HeroLibrary) and never change what can be hit.
    /// </summary>
    [CreateAssetMenu(menuName = "Sniper Duel/Character Definition", fileName = "Character_")]
    public sealed class CharacterDefinition : ScriptableObject
    {
        [Header("Hitboxes (metres)")]
        public float standHeight = 1.8f;
        public float crouchHeight = 1.32f;
        public float bodyRadius = 0.28f;
        public float headRadius = 0.15f;
        public float eyeHeight = 1.6f;
    }
}
