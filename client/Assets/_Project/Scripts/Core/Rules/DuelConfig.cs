namespace SniperDuel.Rules
{
    /// <summary>
    /// Match tuning. Mirrors DUEL_CONFIG in server/src/config.ts. The server is the authority online;
    /// these values drive the offline practice authority and the client UI defaults.
    /// </summary>
    public sealed class DuelConfig
    {
        public int MaxHp = 100;
        public float RoundPrepSeconds = 3f;
        public float HidingSeconds = 6f;
        public float AimingSeconds = 15f;
        public float ResolveMinSeconds = 0.4f;   // shortest wait after a shot; slower rifles wait longer (WeaponStats.CycleSeconds)
        public float HitPauseSeconds = 1.3f;     // a hit ends the turn; this long to see it before the roles swap
        public float ChunkSettleMaxSeconds = 3f; // physics settle window cap
        public float ChainExplosionDelay = 0.15f;
        public float DisconnectGraceSeconds = 15f;
        public int MaxRounds = 30;               // safety cap: higher HP wins after this
        public bool BlindHiding = true;          // shooter does not see defender moves during HIDING
        public float LaneHalfWidth = 5f;         // defender x range [-w, w]
        public float SideZ = 14.5f;              // |z| where a player starts hiding
        public float MoveNearZ = 11.2f;          // the defender may walk anywhere between these two |z|
        public float MoveFarZ = 17.5f;
        public float FiringZ = 10.4f;            // |z| of the firing step the shooter advances to (in front of own cover)
        public float HitValidationRadius = 2.2f; // world-space tolerance for BODY/HEAD claims
        public int SuddenDeathRound = 9;         // from this round on shots and grenades hurt more
        public float SuddenDeathMultiplier = 1.5f;
        public int FragDamage = 45;
        public float FragRadius = 2.6f;
        public float FragFuseSeconds = 1.4f;
        public float SmokeSeconds = 6f;          // counts down only while the enemy can shoot
        public int MedkitHeal = 30;
        public int BarrelDamage = 60;            // barrel explosion at a player's position, falling to 5 at the edge
        public float BarrelHurtRadius = 4.2f;    // wider than the radius that breaks walls
        public float PierceFloor = 0.4f;         // a bullet never keeps less than this share of its damage
        public int MaxPierced = 8;
        public int BarrelCoverHits = 3;          // hits a barrel deals to cover right next to it, down to 1 at the edge
        public float HoleGrowth = 0.35f;         // every further hit on a wall tears a bigger hole
        public int GadgetCharges = 1;            // of each gadget, per match

        public static DuelConfig Default => new DuelConfig();
    }
}
