using System.Collections.Generic;
using SniperDuel.Protocol;

namespace SniperDuel.Arena
{
    public sealed class PropKind
    {
        public string Kind;
        public int Hits;            // bullets it takes; never more than 3
        public float Width, Height, Depth;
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
            new ArenaInfo { Id = "harbor", Name = "Harbor", About = "Container piers across the water", Trophies = 15 },
            new ArenaInfo { Id = "farm", Name = "Golden Fields", About = "Two barns, a windmill and the harvest", Trophies = 45 },
            new ArenaInfo { Id = "desert", Name = "Red Canyon", About = "Two outposts over a dry gorge", Trophies = 80 },
            new ArenaInfo { Id = "castle", Name = "Moon Castle", About = "Torch-lit ramparts above a moat", Trophies = 120 },
            new ArenaInfo { Id = "snow", Name = "Frost Station", About = "A radar base in the snow", Trophies = 165 },
            new ArenaInfo { Id = "train", Name = "Iron Station", About = "Freight yard between two trains", Trophies = 215 },
            new ArenaInfo { Id = "jungle", Name = "Lost Temple", About = "Mossy ruins above a river", Trophies = 270 },
            new ArenaInfo { Id = "forge", Name = "Ember Forge", About = "A foundry over rivers of lava", Trophies = 330 },
            new ArenaInfo { Id = "neon", Name = "Neon District", About = "Rooftops at night, signs glowing", Trophies = 400 },
            new ArenaInfo { Id = "fair", Name = "Midnight Fair", About = "The old funfair, lights still on", Trophies = 480 },
            new ArenaInfo { Id = "luna", Name = "Luna Base", About = "Moon domes, the Earth overhead", Trophies = 580 },
        };

        public static readonly string[] All = System.Array.ConvertAll(Infos, i => i.Id);
        public static ArenaInfo Info(string id) => System.Array.Find(Infos, i => i.Id == id) ?? Infos[0];

        public static readonly IReadOnlyDictionary<string, PropKind> PropKinds = new Dictionary<string, PropKind>
        {
            ["crate"] = new PropKind { Kind = "crate", Hits = 2, Width = 1f, Height = 1f, Depth = 1f },
            ["sandbags"] = new PropKind { Kind = "sandbags", Hits = 3, Width = 1.8f, Height = 1f, Depth = 0.7f },
            ["barrier"] = new PropKind { Kind = "barrier", Hits = 3, Width = 1.8f, Height = 1f, Depth = 0.6f },
            ["airunit"] = new PropKind { Kind = "airunit", Hits = 2, Width = 1.4f, Height = 1.2f, Depth = 1f },
            ["plate"] = new PropKind { Kind = "plate", Hits = 3, Width = 1.3f, Height = 1.35f, Depth = 0.3f },
            ["bunker"] = new PropKind { Kind = "bunker", Hits = 3, Width = 1.6f, Height = 1.25f, Depth = 0.7f },
            ["hay"] = new PropKind { Kind = "hay", Hits = 2, Width = 1.5f, Height = 1.1f, Depth = 1.1f },
            ["logs"] = new PropKind { Kind = "logs", Hits = 3, Width = 1.9f, Height = 1.05f, Depth = 0.8f },
            ["tires"] = new PropKind { Kind = "tires", Hits = 2, Width = 1.2f, Height = 1.15f, Depth = 1.1f },
            ["stone"] = new PropKind { Kind = "stone", Hits = 3, Width = 1.5f, Height = 1.2f, Depth = 0.7f },
            ["cart"] = new PropKind { Kind = "cart", Hits = 3, Width = 1.7f, Height = 1.3f, Depth = 0.9f },
            ["booth"] = new PropKind { Kind = "booth", Hits = 2, Width = 1.5f, Height = 1.35f, Depth = 0.9f },
            ["pod"] = new PropKind { Kind = "pod", Hits = 3, Width = 1.5f, Height = 1.3f, Depth = 1f },
        };

        /// <summary>Every wall falls to its third bullet.</summary>
        public const int WallHits = 3;

        sealed class Layout
        {
            public (string name, float x, float z, float w, float h)[] Walls;
            public (string kind, float x, float z)[] Props;
            public (float x, float z)[] Barrels;
        }

