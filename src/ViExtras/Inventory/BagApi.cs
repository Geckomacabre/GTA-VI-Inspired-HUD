using System;
using System.Reflection;
using GTA;

namespace ViExtras.Inventory
{
    /// <summary>
    /// The stash bag as other scripts (and GTA6Hud's wheel) see it. GTA6Hud chain step 39 (ViInventory) adds the
    /// wheel's BAG tab and the trunk's tabs; the state goes both ways through public static fields of
    /// GTA6Hud.GTA6Hud, found here by reflection (HudInv). With a GTA6Hud older than step 39 none is there:
    /// InWheel stays false and the bag keeps its own page (B / R3) and its STORE BAG prompt at a trunk.
    /// </summary>
    public static class BagApi
    {
        /// <summary>A stash bag is on the player's back.</summary>
        public static bool Worn { get; internal set; }

        /// <summary>GTA6Hud's wheel is open on the BAG tab: the bag's page is drawn in the wheel.</summary>
        public static bool InWheel => HudInv.BagTab;
    }

    /// <summary>The trunk's tabs (GTA6Hud step 39): which one is showing at an open trunk.</summary>
    public static class TrunkApi
    {
        public const int Weapons = 0, Outfits = 1, Accessories = 2, Bags = 3;

        /// <summary>The open trunk's tab, or -1 when no trunk is open (or GTA6Hud has no tabs).</summary>
        public static int Tab => HudInv.TrunkTab;

        /// <summary>The open trunk is the personal vehicle's.</summary>
        public static bool Owned => HudInv.TrunkOwned;

        /// <summary>Canvas y (1080 high) where a panel under GTA6Hud's tab strip may start.</summary>
        public static float PanelY => HudInv.PanelY;
    }

    /// <summary>GTA6Hud step 39's fields (the contract is in tools\il_patch\chain\39_inventory\helper\ViInventory.cs).</summary>
    internal static class HudInv
    {
        private const string Tag = "Inventory";
        private static bool _looked;
        private static FieldInfo _bagWorn, _trunkTabs, _spares, _bagTab, _bagTabAt, _trunkTab, _trunkTabAt, _trunkOwned, _panelY;

        /// <summary>True when GTA6Hud has step 39 (every field below is there).</summary>
        public static bool Present
        {
            get { Look(); return _bagWorn != null; }
        }

        private static void Look()
        {
            if (_looked) return;
            object hud = HudBridge.Gta6Hud();
            if (hud == null) return;
            _looked = true;
            Type t = hud.GetType();
            const BindingFlags S = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            FieldInfo bagWorn = F(t, "_viBagWorn", S, typeof(bool));
            FieldInfo trunkTabs = F(t, "_viTrunkTabs", S, typeof(bool));
            FieldInfo spares = F(t, "_viSparesToTrunk", S, typeof(bool));
            FieldInfo bagTab = F(t, "_viBagTab", S, typeof(bool));
            FieldInfo bagTabAt = F(t, "_viBagTabAt", S, typeof(int));
            FieldInfo trunkTab = F(t, "_viTrunkTab", S, typeof(int));
            FieldInfo trunkTabAt = F(t, "_viTrunkTabAt", S, typeof(int));
            FieldInfo trunkOwned = F(t, "_viTrunkOwned", S, typeof(bool));
            FieldInfo panelY = F(t, "_viTrunkPanelY", S, typeof(float));
            if (bagWorn == null || trunkTabs == null || spares == null || bagTab == null || bagTabAt == null || trunkTab == null
                || trunkTabAt == null || trunkOwned == null || panelY == null)
            {
                Log.Write(Tag, "GTA6Hud has no wheel BAG tab or trunk tabs (chain step 39): the bag keeps its own page");
                return;
            }
            _bagWorn = bagWorn; _trunkTabs = trunkTabs; _spares = spares; _bagTab = bagTab; _bagTabAt = bagTabAt;
            _trunkTab = trunkTab; _trunkTabAt = trunkTabAt; _trunkOwned = trunkOwned; _panelY = panelY;
            Log.Write(Tag, "GTA6Hud's wheel BAG tab and trunk tabs found");
        }

        private static FieldInfo F(Type t, string name, BindingFlags flags, Type type)
        {
            FieldInfo f = t.GetField(name, flags);
            return f != null && f.FieldType == type ? f : null;
        }

        private static void Set(FieldInfo f, object v)
        {
            try { if (f != null) f.SetValue(null, v); } catch { }
        }

        private static object Get(FieldInfo f)
        {
            try { return f?.GetValue(null); } catch { return null; }
        }

        private static bool Fresh(FieldInfo at)
        {
            object v = Get(at);
            return v is int ms && Game.GameTime - ms >= 0 && Game.GameTime - ms < 250;
        }

        public static void PushBag(bool worn) { if (Present) Set(_bagWorn, worn); }
        public static void PushTrunkTabs(bool on) { if (Present) Set(_trunkTabs, on); }
        public static void PushSpares(bool on) { if (Present) Set(_spares, on); }

        public static bool BagTab => Present && Get(_bagTab) is bool b && b && Fresh(_bagTabAt);

        public static int TrunkTab
        {
            get
            {
                if (!Present || !Fresh(_trunkTabAt)) return -1;
                return Get(_trunkTab) is int t ? t : -1;
            }
        }

        public static bool TrunkOwned => Present && Get(_trunkOwned) is bool b && b;

        public static float PanelY => Present && Get(_panelY) is float y && y > 0f ? y : 140f;
    }
}
