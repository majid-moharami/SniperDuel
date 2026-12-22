using UnityEngine;

namespace SniperDuel.Content
{
    /// <summary>
    /// Presentation data for a weapon. Gameplay numbers (damage, hole radius) live in WeaponCatalog and on
    /// the server; <see cref="id"/> must match a WeaponCatalog / server WEAPONS id.
    /// </summary>
    [CreateAssetMenu(menuName = "Sniper Duel/Weapon Definition", fileName = "Weapon_")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        public string id = "rifle_scout";
        public string displayName = "Scout";
        [TextArea] public string description;
        [Tooltip("Sound in Resources/Audio.")]
        public string fireSound = "shot_scout";
        public Color tracerColor = new Color(1f, 0.85f, 0.4f);
    }
}
