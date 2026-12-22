using System.Collections.Generic;
using SniperDuel.Protocol;

namespace SniperDuel.Arena
{
    public sealed class PropKind
    {
        public string Kind;
        public int Hp;
        public float Width, Height, Depth;
    }

    /// <summary>
    /// Arena layouts. Mirrors server/src/arena.ts; the tables live in docs/GAME_DESIGN.md. Online, the server
    /// sends the geometry in the full STATE_SYNC, so it is the source of truth; practice uses these definitions.
    /// Side 0 stands at z = -SideZ looking +Z, side 1 at z = +SideZ looking -Z and gets the point mirror (x,z) -> (-x,-z).
    /// </summary>
    public static class ArenaLayouts
    {
        public const string DefaultArenaId = "rooftop";
        public static readonly string[] All = { "rooftop", "sunset", "dusk" };

        public static readonly IReadOnlyDictionary<string, PropKind> PropKinds = new Dictionary<string, PropKind>
        {
            ["crate"] = new PropKind { Kind = "crate", Hp = 60, Width = 1.0f, Height = 1.0f, Depth = 1.0f },
            ["sandbags"] = new PropKind { Kind = "sandbags", Hp = 120, Width = 1.8f, Height = 1.0f, Depth = 0.7f },
            ["barrier"] = new PropKind { Kind = "barrier", Hp = 100, Width = 1.8f, Height = 1.0f, Depth = 0.6f },
            ["airunit"] = new PropKind { Kind = "airunit", Hp = 80, Width = 1.4f, Height = 1.2f, Depth = 1.0f },
        };

        public static List<WallSpec> Walls(string arenaId)
        {
            var walls = new List<WallSpec>();
            switch (arenaId)
            {
                case "sunset":
                    AddWall(walls, "tall_r", 2.9f, -12.9f, 2.2f, 2.3f);
                    AddWall(walls, "low_l", -2.6f, -13.2f, 2.8f, 1.4f);
                    break;
                case "dusk":
                    AddWall(walls, "mid_l", -1.7f, -12.6f, 1.8f, 2.0f);
                    AddWall(walls, "mid_r", 1.9f, -13f, 1.8f, 1.6f);
                    break;
                default:
                    AddWall(walls, "tall_l", -2.8f, -13f, 2.4f, 2.3f);
                    AddWall(walls, "mid_c", 0f, -11.2f, 1.6f, 1.7f);
                    break;
            }
            return walls;
        }

        public static List<PropState> Props(string arenaId)
        {
            var props = new List<PropState>();
            switch (arenaId)
            {
                case "sunset":
                    AddProp(props, 0, "airunit", 0.2f, -12.8f);
                    AddProp(props, 1, "crate", -4.6f, -12.4f);
                    break;
                case "dusk":
                    AddProp(props, 0, "barrier", 4.1f, -12.8f);
                    AddProp(props, 1, "sandbags", -4f, -13f);
                    break;
                default:
                    AddProp(props, 0, "sandbags", 2.3f, -13.2f);
                    AddProp(props, 1, "crate", 4.3f, -13f);
                    break;
            }
            return props;
        }

        public static List<BarrelState> Barrels(string arenaId)
        {
            var barrels = new List<BarrelState>();
            switch (arenaId)
            {
                case "sunset": AddBarrel(barrels, 0, 1.4f, -11.8f); AddBarrel(barrels, 1, 4.6f, -12.4f); break;
                case "dusk": AddBarrel(barrels, 0, 0.1f, -12f); AddBarrel(barrels, 1, -2.9f, -11.9f); break;
                default: AddBarrel(barrels, 0, 1.1f, -12.4f); AddBarrel(barrels, 1, -4.6f, -12.6f); break;
            }
            return barrels;
        }

        static void AddWall(List<WallSpec> walls, string name, float x, float z, float width, float height)
        {
            walls.Add(new WallSpec { WallId = "w0_" + name, Side = 0, X = x, Z = z, Yaw = 0f, Width = width, Height = height, Thickness = 0.3f, CellCm = 10 });
            walls.Add(new WallSpec { WallId = "w1_" + name, Side = 1, X = -x, Z = -z, Yaw = 180f, Width = width, Height = height, Thickness = 0.3f, CellCm = 10 });
        }

        static void AddProp(List<PropState> props, int n, string kind, float x, float z)
        {
            int hp = PropKinds[kind].Hp;
            props.Add(new PropState { PropId = "p0_" + n, Kind = kind, Side = 0, X = x, Z = z, Yaw = 0f, Hp = hp, MaxHp = hp });
            props.Add(new PropState { PropId = "p1_" + n, Kind = kind, Side = 1, X = -x, Z = -z, Yaw = 180f, Hp = hp, MaxHp = hp });
        }

        static void AddBarrel(List<BarrelState> barrels, int n, float x, float z)
        {
            barrels.Add(new BarrelState { BarrelId = "b0_" + n, X = x, Y = 0.55f, Z = z, BlastRadius = 2.6f });
            barrels.Add(new BarrelState { BarrelId = "b1_" + n, X = -x, Y = 0.55f, Z = -z, BlastRadius = 2.6f });
        }
    }
}