        // Side 0. A front row of cover near |z| 13 and more places further back.
        static readonly Dictionary<string, Layout> Layouts = new Dictionary<string, Layout>
        {
            ["rooftop"] = new Layout
            {
                Walls = new[] { ("tall_l", -2.8f, -13f, 2.4f, 2.3f), ("mid_c", 0f, -11.2f, 1.6f, 1.7f), ("low_r", 3.5f, -15.4f, 2f, 1.4f) },
                Props = new[] { ("sandbags", 2.3f, -13.2f), ("crate", 4.3f, -13f), ("plate", -0.4f, -15.2f), ("airunit", -3.6f, -16f) },
                Barrels = new[] { (1.1f, -12.4f), (-4.6f, -12.6f) },
            },
            ["harbor"] = new Layout
            {
                Walls = new[] { ("tall_r", 2.9f, -12.9f, 2.2f, 2.3f), ("low_l", -2.6f, -13.2f, 2.8f, 1.4f), ("mid_b", -3.2f, -16f, 2f, 1.7f) },
                Props = new[] { ("crate", 0.2f, -12.8f), ("crate", -4.6f, -12.4f), ("bunker", 0.7f, -15.3f), ("barrier", 3.7f, -15.7f) },
                Barrels = new[] { (1.4f, -12.2f), (4.6f, -12.4f) },
            },
            ["farm"] = new Layout
            {
                Walls = new[] { ("tall_l", -3.2f, -12.6f, 2.2f, 2.2f), ("mid_r", 2.6f, -13.4f, 2.2f, 1.6f), ("low_c", -0.6f, -15.8f, 2.2f, 1.4f) },
                Props = new[] { ("hay", -0.4f, -12.8f), ("hay", 4.2f, -12.1f), ("logs", 2.6f, -16.2f), ("cart", -3.8f, -15.3f) },
                Barrels = new[] { (1f, -12.2f), (4.6f, -14.6f) },
            },
            ["desert"] = new Layout
            {
                Walls = new[] { ("mid_l", -3.4f, -12.7f, 2f, 1.9f), ("mid_r", 1.2f, -13.1f, 2.4f, 1.5f), ("mid_b", 0.7f, -16.5f, 2f, 1.7f) },
                Props = new[] { ("sandbags", -1.2f, -14.8f), ("sandbags", 3.9f, -12.6f), ("bunker", 3.4f, -15.4f), ("stone", -3.1f, -16.5f) },
                Barrels = new[] { (-1.4f, -12.4f), (-4.6f, -14.8f) },
            },
            ["castle"] = new Layout
            {
                Walls = new[] { ("tall_c", 0.4f, -12.8f, 2.2f, 2.3f), ("mid_l", -3.4f, -13.6f, 2f, 1.7f), ("mid_r", 3.4f, -15.2f, 2f, 1.8f) },
                Props = new[] { ("stone", 3.2f, -12.5f), ("stone", -1.2f, -15.6f), ("logs", -3.9f, -16.4f), ("plate", 1.1f, -16.4f) },
                Barrels = new[] { (-1.4f, -12.2f), (4.7f, -13.6f) },
            },
            ["snow"] = new Layout
            {
                Walls = new[] { ("tall_c", 0f, -13.2f, 2.2f, 2.3f), ("low_l", -3.5f, -12.4f, 2f, 1.4f), ("mid_b", 1.7f, -15.9f, 2f, 1.7f) },
                Props = new[] { ("crate", 3.2f, -12.6f), ("crate", 4.4f, -14.8f), ("plate", -2.6f, -15.3f), ("logs", -3.9f, -16.7f) },
                Barrels = new[] { (1.9f, -12.9f), (-4.7f, -14f) },
            },
            ["train"] = new Layout
            {
                Walls = new[] { ("mid_l", -2.8f, -12.4f, 2.4f, 1.8f), ("tall_r", 3.2f, -13.8f, 2f, 2.3f), ("low_c", 0.4f, -16.2f, 2.4f, 1.4f) },
                Props = new[] { ("cart", 0.3f, -13f), ("tires", 4.2f, -12.1f), ("barrier", -3.6f, -15.3f), ("crate", 3.5f, -16.3f) },
                Barrels = new[] { (-1.1f, -12.7f), (-4.6f, -13.7f) },
            },
            ["jungle"] = new Layout
            {
                Walls = new[] { ("mid_l", -2.2f, -12.4f, 1.8f, 1.7f), ("tall_r", 3.4f, -13.4f, 2f, 2.3f), ("mid_b", -2.6f, -16f, 2f, 1.7f) },
                Props = new[] { ("sandbags", 0.6f, -12.9f), ("crate", -4.3f, -13.4f), ("bunker", 0.2f, -15.6f), ("stone", 2.9f, -16.3f) },
                Barrels = new[] { (-0.8f, -12.2f), (4.7f, -12.5f) },
            },
            ["forge"] = new Layout
            {
                Walls = new[] { ("tall_l", -2f, -13.2f, 2.2f, 2.3f), ("mid_r", 2.4f, -12.5f, 2f, 1.7f), ("mid_b", 0.8f, -15.8f, 2.2f, 1.7f) },
                Props = new[] { ("barrier", -4f, -12.1f), ("cart", 4.1f, -14.6f), ("bunker", -2.8f, -16f), ("tires", 3.6f, -16.7f) },
                Barrels = new[] { (0.4f, -12.3f), (-4.6f, -14.4f) },
            },
            ["neon"] = new Layout
            {
                Walls = new[] { ("mid_l", -1.7f, -12.6f, 1.8f, 2f), ("mid_r", 1.9f, -13f, 1.8f, 1.6f), ("tall_b", 2.7f, -16f, 1.8f, 2.2f) },
                Props = new[] { ("airunit", 4.1f, -12.8f), ("barrier", -4f, -13.6f), ("plate", 0.2f, -15.2f), ("tires", -2f, -16.7f) },
                Barrels = new[] { (-3.1f, -12.2f), (-2.9f, -14.6f) },
            },
            ["fair"] = new Layout
            {
                Walls = new[] { ("mid_l", -3.2f, -12.8f, 2f, 1.8f), ("tall_c", 0.2f, -13.6f, 2f, 2.2f), ("low_r", 3.4f, -12.7f, 2.2f, 1.4f) },
                Props = new[] { ("booth", -1.6f, -16f), ("booth", 3.4f, -15.6f), ("crate", -4.2f, -15.2f), ("tires", 1f, -16.7f) },
                Barrels = new[] { (1.7f, -12.1f), (-1.4f, -12.2f) },
            },
            ["luna"] = new Layout
            {
                Walls = new[] { ("mid_l", -2.6f, -12.9f, 2.2f, 1.8f), ("tall_r", 2.6f, -12.7f, 2f, 2.3f), ("mid_b", 0f, -15.7f, 2f, 1.7f) },
                Props = new[] { ("pod", 0f, -12.9f), ("pod", -3.9f, -15.6f), ("plate", 2.8f, -15.6f), ("airunit", 4.2f, -14.4f) },
                Barrels = new[] { (1.2f, -12.1f), (-4.5f, -12.5f) },
            },
        };

        static Layout Of(string arenaId) => Layouts.TryGetValue(arenaId ?? "", out var l) ? l : Layouts[DefaultArenaId];

        public static List<WallSpec> Walls(string arenaId)
        {
            var walls = new List<WallSpec>();
            foreach (var w in Of(arenaId).Walls)
            {
                walls.Add(new WallSpec { WallId = "w0_" + w.name, Side = 0, X = w.x, Z = w.z, Yaw = 0f, Width = w.w, Height = w.h, Thickness = 0.3f, CellCm = 10, Hp = WallHits, MaxHp = WallHits });
                walls.Add(new WallSpec { WallId = "w1_" + w.name, Side = 1, X = -w.x, Z = -w.z, Yaw = 180f, Width = w.w, Height = w.h, Thickness = 0.3f, CellCm = 10, Hp = WallHits, MaxHp = WallHits });
            }
            return walls;
        }

        public static List<PropState> Props(string arenaId)
        {
            var props = new List<PropState>();
            int n = 0;
            foreach (var p in Of(arenaId).Props)
            {
                int hp = PropKinds[p.kind].Hits;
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
