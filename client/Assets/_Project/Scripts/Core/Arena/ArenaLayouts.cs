using System.Collections.Generic;
using SniperDuel.Protocol;

namespace SniperDuel.Arena
{
    public sealed class PropKind
    {
        public string Kind;
        public int Hp;
        public float Width, Height, Depth;
        public bool Heavy;          // armoured: bullets never pass, but enough of them (or a barrel) destroy it
    }

    /// <summary>A place to duel in. Opens for good once bestTrophies reaches Trophies.</summary>
    public sealed class ArenaInfo
    {
        public string Id, Name, About;
        public int Trophies;
    }

    /// <summary>
    /// Arena layouts. Mirrors server/src/arena.ts; the tables live in docs/GAME_DESIGN.md. Online, the server
    /// sends the geometry in the full STATE_SYNC, so it is the source of truth; practice uses these definitions.
    /// Side 0 stands at z &lt; 0 looking +Z, side 1 at z &gt; 0 looking -Z and gets the point mirror (x,z) -> (-x,-z).
    /// </summary>
    public static class ArenaLayouts
    {
        public const string DefaultArenaId = "rooftop";

        public static readonly ArenaInfo[] Infos =
        {
            new ArenaInfo { Id = "rooftop", Name = "Rooftops", About = "High above the city at noon", Trophies = 0 },
            new ArenaInfo { Id = "harbor", Name = "Harbor", About = "Container piers across the water", Trophies = 30 },
            new ArenaInfo { Id = "desert", Name = "Red Canyon", About = "Two outposts over a dry gorge", Trophies = 100 },
            new ArenaInfo { Id = "snow", Name = "Frost Station", About = "A radar base in the snow", Trophies = 220 },
            new ArenaInfo { Id = "jungle", Name = "Lost Temple", About = "Mossy ruins above a river", Trophies = 400 },
            new ArenaInfo { Id = "neon", Name = "Neon District", About = "Rooftops at night, signs glowing", Trophies = 650 },
        };

        public static readonly string[] All = System.Array.ConvertAll(Infos, i => i.Id);
        public static ArenaInfo Info(string id) => System.Array.Find(Infos, i => i.Id == id) ?? Infos[0];

        public static readonly IReadOnlyDictionary<string, PropKind> PropKinds = new Dictionary<string, PropKind>
        {
            ["crate"] = new PropKind { Kind = "crate", Hp = 60, Width = 1.0f, Height = 1.0f, Depth = 1.0f },
            ["sandbags"] = new PropKind { Kind = "sandbags", Hp = 120, Width = 1.8f, Height = 1.0f, Depth = 0.7f },
            ["barrier"] = new PropKind { Kind = "barrier", Hp = 100, Width = 1.8f, Height = 1.0f, Depth = 0.6f },
            ["airunit"] = new PropKind { Kind = "airunit", Hp = 80, Width = 1.4f, Height = 1.2f, Depth = 1.0f },
            ["plate"] = new PropKind { Kind = "plate", Hp = 130, Width = 1.3f, Height = 1.35f, Depth = 0.3f, Heavy = true },
            ["bunker"] = new PropKind { Kind = "bunker", Hp = 160, Width = 1.6f, Height = 1.25f, Depth = 0.7f, Heavy = true },
        };

        sealed class Layout
        {
            public (string name, float x, float z, float w, float h)[] Walls;
            public (string kind, float x, float z)[] Props;
            public (float x, float z)[] Barrels;
        }

