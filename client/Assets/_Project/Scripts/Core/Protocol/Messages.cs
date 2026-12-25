using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace SniperDuel.Protocol
{
    /// <summary>JSON helpers. Wire format is camelCase JSON, identical to the TypeScript server.</summary>
    public static class Wire
    {
        static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            NullValueHandling = NullValueHandling.Ignore,
            FloatFormatHandling = FloatFormatHandling.DefaultValue,
        };

        public static string ToJson(object payload) => JsonConvert.SerializeObject(payload, Settings);
        public static byte[] ToBytes(object payload) => Encoding.UTF8.GetBytes(ToJson(payload));
        public static T FromJson<T>(string json) => JsonConvert.DeserializeObject<T>(json, Settings);
        public static T FromBytes<T>(byte[] bytes) => FromJson<T>(Encoding.UTF8.GetString(bytes));
    }

    public sealed class PlayerState
    {
        public string UserId;
        public string DisplayName;
        public int Side;            // 0 = south (z < 0), 1 = north (z > 0)
        public int Hp;
        public int MaxHp;
        public float X, Z;          // world position on the player's own side
        public string Stance = Stances.Standing;
        public string WeaponId;
        public string CharacterId;
        public string SkinId;       // rifle paint
        public string OutfitId;     // clothes; null or "original" = the hero's own
        public string Gear;         // worn over them: "head,vest,pack,boots", see GearCatalog
        public string FrameId;      // profile picture frame
        public bool IsBot;
        public bool Connected = true;
        public int Trophies;
        public int Frags;           // gadget charges left
        public int Smokes;
        public int Medkits;

        public PlayerState Copy() => (PlayerState)MemberwiseClone();
    }

    /// <summary>Breakable cover with health (crate, sandbags, barrier, airunit).</summary>
    public sealed class PropState
    {
        public string PropId;
        public string Kind;
        public int Side;
        public float X, Z, Yaw;
        public int Hp, MaxHp;
        public bool Broken;
    }

    public sealed class PropStateMsg
    {
        public string PropId;
        public int Hp;
        public bool Broken;
    }

    public sealed class UseGadgetMsg
    {
        public string Gadget;
        public float X, Z;          // FRAG: where to land
    }

    public sealed class GadgetEventMsg
    {
        public string UserId;
        public string Gadget;
        public string Stage;
        public float X, Z;
        public float Seconds;       // frag fuse or smoke duration
        public List<PlayerDamage> PlayerDamages = new List<PlayerDamage>();
        public int Hp;              // user's HP after a medkit
        public string Reason;       // DENIED only
    }

    public sealed class BarrelState
    {
        public string BarrelId;
        public float X, Y, Z;
        public float BlastRadius;
        public bool Exploded;
    }

    public sealed class WallSpec
    {
        public string WallId;
        public int Side;            // which player's cover this wall belongs to
        public float X, Z;          // bottom-centre of the wall in world space
        public float Yaw;           // degrees around +Y
        public float Width, Height, Thickness;
        public int CellCm = 10;     // micro-grid cell size in centimetres
        public int Hp = 3, MaxHp = 3; // hits left; 0 = gone
    }

    public sealed class WallImpactMsg
    {
        public string WallId;
        public float LocalX;        // metres from the wall's left edge (wall-local +X)
        public float LocalY;        // metres from the wall's bottom
        public float Radius;        // metres; always decided by the server
        public int Seed;
        public int ImpactIndex;     // index into impactHistory; used to derive chunk ids
        public bool Shatter;        // the last hit: the whole wall comes down
    }

    public sealed class ChunkTransformMsg
    {
        public string ChunkId;
        public string WallId;
        public float[] Pos;         // [x,y,z]
        public float[] Rot;         // [x,y,z,w]
    }

    public sealed class StateSyncMsg
    {
        public bool Full;
        public string State;
        public int Round;
        public string ActiveShooterId;
        public string DefenderId;
        public string ChunkAuthorityId;
        public float Timer;
        public int ShotsLeft;
        public string ArenaId;
        public bool SuddenDeath;
        public float SmokeLeft;
        public List<PlayerState> Players = new List<PlayerState>();
        public List<BarrelState> Barrels = new List<BarrelState>();
        public List<PropState> Props;                   // only when Full
        public List<WallSpec> Walls;                    // only when Full
        public List<WallImpactMsg> ImpactHistory;       // only when Full
        public List<ChunkTransformMsg> SettledChunks;   // only when Full
    }

    public sealed class PlayerMoveMsg
    {
        public string UserId;       // stamped by the server when relaying
        public float X, Y, Z;
        public string Stance;
    }

    public sealed class AimUpdateMsg
    {
        public string UserId;       // stamped by the server when relaying
        public float[] Origin;
        public float[] Dir;
    }

    /// <summary>Something a bullet went through on its way, in order.</summary>
    public sealed class PierceMsg
    {
        public string Kind;         // WALL, PROP or COVER
        public string Id;
        public float[] LocalHit;    // [x,y] wall-local metres (WALL only)
        public float[] WorldHit;    // [x,y,z] where it went in
    }

    public sealed class ShotFiredMsg
    {
        public string HitType;      // where it ended: BODY, HEAD, BARREL or MISS
        public string TargetId;
        public string BarrelId;
        public List<PierceMsg> Pierced;
        public float[] WorldHit;    // [x,y,z]
        public float[] Origin;      // [x,y,z] muzzle
        public float[] Dir;         // [x,y,z]
    }

    public sealed class ShotResultMsg
    {
        public string ShooterId;
        public bool Valid;
        public string HitType;
        public string TargetId;
        public int DamageDealt;
        public int RemainingHp;
        public bool IsHeadshot;
        public bool TurnOver;       // the hit ended the turn
        public List<PierceMsg> Pierced;
        public int ShotsLeft;
        public float[] Origin;
        public float[] WorldHit;
        public string Reason;       // set when Valid == false
    }

    public sealed class PlayerDamage
    {
        public string UserId;
        public int Damage;
        public int RemainingHp;
    }

    public sealed class BarrelExplodeMsg
    {
        public string BarrelId;
        public float BlastRadius;
        public int Seed;
        public float[] Pos;
        public List<WallImpactMsg> AffectedWalls = new List<WallImpactMsg>();
        public List<PlayerDamage> PlayerDamages = new List<PlayerDamage>();
    }

    public sealed class TurnTimeoutMsg
    {
        public string NextShooterId;
        public string NextState;
    }

    public sealed class Reward
    {
        public int Coins;
        public int Trophies;
        public int Gems;
        public int Streak;
        public int FirstWin;        // extra coins for the first win of the day, on top of Coins
        public int Xp;
        public int Level;           // after the duel; 0 = the duel paid nothing
        public int LevelsUp;
        public int LevelCoins;      // on top of Coins and Gems
        public int LevelGems;
        public int Stars;           // towards the supply crate
        public MatchStats Stats;
    }

    public sealed class MatchStats
    {
        public int Shots;
        public int Hits;
        public int Headshots;
        public int Damage;
        public int CoverBroken;
    }

    public sealed class MatchOverMsg
    {
        public string WinnerId;
        public string Reason;       // "KO" | "FORFEIT" | "ROUND_LIMIT"
        public Dictionary<string, Reward> Rewards = new Dictionary<string, Reward>();
    }

    public sealed class BotShotMsg
    {
        public string ShooterId;
        public float[] Origin;
        public float[] Dir;
    }
}
