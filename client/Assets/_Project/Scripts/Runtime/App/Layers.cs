using UnityEngine;

namespace SniperDuel.App
{
    /// <summary>Physics layers (named in ProjectSettings/TagManager.asset) and the collision matrix.</summary>
    public static class Layers
    {
        public const int Default = 0;
        public const int Ground = 6;
        public const int Wall = 7;
        public const int Hitbox = 8;
        public const int Debris = 9;
        public const int Barrel = 10;
        public const int Chunk = 11;
        public const int Character = 12;

        /// <summary>What a bullet can hit. Debris and character visuals are never in this mask.</summary>
        public static readonly int ShotMask = (1 << Ground) | (1 << Wall) | (1 << Hitbox) | (1 << Barrel) | (1 << Chunk) | (1 << Default);

        /// <summary>What blocks line of sight for AI visibility checks.</summary>
        public static readonly int CoverMask = (1 << Wall) | (1 << Chunk) | (1 << Barrel);

        /// <summary>
        /// Debris only collides with Ground, Walls and Chunks — never with hitboxes, barrels or characters
        /// (guide §5.B: cosmetic debris must not affect gameplay).
        /// </summary>
        public static void ConfigureCollisionMatrix()
        {
            for (int i = 0; i < 32; i++)
            {
                bool debrisAllowed = i == Ground || i == Wall || i == Chunk;
                Physics.IgnoreLayerCollision(Debris, i, !debrisAllowed);
                Physics.IgnoreLayerCollision(Hitbox, i, true);    // hitboxes are query-only
                Physics.IgnoreLayerCollision(Character, i, true); // visuals never collide
            }
        }
    }
}