        // Side 0. A front row of cover near |z| 13 and one or two places further back.
        static readonly Dictionary<string, Layout> Layouts = new Dictionary<string, Layout>
        {
            ["rooftop"] = new Layout
            {
                Walls = new[] { ("tall_l", -2.8f, -13f, 2.4f, 2.3f), ("mid_c", 0f, -11.2f, 1.6f, 1.7f) },
                Props = new[] { ("sandbags", 2.3f, -13.2f), ("crate", 4.3f, -13f), ("plate", -0.4f, -15.2f) },
                Barrels = new[] { (1.1f, -12.4f), (-4.6f, -12.6f) },
            },
            ["harbor"] = new Layout
            {
                Walls = new[] { ("tall_r", 2.9f, -12.9f, 2.2f, 2.3f), ("low_l", -2.6f, -13.2f, 2.8f, 1.4f) },
                Props = new[] { ("crate", 0.2f, -12.8f), ("crate", -4.6f, -12.4f), ("bunker", 0.7f, -15.3f) },
                Barrels = new[] { (1.4f, -12.2f), (4.6f, -12.4f) },
            },
            ["desert"] = new Layout
            {
                Walls = new[] { ("mid_l", -3.4f, -12.7f, 2f, 1.9f), ("mid_r", 1.2f, -13.1f, 2.4f, 1.5f) },
                Props = new[] { ("sandbags", -1.2f, -14.8f), ("sandbags", 3.9f, -12.6f), ("bunker", 3.4f, -15.4f) },
                Barrels = new[] { (-1.4f, -12.4f), (-4.6f, -14.8f) },
            },
            ["snow"] = new Layout
            {
                Walls = new[] { ("tall_c", 0f, -13.2f, 2.2f, 2.3f), ("low_l", -3.5f, -12.4f, 2f, 1.4f) },
                Props = new[] { ("crate", 3.2f, -12.6f), ("crate", 4.4f, -14.8f), ("plate", -2.6f, -15.3f) },
                Barrels = new[] { (1.9f, -12.9f), (-4.7f, -14f) },
            },
            ["jungle"] = new Layout
            {
                Walls = new[] { ("mid_l", -2.2f, -12.4f, 1.8f, 1.7f), ("tall_r", 3.4f, -13.4f, 2f, 2.3f) },
                Props = new[] { ("sandbags", 0.6f, -12.9f), ("crate", -4.3f, -13.4f), ("bunker", 0.2f, -15.6f) },
                Barrels = new[] { (-0.8f, -12.2f), (4.7f, -12.5f) },
            },
            ["neon"] = new Layout
            {
                Walls = new[] { ("mid_l", -1.7f, -12.6f, 1.8f, 2f), ("mid_r", 1.9f, -13f, 1.8f, 1.6f) },
                Props = new[] { ("airunit", 4.1f, -12.8f), ("barrier", -4.2f, -13.6f), ("plate", 0.2f, -15.2f) },
                Barrels = new[] { (0.1f, -12.1f), (-2.9f, -14.4f) },
            },
        };

        static Layout Of(string arenaId) => Layouts.TryGetValue(arenaId ?? "", out var l) ? l : Layouts[DefaultArenaId];

        public static List<WallSpec> Walls(string arenaId)
        {
            var walls = new List<WallSpec>();
            foreach (var w in Of(arenaId).Walls)
            {
                walls.Add(new WallSpec { WallId = "w0_" + w.name, Side = 0, X = w.x, Z = w.z, Yaw = 0f, Width = w.w, Height = w.h, Thickness = 0.3f, CellCm = 10 });
                walls.Add(new WallSpec { WallId = "w1_" + w.name, Side = 1, X = -w.x, Z = -w.z, Yaw = 180f, Width = w.w, Height = w.h, Thickness = 0.3f, CellCm = 10 });
            }
            return walls;
        }

        public static List<PropState> Props(string arenaId)
        {
            var props = new List<PropState>();
            int n = 0;
            foreach (var p in Of(arenaId).Props)
            {
                int hp = PropKinds[p.kind].Hp;
                props.Add(new PropState { PropId = "p0_" + n, Kind = p.kind, Side = 0, X = p.x, Z = p.z, Yaw = 0f, Hp = hp, MaxHp = hp });
                props.Add(new PropState { PropId = "p1_" + n, Kind = p.kind, Side = 1, X = -p.x, Z = -p.z, Yaw = 180f, Hp = hp, MaxHp = hp });
                n++;
            }
            return props;
        }

        public static List<BarrelState> Barrels(string arenaId)
        {
            var barrels = new List<BarrelState>();
            int n = 0;
            foreach (var b in Of(arenaId).Barrels)
            {
                barrels.Add(new BarrelState { BarrelId = "b0_" + n, X = b.x, Y = 0.55f, Z = b.z, BlastRadius = 2.6f });
                barrels.Add(new BarrelState { BarrelId = "b1_" + n, X = -b.x, Y = 0.55f, Z = -b.z, BlastRadius = 2.6f });
                n++;
            }
            return barrels;
        }
    }
}
