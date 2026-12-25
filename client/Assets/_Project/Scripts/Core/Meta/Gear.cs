using System.Collections.Generic;

namespace SniperDuel.Meta
{
    public enum GearSlot { Head, Vest, Pack, Boots }

    public sealed class GearInfo
    {
        public string Id, Name, About;
        public GearSlot Slot;
        public int Price;
        public bool InGems;
    }

    /// <summary>
    /// Equipment worn over an outfit. Bought once for the whole account, then worn by any hero. What a hero wears is
    /// kept as "head,vest,pack,boots": empty = what belongs to the outfit, "none" = nothing. Mirrors GEAR in server/src/config.ts.
    /// </summary>
    public static class GearCatalog
    {
        public const string None = "none";
        public const int Slots = 4;

        static readonly List<GearInfo> list = new List<GearInfo>();
        static readonly Dictionary<string, GearInfo> byId = new Dictionary<string, GearInfo>();
        public static IReadOnlyList<GearInfo> All => list;

        static GearCatalog()
        {
            Add(GearSlot.Head, "head_boonie", "Boonie Hat", "Wide soft brim, webbing band and chin cord.", 200);
            Add(GearSlot.Head, "head_beanie", "Winter Beanie", "Heavy knit with snow goggles.", 200);
            Add(GearSlot.Head, "head_beret", "Service Beret", "Wool beret with a metal badge.", 250);
            Add(GearSlot.Head, "head_cap", "Range Cap", "Ball cap with a radio headset.", 300);
            Add(GearSlot.Head, "head_field", "Field Helmet", "Covered steel helmet with dust goggles.", 400);
            Add(GearSlot.Head, "head_ballistic", "Ballistic Helmet", "High-cut shell, side rails and ear defenders.", 600);
            Add(GearSlot.Head, "head_ghillie", "Ghillie Hood", "Netting with leaves and burlap.", 700);
            Add(GearSlot.Head, "head_breacher", "Breacher Helmet", "Full cut with neck guard and raised visor.", 800);
            Add(GearSlot.Head, "head_nvg", "Night Vision Helmet", "Four-tube goggles on a high-cut shell.", 1000);
            Add(GearSlot.Head, "head_race", "Racing Helmet", "Gloss shell with a flip-up visor.", 600);
            Add(GearSlot.Head, "head_crown", "Golden Circlet", "Seven points and one ruby.", 25, true);
            Add(GearSlot.Head, "head_visor", "Neon Visor", "Lit eye band with ear units.", 30, true);

            Add(GearSlot.Vest, "vest_recon", "Recon Harness", "Belt, braces, canteen and small pouches.", 300);
            Add(GearSlot.Vest, "vest_rig", "Chest Rig", "Four magazines across the chest, crossed straps.", 400);
            Add(GearSlot.Vest, "vest_carrier", "Plate Carrier", "Plates, magazine pouches and a radio.", 600);
            Add(GearSlot.Vest, "vest_ghillie", "Ghillie Mantle", "Leaves and burlap over the shoulders.", 700);
            Add(GearSlot.Vest, "vest_heavy", "Assault Armour", "Heavy plates with neck and shoulder guards.", 1000);

            Add(GearSlot.Pack, "pack_hydration", "Hydration Pack", "Slim water carrier with a drinking hose.", 250);
            Add(GearSlot.Pack, "pack_assault", "Assault Pack", "Compact three-day pack.", 350);
            Add(GearSlot.Pack, "pack_drag", "Drag Bag", "Padded rifle case worn across the back.", 450);
            Add(GearSlot.Pack, "pack_radio", "Radio Pack", "Field radio with handset and whip antenna.", 500);
            Add(GearSlot.Pack, "pack_ruck", "Field Rucksack", "Large frame pack with a bedroll.", 600);
            Add(GearSlot.Pack, "pack_cape", "Royal Cape", "Crimson velvet with a golden hem.", 25, true);
            Add(GearSlot.Pack, "pack_cyber", "Neon Reactor", "Two glowing coils.", 30, true);

            Add(GearSlot.Boots, "boots_combat", "Combat Boots", "Polished black leather, eight eyelets.", 200);
            Add(GearSlot.Boots, "boots_desert", "Desert Boots", "Tan suede with a ripstop shaft.", 250);
            Add(GearSlot.Boots, "boots_jungle", "Jungle Boots", "Canvas shaft and drain vents.", 250);
            Add(GearSlot.Boots, "boots_winter", "Winter Boots", "Insulated, with a fur collar.", 350);
            Add(GearSlot.Boots, "boots_mountain", "Mountain Boots", "Waxed leather, rubber rand, speed hooks.", 400);
            Add(GearSlot.Boots, "boots_tactical", "Tactical Boots", "Light, with a side zip.", 400);
            Add(GearSlot.Boots, "boots_armoured", "Armoured Boots", "Shin and toe plates with buckles.", 700);
            Add(GearSlot.Boots, "boots_racer", "Racing Boots", "Gloss leather in team colours.", 500);
            Add(GearSlot.Boots, "boots_royal", "Royal Boots", "Polished oxblood with golden laces.", 20, true);
            Add(GearSlot.Boots, "boots_cyber", "Neon Boots", "Dark plates with lit laces.", 25, true);
        }

        static void Add(GearSlot slot, string id, string name, string about, int price, bool gems = false)
        {
            var g = new GearInfo { Slot = slot, Id = id, Name = name, About = about, Price = price, InGems = gems };
            list.Add(g);
            byId[id] = g;
        }

        public static GearInfo Get(string id) => id != null && byId.TryGetValue(id, out var g) ? g : null;

        /// <summary>Four entries, one per slot; anything unknown or in the wrong slot reads as empty.</summary>
        public static string[] Split(string worn)
        {
            var parts = (worn ?? "").Split(',');
            var r = new string[Slots];
            for (int i = 0; i < Slots; i++)
            {
                string id = i < parts.Length ? parts[i] : "";
                var g = Get(id);
                r[i] = id == None && i != (int)GearSlot.Boots || g != null && (int)g.Slot == i ? id : "";
            }
            return r;
        }

        public static string Join(string[] parts)
        {
            string s = string.Join(",", parts);
            return s == ",,," ? "" : s;
        }

        /// <summary>What is really on the hero: own choices first, then what belongs to the outfit. Null = nothing there.</summary>
        public static string[] Resolve(string outfit, string worn)
        {
            var own = Split(worn);
            var set = Outfits.Get(outfit).Set;
            for (int i = 0; i < Slots; i++)
            {
                if (own[i] == "") own[i] = set[i];
                if (own[i] == None) own[i] = null;
            }
            return own;
        }
    }
}
