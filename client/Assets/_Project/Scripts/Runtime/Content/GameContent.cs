using System.Collections.Generic;
using UnityEngine;

namespace SniperDuel.Content
{
    /// <summary>
    /// Central content registry, loaded from Resources/GameContent. Created by the editor menu
    /// "Sniper Duel/Setup Project". Every field is optional: missing entries fall back to placeholders,
    /// so the game is always playable while art is being integrated.
    /// </summary>
    [CreateAssetMenu(menuName = "Sniper Duel/Game Content", fileName = "GameContent")]
    public sealed class GameContent : ScriptableObject
    {
        public List<CharacterDefinition> characters = new List<CharacterDefinition>();
        public List<WeaponDefinition> weapons = new List<WeaponDefinition>();

        [Header("Environment")]
        [Tooltip("Optional decorative environment prefab (no colliders needed on the play lanes).")]
        public GameObject environmentPrefab;
        public GameObject barrelPrefab;
        public Material groundMaterial;
        public Material wallMaterial;
        public Material chunkMaterial;
        public Material debrisMaterial;
        public Material barrelMaterial;
        public Material fxMaterial;
        public Material placeholderMaterial;

        [Header("Audio")]
        public AudioClip wallImpactSfx;
        public AudioClip bodyImpactSfx;
        public AudioClip explosionSfx;
        public AudioClip uiClickSfx;
        public AudioClip winSfx;
        public AudioClip loseSfx;
        public AudioClip turnSfx;

        static GameContent cached;

        public static GameContent Load()
        {
            if (cached != null) return cached;
            cached = Resources.Load<GameContent>("GameContent");
            if (cached == null)
            {
                Debug.LogWarning("[SniperDuel] Resources/GameContent not found. Run 'Sniper Duel/Setup Project'. Using placeholders.");
                cached = CreateInstance<GameContent>();
            }
            return cached;
        }

        public CharacterDefinition GetCharacter(string id)
        {
            foreach (var c in characters) if (c != null && c.id == id) return c;
            if (characters.Count > 0 && characters[0] != null) return characters[0];
            var fallback = CreateInstance<CharacterDefinition>();
            characters.Add(fallback);
            return fallback;
        }

        public WeaponDefinition GetWeapon(string id)
        {
            foreach (var w in weapons) if (w != null && w.id == id) return w;
            var fallback = CreateInstance<WeaponDefinition>();
            fallback.id = id ?? "rifle_scout";
            weapons.Add(fallback);
            return fallback;
        }
    }
}
