using System;
using System.Collections.Generic;
using UnityEngine;

namespace SniperDuel.Content
{
    [Serializable]
    public sealed class SkinDefinition
    {
        public string id = "default";
        public string displayName = "Default";
        [Tooltip("Optional material overrides applied to the model's renderers, in renderer order.")]
        public Material[] materials;
        [Tooltip("Used by the placeholder model when no prefab is assigned.")]
        public Color tint = new Color(0.25f, 0.55f, 0.9f);
        public int price;
    }

    /// <summary>
    /// A playable character. Drop your own rigged model prefab into <see cref="modelPrefab"/>; the game
    /// adds hitboxes, aim/fire hooks and stance handling around it. Leave it empty to use the placeholder.
    /// </summary>
    [CreateAssetMenu(menuName = "Sniper Duel/Character Definition", fileName = "Character_")]
    public sealed class CharacterDefinition : ScriptableObject
    {
        public string id = "operator";
        public string displayName = "Operator";

        [Header("Model")]
        public GameObject modelPrefab;
        public Vector3 modelOffset;
        public Vector3 modelEuler;
        public float modelScale = 1f;
        [Tooltip("Name of the bone/transform the weapon is parented to (e.g. 'hand_r'). Empty = model root.")]
        public string weaponSocket = "";

        [Header("Hitboxes (metres)")]
        public float standHeight = 1.8f;
        public float crouchHeight = 1.05f;
        public float bodyRadius = 0.28f;
        public float headRadius = 0.15f;
        public float eyeHeight = 1.6f;

        [Header("Animator parameters (leave empty if unused)")]
        public string speedParam = "Speed";
        public string crouchParam = "Crouch";
        public string aimParam = "Aim";
        public string fireTrigger = "Fire";
        public string hitTrigger = "Hit";
        public string deadParam = "Dead";

        public List<SkinDefinition> skins = new List<SkinDefinition> { new SkinDefinition() };

        public SkinDefinition GetSkin(string skinId)
        {
            foreach (var s in skins) if (s.id == skinId) return s;
            return skins.Count > 0 ? skins[0] : new SkinDefinition();
        }
    }
}
