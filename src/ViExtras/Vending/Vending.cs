

using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace ViExtras
{
    /// <summary>
    /// At a coffee, soda, water, snack or cigarette machine GTA6Hud's own prompt says BROWSE (the dots disc between the
    /// key and the word, as SERVICES at the pump); E opens the machine's list beside it, as GTA VI's: a rail with a dot
    /// per row and the key in its disc on the one picked, each row the item's effect icons (the status bars' own:
    /// stamina, focus, health) and NAME ($PRICE), three rows at a time. Up / down picks, E buys, Backspace / Esc closes.
    /// While it's open the money shows (both rows, as GTA VI's). Buying pays from the cash, then BuckMe (Cash), and the
    /// item is drunk or eaten at once through GTA6Hud's own consumables (its animation, its effect: the coffee's
    /// stamina boost and the rest); then the right side says what it did, "Stamina buffed" / "Focus buffed" /
    /// "Health buffed", with its icon after it, as GTA VI's. A gumball machine is one prompt: BUY GUMBALL ($1).
    /// GTA's own soda machine scripts (ob_vend1 / ob_vend2) are stopped near one so their prompt doesn't come up too.
    /// Names and prices are GTA VI's, from the clip. On / off: Vending in [Switches].
    ///
    /// 3.0.3, fridges (a community request: "fridges like the vending machines' BROWSE list, in shops and the
    /// characters' houses"): the same BROWSE prompt and list at a fridge. In a store, a fridge is where GTA6Hud's own
    /// shelves keep their drinks (its ShelfSpots for beer, water, soda and energy drinks, grouped per fridge door), and
    /// GTA6Hud's own per-item BUY there steps aside while the list is offered (its ViShelfHoldUntil, chain step 19).
    /// At home (a household fridge model: the safehouses' kitchens) it's the same list, free. On / off: Fridges in
    /// [Switches].
    /// </summary>
    public class Vending : Script
    {
        private const string Tag = "Vending";
        private const float Reach = 1.6f, ScanRadius = 2.4f, PromptLift = 1.05f;
        private const int ScanMs = 300, KillScriptsMs = 500, NoteWaitMs = 12000;
        private const int Stamina = 1, Focus = 2, Health = 4;

        private sealed class Item
        {
            public string Name;
            public int Price, Consumable, Effects;
            public float StaminaSecs, FocusSecs;

            public Item(string name, int price, int consumable, int effects, float staminaSecs, float focusSecs)
            {
                Name = name;
                Price = price;
                Consumable = consumable;
                Effects = effects;
                StaminaSecs = staminaSecs;
                FocusSecs = focusSecs;
            }
        }

        // GTA6Hud's consumables: 3 cigarettes, 7 water, 8 cola, 9 coffee, 11 chocolate, 12 chips. The seconds are the
        // status bars' buffed look and effect (GTA6Hud's Stamina boost and focus buff), so "buffed" is true for each.
        private static readonly Item[] Coffee =
        {
            new Item("COFFEE", 2, 9, Stamina | Focus, 60f, 60f),
            new Item("ESPRESSO", 3, 9, Stamina | Focus, 90f, 90f),
            new Item("HERBAL TEA", 3, 9, Stamina | Focus, 60f, 60f),
            new Item("REGULAR LATTE", 3, 9, Stamina | Focus, 60f, 60f),
        };
        private static readonly Item[] Soda =
        {
            new Item("ECOLA SODA", 2, 8, Stamina | Focus, 45f, 45f),
            new Item("MR ENIGMA SODA", 2, 8, Stamina | Focus, 45f, 45f),
            new Item("SPRUNK SODA", 2, 8, Stamina | Focus, 45f, 45f),
        };
        private static readonly Item[] Water = { new Item("RAINE WATER", 2, 7, Stamina, 30f, 0f) };
        private static readonly Item[] Snacks =
        {
            new Item("FLAMING O'S CHILI CHIPS", 3, 12, Health, 0f, 0f),
            new Item("METEORITE BAR", 1, 11, Health, 0f, 0f),
            new Item("QUADS CHIPS", 3, 12, Health, 0f, 0f),
            new Item("BOCADILLOS CHIPS", 3, 12, Health, 0f, 0f),
            new Item("CANDYBOX MILK CHOCOLATE", 1, 11, Health, 0f, 0f),
        };
        private static readonly Item[] Cigarettes = { new Item("CIGARETTES", 10, 3, Focus, 0f, 120f) };
        // GTA6Hud's consumables: 2 beer, 7 water, 8 cola, 10 sandwich, 16 energy drink. Store prices as the machines'.
        private static readonly Item[] ShopFridge =
        {
            new Item("ECOLA SODA", 2, 8, Stamina | Focus, 45f, 45f),
            new Item("SPRUNK SODA", 2, 8, Stamina | Focus, 45f, 45f),
            new Item("RAINE WATER", 2, 7, Stamina, 30f, 0f),
            new Item("JUNK ENERGY DRINK", 3, 16, Stamina | Focus, 90f, 60f),
            new Item("PISSWASSER BEER", 4, 2, Focus, 0f, 60f),
            new Item("LOGGER BEER", 4, 2, Focus, 0f, 60f),
        };
        private static readonly Item[] HomeFridge =
        {
            new Item("ECOLA SODA", 0, 8, Stamina | Focus, 45f, 45f),
            new Item("RAINE WATER", 0, 7, Stamina, 30f, 0f),
            new Item("PISSWASSER BEER", 0, 2, Focus, 0f, 60f),
            new Item("SANDWICH", 0, 10, Health, 0f, 0f),
        };
        // household and bar fridges (map objects as well as props: GET_CLOSEST_OBJECT_OF_TYPE finds both)
        private static readonly string[] HomeFridgeModels =
        {
            "prop_fridge_01", "prop_fridge_03", "v_res_fridgemoda", "v_res_fridgemodsml",
            "prop_bar_fridge_01", "prop_bar_fridge_02", "prop_bar_fridge_03", "prop_bar_fridge_04",
        };
        // GTA6Hud's shelf items that sit in a store's fridges
        private static readonly int[] FridgeShelfItems = { 2, 7, 8, 16 };
        // FridgeGroup: two drink spots this close are one fridge row (chained, so a whole row of doors is one);
        // FridgeReach: our own BROWSE by facing, as far as GTA6Hud's BUY reaches (a spot's 0.6 radius + 1.1)
        private const float FridgeGroup = 1.3f, FridgeReach = 1.7f, HoldMargin = 0.6f;

        private sealed class Machine
        {
            public Model Model;
            public Item[] Items;
            public bool Gumball, Soda, Fridge, Free;
        }

        // a store fridge: GTA6Hud's drink shelf spots, each with its fridge row
        private readonly List<Vector3> _fridgeSpots = new List<Vector3>();
        private readonly List<int> _fridgeRow = new List<int>();
        private readonly List<Vector3> _rowCentre = new List<Vector3>();
        private readonly List<int> _rowSpots = new List<int>();
        private readonly HashSet<int> _rowLogged = new HashSet<int>();
        private int[] _spotRow;          // by GTA6Hud's ShelfSpots index: the fridge row, or -1 (not a drink spot)
        private Vector3[] _spotPos;
        private float _holdReach = 1.7f + HoldMargin;
        private Func<Ped, int> _findSpot;   // GTA6Hud's FindShelfSpot: the spot its BUY would offer
        private bool _fridgesOn, _fridgeSpotsRead;
        private Model[] _homeFridges;
        private readonly Machine _shopFridge = new Machine { Items = ShopFridge, Fridge = true };
        private readonly Machine _homeFridge = new Machine { Items = HomeFridge, Fridge = true, Free = true };
        private FieldInfo _shelfHold;
        // the fridge in reach: a place (store) or an object (home), in place of _near
        private bool _nearIsSpot;
        private Vector3 _nearSpot;
        private Prop _nearFridge;

        private readonly bool _enabled;
        private readonly List<Machine> _machines = new List<Machine>();
        private Model[] _models;

        // GTA6Hud's pieces
        private bool _looked, _ready;
        private object _hud;
        private Func<Vector3, bool> _focused;
        private Func<bool> _contextDown;
        private Action<float, float, string, string, string, bool, bool, bool> _drawMarker;
        private Action<Vector3> _passiveDot;
        private Action<string> _notify;
        private Action<string> _notice;
        private Action<float, float, float, int, string, string, bool, bool> _promptCircle;
        private Action<float, float, float, Color> _disc;
        private Action<float, float, float, Color> _radioLine;
        private Action<string, float, float, float, float, Color> _pmTex;
        private Action<string, float, float, float, Color, Alignment, GTA.UI.Font, bool> _text;
        private Func<bool> _kitReady;
        private MethodInfo _startConsume, _boost;
        private FieldInfo _consumables, _items, _count, _consumeIndex, _atStationUntil, _invLines, _lineText, _lineAt;
        private FieldInfo _stamina, _boostSeconds, _focusSeconds;
        // the HUD peek and the bars' item preview (GTA6Hud 899de302 on, public static: vi hud\peekpreview_patch)
        private FieldInfo _peekUntil, _previewUntil, _previewStats, _previewHealth, _healthGain;
        private PropertyInfo _canvasWidth;

        // the machine in reach, and the open list
        private Prop _near;
        private Machine _nearKind;
        private long _nextScan, _nextKill;
        private bool _wasDown, _sodaNear;

        // the wallet note GTA6Hud's money patch posts for a purchase ("- $2"): GTA VI shows none for a machine
        private string _hideNote;
        private int _hideUntil;
        private bool _open;
        private int _sel, _top;
        private long _openedAt;

        // what was just bought, waiting to be drunk or eaten
        private Item _pending;
        private int _pendingCount;
        private long _pendingAt;
        private readonly List<string> _noteText = new List<string>();
        private readonly List<int> _noteAt = new List<int>();
        private readonly List<int> _noteIcon = new List<int>();

        public Vending()
        {
            Paths.Init(this);
            _enabled = Config.Get(Config.Switches, "Vending", true);
            if (!_enabled) return;
            Add("prop_vend_coffe_01", Coffee, false, false);
            Add("prop_vend_soda_01", Soda, false, true);
            Add("prop_vend_soda_02", Soda, false, true);
            Add("prop_vend_water_01", Water, false, false);
            Add("prop_vend_snak_01", Snacks, false, false);
            Add("prop_vend_fags_01", Cigarettes, false, false);
            Add("prop_gumball_01", null, true, false);
            Add("prop_gumball_02", null, true, false);
            Add("prop_gumball_03", null, true, false);
            _models = new Model[_machines.Count];
            for (int i = 0; i < _machines.Count; i++) _models[i] = _machines[i].Model;
            _fridgesOn = Config.Get(Config.Switches, "Fridges", true);
            _homeFridges = new Model[HomeFridgeModels.Length];
            for (int i = 0; i < HomeFridgeModels.Length; i++) _homeFridges[i] = new Model(HomeFridgeModels[i]);
            Tick += OnTick;
        }

        private void Add(string model, Item[] items, bool gumball, bool soda)
        {
            _machines.Add(new Machine { Model = new Model(model), Items = items, Gumball = gumball, Soda = soda });
        }

        private bool Look()
        {
            if (_ready) return true;
            object hud = HudBridge.Gta6Hud();
            if (hud == null || _looked) return false;
            _looked = true;
            const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            const BindingFlags Stat = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Type t = hud.GetType();
            _hud = hud;
            _focused = HudBridge.Bind<Func<Vector3, bool>>(hud, t.GetMethod("Focused", Stat, null, new[] { typeof(Vector3) }, null));
            _contextDown = HudBridge.Bind<Func<bool>>(hud, t.GetMethod("ContextDown", Stat, null, Type.EmptyTypes, null));
            _drawMarker = HudBridge.Bind<Action<float, float, string, string, string, bool, bool, bool>>(hud, t.GetMethod("DrawWorldMarker", Own, null,
                new[] { typeof(float), typeof(float), typeof(string), typeof(string), typeof(string), typeof(bool), typeof(bool), typeof(bool) }, null));
            _passiveDot = HudBridge.Bind<Action<Vector3>>(hud, t.GetMethod("PassiveDot", Own, null, new[] { typeof(Vector3) }, null));
            _notify = HudBridge.Bind<Action<string>>(null, t.GetMethod("Notify", Stat, null, new[] { typeof(string) }, null));
            _notice = HudBridge.Bind<Action<string>>(hud, t.GetMethod("InventoryNotice", Own, null, new[] { typeof(string) }, null));
            _promptCircle = HudBridge.Bind<Action<float, float, float, int, string, string, bool, bool>>(hud, t.GetMethod("DrawPromptCircle", Own, null,
                new[] { typeof(float), typeof(float), typeof(float), typeof(int), typeof(string), typeof(string), typeof(bool), typeof(bool) }, null));
            _disc = HudBridge.Bind<Action<float, float, float, Color>>(hud, t.GetMethod("DrawDisc", Own, null,
                new[] { typeof(float), typeof(float), typeof(float), typeof(Color) }, null));
            _radioLine = HudBridge.Bind<Action<float, float, float, Color>>(hud, t.GetMethod("RadioLine", Own, null,
                new[] { typeof(float), typeof(float), typeof(float), typeof(Color) }, null));
            _pmTex = HudBridge.Bind<Action<string, float, float, float, float, Color>>(hud, t.GetMethod("PmTexAt", Own, null,
                new[] { typeof(string), typeof(float), typeof(float), typeof(float), typeof(float), typeof(Color) }, null));
            _text = HudBridge.Bind<Action<string, float, float, float, Color, Alignment, GTA.UI.Font, bool>>(hud, t.GetMethod("DrawText", Own, null,
                new[] { typeof(string), typeof(float), typeof(float), typeof(float), typeof(Color), typeof(Alignment), typeof(GTA.UI.Font), typeof(bool) }, null));
            _kitReady = HudBridge.Bind<Func<bool>>(hud, t.GetMethod("KitReady", Own, null, Type.EmptyTypes, null));
            _startConsume = t.GetMethod("StartConsume", Own, null, new[] { typeof(Ped), typeof(int) }, null);
            _consumables = t.GetField("_consumables", Own);
            _consumeIndex = t.GetField("_consumeIndex", Own);
            _atStationUntil = t.GetField("_atStationUntil", Own);
            _invLines = t.GetField("_invLines", Own);
            _canvasWidth = t.Assembly.GetType("GTA6Hud.Lay", false)?.GetProperty("CanvasWidth", Stat);
            if (_consumables != null)
            {
                _items = _consumables.FieldType.GetField("Items", Own);
                Type item = _items?.FieldType.GetElementType();
                _count = item?.GetField("Count", Own);
                _focusSeconds = _consumables.FieldType.GetField("_focusSeconds", Own);
            }
            const BindingFlags Pub = BindingFlags.Static | BindingFlags.Public;
            _peekUntil = t.GetField("ViHudPeekUntil", Pub);
            _previewUntil = t.GetField("ViBarPreviewUntil", Pub);
            _previewStats = t.GetField("ViBarPreviewStats", Pub);
            _previewHealth = t.GetField("ViBarPreviewHealth", Pub);
            _healthGain = t.Assembly.GetType("GTA6Hud.Ref", false)?.GetField("ConsumableHealthGain", Stat);
            _shelfHold = t.GetField("ViShelfHoldUntil", Pub);
            _findSpot = HudBridge.Bind<Func<Ped, int>>(hud, t.GetMethod("FindShelfSpot", Own, null, new[] { typeof(Ped) }, null));
            if (_shelfHold == null || _findSpot == null)
                Log.Write(Tag, "fridges: GTA6Hud's shelf hold " + (_shelfHold != null) + ", its shelf spot finder " + (_findSpot != null) + " (both are needed for one prompt at a store fridge)");
            _stamina = t.GetField("_stamina", Own);
            if (_stamina != null)
            {
                _boostSeconds = _stamina.FieldType.GetField("_boostSeconds", Own);
                _boost = _stamina.FieldType.GetMethod("Boost", Own, null, new[] { typeof(float) }, null);
            }
            if (_focused == null || _contextDown == null || _drawMarker == null || _promptCircle == null || _disc == null
                || _text == null || _startConsume == null || _items == null || _count == null)
            {
                Log.Write(Tag, "GTA6Hud's pieces weren't all found; the vending machines stay as the game has them");
                return false;
            }
            _ready = true;
            Log.Write(Tag, "on: GTA VI's vending machines");
            return true;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!GameReady.Now || !Look()) return;
            try
            {
                DrawNoteIcons();
                HideCashNote();
                Ped player = Game.Player.Character;
                if (player == null || !player.Exists() || player.IsDead) { Close(); return; }
                long now = RealTime.Ms;
                CheckConsumed(player, now);
                if (now >= _nextScan)
                {
                    _nextScan = now + ScanMs;
                    Scan(player);
                }
                ClaimFridge(player);
                // by distance, not facing: the game's own soda prompt comes up from any side
                if (_sodaNear && now >= _nextKill)
                {
                    _nextKill = now + KillScriptsMs;
                    Function.Call(Hash.TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME, "ob_vend1");
                    Function.Call(Hash.TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME, "ob_vend2");
                }
                if (_open) { HudBridge.HoldPause(400); List(player); return; }   // Esc closes the list, not the game
                if (!NearValid() || HudBridge.Paused || HudBridge.Busy || HudBridge.UiInTheWay || player.IsInVehicle()) { _wasDown = false; return; }
                HoldShelves();
                // the key is only taken from the game while the prompt is on screen (HudBridge.InteractDown)
                Vector3 at = FrontOfNear(player);
                string label = _nearKind.Gumball ? "BUY GUMBALL ($1)" : "BROWSE";
                bool shown = Prompt(at, label, _nearKind.Gumball);
                bool down = HudBridge.InteractDown(_contextDown, shown);
                bool pressed = down && !_wasDown;
                _wasDown = down;
                if (!shown || !pressed) return;
                if (_nearKind.Gumball) BuyGumball(player);
                else Open();
            }
            catch (Exception ex)
            {
                Log.Write(Tag, ex.Message);
                Close();
            }
        }

        // the nearest machine in reach, in front of the player; while its list is open, that machine until he's away
        private void Scan(Ped player)
        {
            _sodaNear = false;
            if (player.IsInVehicle())
            {
                _near = null;
                _nearKind = null;
                _nearIsSpot = false;
                _nearFridge = null;
                Close();
                return;
            }
            Prop[] props = World.GetNearbyProps(player.Position, ScanRadius, _models);
            Prop pick = null;
            Machine pickKind = null;
            float best = Reach;
            foreach (Prop p in props)
            {
                if (p == null || !p.Exists()) continue;
                Machine m = KindOf(p);
                if (m == null) continue;
                if (m.Soda) _sodaNear = true;
                float d = p.Position.DistanceTo2D(player.Position);
                if (d > best) continue;
                Vector3 to = p.Position - player.Position;
                to.Z = 0f;
                if (to.Length() > 0.05f && Vector3.Dot(Vector3.Normalize(to), player.ForwardVector) < 0.2f) continue;
                best = d;
                pick = p;
                pickKind = m;
            }
            if (_open)
            {
                if (NearValid() && NearPos().DistanceTo2D(player.Position) <= Reach + 0.8f) return;
                Close();
            }
            _near = pick;
            _nearKind = pickKind;
            _nearIsSpot = false;
            _nearFridge = null;
            if (pick == null && _fridgesOn) ScanFridges(player);
        }

        // ---- fridges -----------------------------------------------------------------------

        // A store fridge: GTA6Hud's drink shelf spots, grouped (the spots of one door sit together); read once.
        private void ReadFridgeSpots()
        {
            _fridgeSpotsRead = true;
            try
            {
                FieldInfo f = _hud?.GetType().GetField("ShelfSpots", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                Array spots = f?.GetValue(null) as Array;
                if (spots == null || spots.Length == 0) return;
                Type st = spots.GetValue(0).GetType();
                FieldInfo pos = st.GetField("Position", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                FieldInfo item = st.GetField("Item", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                PropertyInfo posP = pos == null ? st.GetProperty("Position") : null;
                PropertyInfo itemP = item == null ? st.GetProperty("Item") : null;
                FieldInfo radius = st.GetField("Radius", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                _spotRow = new int[spots.Length];
                _spotPos = new Vector3[spots.Length];
                var idx = new List<int>();
                float maxRadius = 0.6f;
                for (int i = 0; i < spots.Length; i++)
                {
                    object o = spots.GetValue(i);
                    _spotRow[i] = -1;
                    _spotPos[i] = (Vector3)(pos != null ? pos.GetValue(o) : posP.GetValue(o));
                    int it = Convert.ToInt32(item != null ? item.GetValue(o) : itemP?.GetValue(o));
                    if (Array.IndexOf(FridgeShelfItems, it) < 0) continue;
                    if (radius != null) maxRadius = Math.Max(maxRadius, Convert.ToSingle(radius.GetValue(o)));
                    idx.Add(i);
                }
                // rows: drink spots chained within FridgeGroup of each other (every door of a row, however long)
                for (int a = 0; a < idx.Count; a++)
                {
                    if (_spotRow[idx[a]] >= 0) continue;
                    int row = _rowCentre.Count;
                    var stack = new Stack<int>();
                    stack.Push(idx[a]);
                    _spotRow[idx[a]] = row;
                    Vector3 sum = Vector3.Zero;
                    int n = 0;
                    while (stack.Count > 0)
                    {
                        int s = stack.Pop();
                        sum += _spotPos[s];
                        n++;
                        foreach (int t in idx)
                        {
                            if (_spotRow[t] >= 0) continue;
                            if (_spotPos[t].DistanceTo(_spotPos[s]) < FridgeGroup) { _spotRow[t] = row; stack.Push(t); }
                        }
                    }
                    _rowCentre.Add(sum / n);
                    _rowSpots.Add(n);
                }
                foreach (int i in idx) { _fridgeSpots.Add(_spotPos[i]); _fridgeRow.Add(_spotRow[i]); }
                _holdReach = maxRadius + 1.1f + HoldMargin;   // GTA6Hud's FindShelfSpot reaches a spot's radius + 1.1
                Log.Write(Tag, "fridges: " + idx.Count + " drink spots in " + _rowCentre.Count + " store fridge rows from GTA6Hud's shelves; its BUY stands down within " + _holdReach.ToString("0.0") + " m of one");
            }
            catch (Exception ex)
            {
                Log.Write(Tag, "fridges: GTA6Hud's shelf spots not read (" + ex.Message + "); home fridges only");
            }
        }

        // At a store fridge there's one prompt, BROWSE. Every frame, before anything can return early (the list being
        // open among them: while it was, GTA6Hud's BUY came back under it and E bought a Cola), GTA6Hud's per-item BUY is
        // held off near any drink spot, a little further out than it can reach, so it never gets a frame first. Where
        // GTA6Hud would have offered BUY (its own FindShelfSpot: camera aim, not facing), BROWSE is offered at that spot.
        private void ClaimFridge(Ped player)
        {
            if (!_fridgesOn || player.IsInVehicle()) return;
            if (!_fridgeSpotsRead) ReadFridgeSpots();
            if (_fridgeSpots.Count == 0) return;
            Vector3 me = player.Position;
            int row = -1;
            float best = _holdReach;
            for (int i = 0; i < _fridgeSpots.Count; i++)
            {
                Vector3 v = _fridgeSpots[i];
                if (Math.Abs(v.Z - me.Z) > 2.5f) continue;
                float d = v.DistanceTo2D(me);
                if (d > best) continue;
                best = d;
                row = _fridgeRow[i];
            }
            if (row < 0) return;
            _shelfHold?.SetValue(null, Game.GameTime + 400);
            if (_rowLogged.Add(row))
            {
                Vector3 c = _rowCentre[row];
                Log.Write(Tag, "fridge row " + row + " claimed (" + _rowSpots[row] + " drink spots, at " + c.X.ToString("0.0") + ", "
                    + c.Y.ToString("0.0") + ", " + c.Z.ToString("0.0") + "): BROWSE here, GTA6Hud's BUY held off");
            }
            if (_open || _near != null || _nearFridge != null || _findSpot == null) return;
            int n = _findSpot(player);
            if (n < 0 || _spotRow == null || n >= _spotRow.Length || _spotRow[n] < 0) return;
            _nearIsSpot = true;
            _nearSpot = _spotPos[n];
            _nearKind = _shopFridge;
        }

        private void ScanFridges(Ped player)
        {
            if (!_fridgeSpotsRead) ReadFridgeSpots();
            Vector3 me = player.Position;
            float best = FridgeReach;
            foreach (Vector3 v in _fridgeSpots)
            {
                if (Math.Abs(v.Z - me.Z) > 2f) continue;
                float d = v.DistanceTo2D(me);
                if (d > best) continue;
                Vector3 to = v - me;
                to.Z = 0f;
                if (to.Length() > 0.05f && Vector3.Dot(Vector3.Normalize(to), player.ForwardVector) < 0.2f) continue;
                best = d;
                _nearIsSpot = true;
                _nearSpot = v;
                _nearKind = _shopFridge;
            }
            if (_nearIsSpot) return;
            foreach (Model m in _homeFridges)
            {
                int h = Function.Call<int>(Hash.GET_CLOSEST_OBJECT_OF_TYPE, me.X, me.Y, me.Z, ScanRadius, m.Hash, false, false, false);
                if (h == 0) continue;
                Prop p = (Prop)Entity.FromHandle(h);
                if (p == null || !p.Exists()) continue;
                float d = p.Position.DistanceTo2D(me);
                if (d > best) continue;
                Vector3 to = p.Position - me;
                to.Z = 0f;
                if (to.Length() > 0.05f && Vector3.Dot(Vector3.Normalize(to), player.ForwardVector) < 0.2f) continue;
                best = d;
                _nearFridge = p;
                _nearKind = _homeFridge;
            }
        }

        // GTA6Hud's own BUY at its shelf spots steps aside while our fridge list is on offer (chain step 19)
        private void HoldShelves()
        {
            if (_nearIsSpot && _shelfHold != null) _shelfHold.SetValue(null, Game.GameTime + 400);
        }

        private bool NearValid()
        {
            if (_nearIsSpot) return true;
            if (_nearFridge != null) return _nearFridge.Exists();
            return _near != null && _near.Exists();
        }

        private Vector3 NearPos()
        {
            if (_nearIsSpot) return _nearSpot;
            if (_nearFridge != null) return _nearFridge.Position;
            return _near.Position;
        }

        private Vector3 FrontOfNear(Ped player)
        {
            if (_nearIsSpot)
            {
                Vector3 to = player.Position - _nearSpot;
                to.Z = 0f;
                if (to.Length() > 0.01f) to = Vector3.Normalize(to);
                return _nearSpot + to * 0.25f + new Vector3(0f, 0f, 0.15f);
            }
            return Front(player, _nearFridge ?? _near);
        }

        private Machine KindOf(Prop p)
        {
            int h = p.Model.Hash;
            foreach (Machine m in _machines) if (m.Model.Hash == h) return m;
            return null;
        }

        // where the prompt and the list go: on the machine's face nearest the player, at chest height
        private static Vector3 Front(Ped player, Prop p)
        {
            Vector3 to = player.Position - p.Position;
            to.Z = 0f;
            if (to.Length() > 0.01f) to = Vector3.Normalize(to);
            return p.Position + to * 0.45f + new Vector3(0f, 0f, PromptLift);
        }

        private bool Prompt(Vector3 at, string label, bool gumball)
        {
            if (!GTA.UI.Screen.IsSphereVisible(at, 0.4f)) return false;
            if (!_focused(at))
            {
                _passiveDot?.Invoke(at);
                return false;
            }
            var p = GTA.UI.Screen.WorldToScreen(at, true);
            if (p.X <= 0f && p.Y <= 0f) return false;
            float x = p.X * 1.5f, y = p.Y * 1.5f;
            _drawMarker(x, y, label, "cross", "E", false, true, true);
            if (gumball && _kitReady != null && _kitReady() && _pmTex != null) Badge(Health, x + U(42f), y, U(26f), 255);
            return true;
        }

        private void Open()
        {
            if (_nearKind == null || _nearKind.Items == null || _nearKind.Items.Length == 0) return;
            _open = true;
            _sel = 0;
            _top = 0;
            _openedAt = RealTime.Ms;
        }

        private void Close()
        {
            _open = false;
        }

        // the machine's list: GTA6Hud's SERVICES choices (DrawServicesChoices), a row per item
        private void List(Ped player)
        {
            if (!NearValid() || HudBridge.Paused) { Close(); return; }
            HoldShelves();
            Item[] items = _nearKind.Items;
            // while browsing the HUD peeks, bars and money, as GTA VI's (GTA6Hud's ViHudPeekUntil; on an older GTA6Hud
            // only the money, through its "at a station" timer)
            int until = Game.GameTime + 250;
            if (_peekUntil != null) _peekUntil.SetValue(null, until);
            else if (_atStationUntil != null) _atStationUntil.SetValue(_hud, until + 50);
            // the controls: the list's, not the player's (he stands still at the machine)
            Game.DisableControlThisFrame(GTA.Control.MoveLeftRight);
            Game.DisableControlThisFrame(GTA.Control.MoveUpDown);
            Game.DisableControlThisFrame(GTA.Control.Enter);
            Game.DisableControlThisFrame(GTA.Control.Duck);
            Game.DisableControlThisFrame(GTA.Control.Cover);
            Game.DisableControlThisFrame(GTA.Control.Reload);
            Game.DisableControlThisFrame(GTA.Control.MeleeAttackLight);
            Game.DisableControlThisFrame(GTA.Control.MeleeAttackAlternate);
            Game.DisableControlThisFrame(GTA.Control.MoveUpOnly);
            Game.DisableControlThisFrame(GTA.Control.MoveDownOnly);
            Game.DisableControlThisFrame(GTA.Control.MoveLeftOnly);
            Game.DisableControlThisFrame(GTA.Control.MoveRightOnly);
            Game.DisableControlThisFrame(GTA.Control.Attack);
            Game.DisableControlThisFrame(GTA.Control.Aim);
            Game.DisableControlThisFrame(GTA.Control.Jump);
            Game.DisableControlThisFrame(GTA.Control.Sprint);
            Game.DisableControlThisFrame(GTA.Control.Phone);
            Game.DisableControlThisFrame(GTA.Control.FrontendPauseAlternate);
            Game.DisableControlThisFrame(GTA.Control.SelectWeapon);
            bool up = JustPressed(GTA.Control.FrontendUp) || JustPressed(GTA.Control.MoveUpOnly);
            bool dn = JustPressed(GTA.Control.FrontendDown) || JustPressed(GTA.Control.MoveDownOnly);
            bool back = JustPressed(GTA.Control.FrontendCancel) || JustPressed(GTA.Control.FrontendPauseAlternate);
            bool down = _contextDown();
            bool buy = (down && !_wasDown || JustPressed(GTA.Control.FrontendAccept)) && RealTime.Ms - _openedAt > 250;
            _wasDown = down;
            if (up) _sel = (_sel + items.Length - 1) % items.Length;
            if (dn) _sel = (_sel + 1) % items.Length;
            _top = Math.Max(0, _sel - 1);
            if (up || dn) Audio.PlaySoundFrontend("NAV_UP_DOWN", "HUD_FRONTEND_DEFAULT_SOUNDSET");
            if (back)
            {
                Audio.PlaySoundFrontend("BACK", "HUD_FRONTEND_DEFAULT_SOUNDSET");
                Close();
                return;
            }
            Vector3 at = FrontOfNear(player);
            var p = GTA.UI.Screen.WorldToScreen(at, true);
            if (!(p.X <= 0f && p.Y <= 0f)) Draw(p.X * 1.5f, p.Y * 1.5f, items);
            Preview(player, items[_sel], until);
            if (buy) Buy(player, items[_sel]);
        }

        // the picked item previewed on the bars, as GTA VI's (meterItemPreviewType): stamina and focus their buffed
        // look, health a segment for what it heals (GTA6Hud's own snack heal, [Consumables] HealthGain)
        private void Preview(Ped player, Item it, int until)
        {
            if (_previewUntil == null || _previewStats == null) return;
            int bits = ((it.Effects & Health) != 0 ? 1 : 0) | ((it.Effects & Stamina) != 0 ? 2 : 0) | ((it.Effects & Focus) != 0 ? 4 : 0);
            float add = 0f;
            if ((bits & 1) != 0 && _healthGain != null)
            {
                float max = player.MaxHealthFloat, floor = player.FatalInjuryHealthThreshold;
                if (floor < 0f || floor >= max) floor = 0f;
                float span = max - floor;
                if (span > 1f)
                {
                    float now = Math.Max(0f, Math.Min(1f, (player.HealthFloat - floor) / span));
                    add = Math.Max(0f, Math.Min(1f - now, Convert.ToSingle(_healthGain.GetValue(null)) / span));
                }
            }
            _previewStats.SetValue(null, bits);
            _previewHealth?.SetValue(null, add);
            _previewUntil.SetValue(null, until);
        }

        private static bool JustPressed(GTA.Control c)
        {
            return Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)c);
        }

        private void Draw(float x, float y, Item[] items)
        {
            float pitch = U(37.5f);
            int n = items.Length;
            int first = Math.Max(0, _top - 1), last = Math.Min(n - 1, _top + 3);
            int inFirst = Math.Max(first, _top), inLast = Math.Min(last, _top + 2);
            if (_radioLine != null)
            {
                Color full = Color.FromArgb(150, 225, 225, 225), faint = Color.FromArgb(40, 225, 225, 225);
                if (inLast > inFirst) _radioLine(x, y + (inFirst - _top) * pitch, y + (inLast - _top) * pitch, full);
                if (first < inFirst) _radioLine(x, y + (first - _top) * pitch, y + (inFirst - _top) * pitch, faint);
                if (last > inLast) _radioLine(x, y + (inLast - _top) * pitch, y + (last - _top) * pitch, faint);
            }
            long cash = long.MaxValue;
            try { cash = Cash.Spendable; } catch { }
            bool kit = _kitReady != null && _kitReady() && _pmTex != null;
            for (int i = first; i <= last; i++)
            {
                Item it = items[i];
                int r = i - _top;
                bool picked = i == _sel;
                bool ghost = r < 0 || r > 2;
                float ry = y + r * pitch;
                int alpha = ghost ? 60 : 255;
                if (picked) _promptCircle(x, ry, 25f / 30f, 255, "cross", "E", false, true);
                else _disc(x, ry, U(13.5f), Color.FromArgb(alpha * 240 / 255, 240, 240, 240));
                float d = U(picked ? 27f : 24f), step = U(picked ? 35f : 29.5f);
                float ix = x + U(picked ? 45f : 44f), tx = x + U(25f);
                if (kit)
                {
                    for (int e = 0; e < 3; e++)
                    {
                        int fx = e == 0 ? Stamina : e == 1 ? Focus : Health;
                        if ((it.Effects & fx) == 0) continue;
                        Badge(fx, ix, ry, d, alpha);
                        tx = ix + U(picked ? 23f : 20.5f);
                        ix += step;
                    }
                }
                float cap = picked ? 16f : 14f;
                bool gated = it.Price > 0 && cash < it.Price;
                Color words = gated ? Color.FromArgb(alpha, 147, 155, 161) : Color.FromArgb(alpha, 255, 255, 255);
                _text(it.Price > 0 ? it.Name + " ($" + it.Price + ")" : it.Name, tx, ry - U(cap * 0.733f), cap, words,
                    Alignment.Left, GTA.UI.Font.ChaletComprimeCologne, true);
                if (gated && picked)
                    _text("Not enough cash", tx, ry + U(cap * 0.5f), 11f, Color.FromArgb(alpha * 220 / 255, 194, 201, 206),
                        Alignment.Left, GTA.UI.Font.ChaletComprimeCologne, true);
            }
        }

        // an effect's icon as GTA VI's: the status bar's own badge (GTA6Hud's hud_bar_*) in a ring of its colour
        private void Badge(int effect, float cx, float cy, float d, int alpha)
        {
            string tex;
            Color ring;
            if (effect == Stamina) { tex = "hud_bar_stamina"; ring = Color.FromArgb(165, 215, 219); }
            else if (effect == Focus) { tex = "hud_bar_ability"; ring = Color.FromArgb(132, 105, 195); }
            else { tex = "hud_bar_health"; ring = Color.FromArgb(255, 158, 181); }
            _disc(cx, cy, d, Color.FromArgb(alpha, ring.R, ring.G, ring.B));
            float b = d * 0.86f;
            _pmTex(tex, cx - b * 0.5f, cy - b * 0.5f, b, b, Color.FromArgb(alpha, 255, 255, 255));
        }

        // GTA6Hud's Lay.U: its reference units to canvas pixels
        private static float U(float v)
        {
            return v * 1.6023738f;
        }

        private void Buy(Ped player, Item it)
        {
            if (Cash.Spendable < it.Price)
            {
                Audio.PlaySoundFrontend("ERROR", "HUD_FRONTEND_DEFAULT_SOUNDSET");
                Say("Not enough cash");
                return;
            }
            if (_consumeIndex != null && (int)_consumeIndex.GetValue(_hud) >= 0)
            {
                Audio.PlaySoundFrontend("ERROR", "HUD_FRONTEND_DEFAULT_SOUNDSET");
                return;   // still busy with the last one
            }
            if (it.Price > 0 && !Cash.Spend(it.Price))
            {
                Say("Payment failed");
                return;
            }
            Audio.PlaySoundFrontend("PURCHASE", "HUD_LIQUOR_STORE_SOUNDSET");
            HideNoteFor(it.Price);
            Close();
            // into GTA6Hud's consumables and straight into his hand: its own animation and effect
            IList list = _items.GetValue(_consumables.GetValue(_hud)) as IList;
            if (list == null || it.Consumable < 0 || it.Consumable >= list.Count) return;
            object entry = list[it.Consumable];
            int count = (int)_count.GetValue(entry) + 1;
            _count.SetValue(entry, count);
            _pending = it;
            _pendingCount = count;
            _pendingAt = RealTime.Ms;
            _startConsume.Invoke(_hud, new object[] { player, it.Consumable });
            Log.Write(Tag, "bought " + it.Name + " for $" + it.Price);
        }

        private void BuyGumball(Ped player)
        {
            if (Cash.Spendable < 1 || !Cash.Spend(1))
            {
                Audio.PlaySoundFrontend("ERROR", "HUD_FRONTEND_DEFAULT_SOUNDSET");
                Say("Not enough cash");
                return;
            }
            Audio.PlaySoundFrontend("PURCHASE", "HUD_LIQUOR_STORE_SOUNDSET");
            HideNoteFor(1);
            player.Health = Math.Min(player.MaxHealth, player.Health + 5);
            Note("Health buffed", Health);
        }

        // once GTA6Hud has drunk or eaten it (its count went back down and nothing's in hand), say what it did
        private void CheckConsumed(Ped player, long now)
        {
            if (_pending == null) return;
            if (now - _pendingAt > NoteWaitMs) { _pending = null; return; }
            if (_consumeIndex != null && (int)_consumeIndex.GetValue(_hud) >= 0) return;
            IList list = _items.GetValue(_consumables.GetValue(_hud)) as IList;
            if (list == null) { _pending = null; return; }
            int count = (int)_count.GetValue(list[_pending.Consumable]);
            if (count >= _pendingCount) return;    // not used yet
            Item it = _pending;
            _pending = null;
            // the status bars' buffed look and effect (GTA6Hud's own): stamina boost, focus buff; never shortened
            try
            {
                object st = _stamina?.GetValue(_hud);
                if (it.StaminaSecs > 0f && st != null && _boost != null
                    && (_boostSeconds == null || (float)_boostSeconds.GetValue(st) < it.StaminaSecs))
                    _boost.Invoke(st, new object[] { it.StaminaSecs });
                object cons = _consumables.GetValue(_hud);
                if (it.FocusSecs > 0f && cons != null && _focusSeconds != null && (float)_focusSeconds.GetValue(cons) < it.FocusSecs)
                    _focusSeconds.SetValue(cons, it.FocusSecs);
            }
            catch (Exception ex)
            {
                Log.Write(Tag, "buff: " + ex.Message);
            }
            if ((it.Effects & Stamina) != 0) Note("Stamina buffed", Stamina);
            if ((it.Effects & Focus) != 0) Note("Focus buffed", Focus);
            if ((it.Effects & Health) != 0) Note("Health buffed", Health);
        }

        // a line in GTA6Hud's own notices on the right, its icon drawn after it here
        private void Note(string text, int icon)
        {
            if (_notice == null) return;
            _notice(text);
            _noteText.Add(text);
            _noteAt.Add(Game.GameTime);
            _noteIcon.Add(icon);
            if (_noteText.Count > 8)
            {
                _noteText.RemoveAt(0);
                _noteAt.RemoveAt(0);
                _noteIcon.RemoveAt(0);
            }
        }

        private void DrawNoteIcons()
        {
            if (_noteText.Count == 0 || _invLines == null || _pmTex == null || _kitReady == null || !_kitReady()) return;
            int game = Game.GameTime;
            for (int k = _noteText.Count - 1; k >= 0; k--)
            {
                if (game - _noteAt[k] >= 3000 || game < _noteAt[k])
                {
                    _noteText.RemoveAt(k);
                    _noteAt.RemoveAt(k);
                    _noteIcon.RemoveAt(k);
                }
            }
            if (_noteText.Count == 0 || HudBridge.Paused || ScreenCover.Covered || HudBridge.Busy || HudBridge.HudMenuOpen) return;
            IList lines = _invLines.GetValue(_hud) as IList;
            if (lines == null) return;
            float right = (_canvasWidth != null ? (float)_canvasWidth.GetValue(null) : 1920f) - 38f;
            for (int i = 0; i < lines.Count; i++)
            {
                object line = lines[i];
                if (line == null) continue;
                if (!LineFields(line)) return;
                string text = _lineText.GetValue(line) as string;
                int at = (int)_lineAt.GetValue(line);
                for (int k = 0; k < _noteText.Count; k++)
                {
                    if (_noteText[k] != text || Math.Abs(_noteAt[k] - at) > 2) continue;
                    int age = game - at;
                    float fade = Math.Min(1f, age / 180f) * Math.Min(1f, (3000 - age) / 450f);
                    if (fade <= 0.01f) break;
                    const float d = 30f;   // as the money notes' icon (MoneyVi): right + 6, centred on the line
                    Badge(_noteIcon[k], right + 6f + d * 0.5f, 410f + i * 40f + 17f, d, (int)(255 * fade));
                    break;
                }
            }
        }

        private bool LineFields(object line)
        {
            if (_lineText == null)
            {
                _lineText = line.GetType().GetField("Text", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                _lineAt = line.GetType().GetField("At", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            }
            return _lineText != null && _lineAt != null;
        }

        // GTA6Hud's money patch turns a cash change into a note ("- $2", MoneyVi's ViNote); GTA VI shows none for a
        // machine, only the wallet row for a moment, so that one note is taken back out
        private void HideNoteFor(int price)
        {
            _hideNote = "- $" + price;
            _hideUntil = Game.GameTime + 2500;
        }

        private void HideCashNote()
        {
            if (_hideNote == null || _invLines == null) return;
            if (Game.GameTime > _hideUntil) { _hideNote = null; return; }
            IList lines = _invLines.GetValue(_hud) as IList;
            if (lines == null) return;
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                object line = lines[i];
                if (line == null || !LineFields(line)) continue;
                if (_lineText.GetValue(line) as string != _hideNote) continue;
                lines.RemoveAt(i);
                _hideNote = null;
                return;
            }
        }

        private void Say(string text)
        {
            if (_notify != null) _notify(text);
            else Feed.Post(text);   // quietfeed, side notes, the sender (Hud\Data\senders.txt)
        }
    }
}
