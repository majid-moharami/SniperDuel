namespace SniperDuel.Rules
{
    /// <summary>
    /// Match tuning. Mirrors DUEL_CONFIG in server/src/config.ts. The server is the authority online;
    /// these values drive the offline practice authority and the client UI defaults.
    /// </summary>
    public sealed class DuelConfig
    {
        public int MaxHp = 100;
        public int ShotsPerTurn = 2;
        public float RoundPrepSeconds = 3f;
        public float HidingSeconds = 6f;
        public float AimingSeconds = 12f;
        public float ResolveMinSeconds = 0.6f;   // always wait this long after a shot (lets chunk sims start)
        public float ChunkSettleMaxSeconds = 3f; // physics settle window cap
        public float ChainExplosionDelay = 0.15f;
        public float DisconnectGraceSeconds = 15f;
        public int MaxRounds = 30;               // safety cap: higher HP wins after this
        public bool BlindHiding = true;          // shooter does not see defender moves during HIDING
        public float LaneHalfWidth = 5f;         // defender x range [-w, w]
        public float SideZ = 16f;                // player base line |z| (where the defender hides)
        public float FiringZ = 10.4f;            // |z| of the firing step the shooter advances to (in front of own cover)
        public float HitValidationRadius = 2.2f; // world-space tolerance for BODY/HEAD claims

        public static DuelConfig Default => new DuelConfig();
    }
}
