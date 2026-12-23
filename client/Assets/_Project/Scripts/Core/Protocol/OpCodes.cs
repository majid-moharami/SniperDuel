namespace SniperDuel.Protocol
{
    /// <summary>
    /// Match-state op codes shared with the Nakama server module (server/src/protocol.ts).
    /// Keep both files in sync: the numbers are the wire contract.
    /// </summary>
    public static class OpCodes
    {
        public const long StateSync = 1;      // Server -> Client
        public const long PlayerMove = 2;     // Client -> Server -> Opponent
        public const long AimUpdate = 3;      // Client -> Server -> Opponent
        public const long ShotFired = 4;      // Client -> Server
        public const long ShotResult = 5;     // Server -> Client
        public const long WallImpact = 6;     // Server -> Client
        public const long BarrelExplode = 7;  // Server -> Client
        public const long ChunkTransform = 8; // Chunk authority -> Server -> Opponent
        public const long ChunkSettled = 9;   // Chunk authority -> Server -> Clients
        public const long TurnTimeout = 10;   // Server -> Client
        public const long MatchOver = 11;     // Server -> Client
        public const long BotShot = 12;       // Server -> Client: a server-side bot fired this ray, please trace it
        public const long BotShotReport = 13; // Client -> Server: result of tracing a BotShot ray
        public const long UseGadget = 14;     // Client -> Server
        public const long GadgetEvent = 15;   // Server -> Client
        public const long PropState = 16;     // Server -> Client
    }

    public static class MatchStates
    {
        public const string WaitingForPlayers = "WAITING_FOR_PLAYERS";
        public const string RoundPrep = "ROUND_PREP";
        public const string HidingPhase = "HIDING_PHASE";
        public const string AimingShootingPhase = "AIMING_SHOOTING_PHASE";
        public const string ResolveShot = "RESOLVE_SHOT";
        public const string MatchEnd = "MATCH_END";
    }

    public static class HitTypes
    {
        public const string Body = "BODY";
        public const string Head = "HEAD";
        public const string Wall = "WALL";       // only inside ShotFiredMsg.Pierced: walls never stop a bullet
        public const string Barrel = "BARREL";
        public const string Prop = "PROP";       // only inside Pierced: a breakable prop the bullet went through
        public const string Cover = "COVER";     // only inside Pierced: a fallen piece of wall
        public const string Blocked = "BLOCKED"; // stopped by armoured cover
        public const string Miss = "MISS";
    }

    public static class Gadgets
    {
        public const string Frag = "FRAG";
        public const string Smoke = "SMOKE";
        public const string Medkit = "MEDKIT";
    }

    public static class GadgetStages
    {
        public const string Used = "USED";
        public const string Detonated = "DETONATED";
        public const string Denied = "DENIED";
    }

    public static class Stances
    {
        public const string Standing = "STAND";
        public const string Crouching = "CROUCH";
        public const string Prone = "PRONE";

        /// <summary>Anything unknown reads as standing.</summary>
        public static string Clean(string s) => s == Crouching || s == Prone ? s : Standing;
    }
}
