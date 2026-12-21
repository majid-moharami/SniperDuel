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
        public Sprite icon;

        [Header("Model")]
        public GameObject modelPrefab;
        public Vector3 holdOffset = new Vector3(0.22f, 1.35f, 0.25f);
        public Vector3 holdEuler;
        public float modelScale = 1f;
        [Tooltip("Muzzle position in the weapon model's local space.")]
        public Vector3 muzzleLocal = new Vector3(0f, 0.05f, 0.75f);

        [Header("Feedback")]
        public AudioClip fireSfx;
        public Color tracerColor = new Color(1f, 0.85f, 0.4f);
        public Color laserColor = new Color(1f, 0.1f, 0.1f, 0.8f);
    }
}
