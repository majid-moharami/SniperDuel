using System.Collections.Generic;
using SniperDuel.Protocol;

namespace SniperDuel.Arena
{
    /// <summary>
    /// Arena layouts. Mirrors ARENAS in server/src/arena.ts. Online, the server sends the walls in the full
    /// STATE_SYNC, so the server is the source of truth; offline practice uses these definitions.
    /// Side 0 stands at z = -SideZ looking +Z, side 1 at z = +SideZ looking -Z.
    /// </summary>
    public static class ArenaLayouts
    {
        public const string DefaultArenaId = "yard";

        public static List<WallSpec> Walls(string arenaId)
        {
            var walls = new List<WallSpec>();
            // Side 0 covers (in front of the south player). Side 1 is the point mirror (x,z) -> (-x,-z).
            AddMirrored(walls, "tall_l", -2.8f, -13f, 2.4f, 2.3f);
            AddMirrored(walls, "low_r", 2.4f, -13.2f, 3.0f, 1.2f);
            AddMirrored(walls, "mid_c", 0.0f, -11.2f, 1.6f, 1.7f);
            return walls;
        }

        public static List<BarrelState> Barrels(string arenaId)
        {
            return new List<BarrelState>
            {
                new BarrelState { BarrelId = "b0_0", X = 0.9f, Y = 0.55f, Z = -12.4f, BlastRadius = 2.6f },
                new BarrelState { BarrelId = "b0_1", X = -4.6f, Y = 0.55f, Z = -12.6f, BlastRadius = 2.6f },
                new BarrelState { BarrelId = "b1_0", X = -0.9f, Y = 0.55f, Z = 12.4f, BlastRadius = 2.6f },
                new BarrelState { BarrelId = "b1_1", X = 4.6f, Y = 0.55f, Z = 12.6f, BlastRadius = 2.6f },
            };
        }

        static void AddMirrored(List<WallSpec> walls, string name, float x, float z, float width, float height)
        {
            walls.Add(new WallSpec { WallId = "w0_" + name, Side = 0, X = x, Z = z, Yaw = 0f, Width = width, Height = height, Thickness = 0.3f, CellCm = 10 });
            walls.Add(new WallSpec { WallId = "w1_" + name, Side = 1, X = -x, Z = -z, Yaw = 180f, Width = width, Height = height, Thickness = 0.3f, CellCm = 10 });
        }
    }
}
