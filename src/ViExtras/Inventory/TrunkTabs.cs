using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using GTA;
using GTA.Native;
using ViExtras.Inventory;

namespace ViExtras
{
    /// <summary>
    /// The trunk's tabs (3.0 inventory plan, D), with GTA6Hud chain step 39: GTA6Hud draws the strip (WEAPONS |
    /// OUTFITS | ACCESSORIES | BAGS; Q or LB / RB) and keeps WEAPONS, its 3D guns. This draws the other three as a list
    /// at the right and runs them:
    ///   OUTFITS      up to 5 outfits. R puts a copy of what you're wearing in an empty row; E wears one (what you
    ///                had on takes its row). Components 1 (the mask) and 9 (the story masks, a bag) stay as they are.
    ///   ACCESSORIES  3 masks, 3 hats, 3 glasses. R puts the one you wear in an empty row of its kind (off you);
    ///                E wears one (the one you had on, if any, takes its row).
    ///   BAGS         the stash bags in this trunk (StashBag): E takes one, R stores the one you wear.
    /// OUTFITS and ACCESSORIES are the personal vehicle's only; any car's trunk has BAGS (and GTA6Hud's WEAPONS).
    /// Saved in ViExtras\Save\trunk_&lt;character&gt;_&lt;plate&gt;.txt: "outfit &lt;numbers&gt;" and
    /// "acc mask|hat|glasses &lt;drawable&gt; &lt;texture&gt;" lines (the bags stay in StashBag's own save).
    /// Also hands GTA6Hud [Inventory] SparesToTrunk: a gun over the wheel's slot limit goes to the personal
    /// vehicle's trunk when it fits, else it's dropped as before.
    /// </summary>
    public sealed class TrunkTabs : Script
    {
        private const string Tag = "TrunkTabs";
        internal static bool On;

        private const int MaxOutfits = 5, PerKind = 3;
        private static readonly string[] Kinds = { "mask", "hat", "glasses" };
        private static readonly string[] KindRows = { "MASK", "HAT", "GLASSES" };

        private readonly bool _spares;
        private long _pushAt;

        private bool _looked;
        private object _hud;
        private FieldInfo _trunkVehicle;

        // the trunk shown
        private string _file;
        private readonly List<int[]> _outfits = new List<int[]>();
        private readonly int[] _accD = new int[Kinds.Length * PerKind], _accT = new int[Kinds.Length * PerKind];
        private int _tab = -1, _row;
        private bool _upWas, _downWas, _eWas, _rWas;

        public TrunkTabs()
        {
            Paths.Init(this);
            bool inv = Config.Get("Inventory", "Enabled", true);
            On = inv && Config.Get("Inventory", "TrunkTabs", true);
            _spares = inv && Config.Get("Inventory", "SparesToTrunk", true);
            Tick += OnTick;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!GameReady.Now) return;
            try
            {
                if (RealTime.Ms >= _pushAt)
                {
                    _pushAt = RealTime.Ms + 1000;
                    HudInv.PushTrunkTabs(On);
                    HudInv.PushSpares(_spares);
                }
                int tab = On ? TrunkApi.Tab : -1;
                if (tab < TrunkApi.Outfits) { _tab = -1; return; }
                Ped me = Game.Player.Character;
                Vehicle car = TrunkCar();
                if (me == null || !me.Exists() || car == null) return;
                if (tab != _tab) { _tab = tab; _row = 0; _upWas = _downWas = _eWas = _rWas = true; }
                if (tab != TrunkApi.Bags) LoadFor(me, car);
                Run(me, car, tab);
            }
            catch (Exception ex)
            {
                Log.Write(Tag, ex.ToString());
                _tab = -1;
            }
        }

        private Vehicle TrunkCar()
        {
            if (!_looked)
            {
                object hud = HudBridge.Gta6Hud();
                if (hud == null) return null;
                _looked = true;
                _hud = hud;
                _trunkVehicle = hud.GetType().GetField("_trunkVehicle", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            }
            try
            {
                Vehicle v = _trunkVehicle?.GetValue(_hud) as Vehicle;
                return v != null && v.Exists() ? v : null;
            }
            catch { return null; }
        }

        // ================================================================ the rows

        private int RowCount(Vehicle car, int tab)
        {
            if (tab == TrunkApi.Outfits) return MaxOutfits;
            if (tab == TrunkApi.Accessories) return Kinds.Length * PerKind;
            if (StashBag.Me == null) return 0;
            return StashBag.Me.InTrunk(car).Count + (StashBag.Me.Worn() != null ? 1 : 0);
        }

        private string Label(Vehicle car, int tab, int row)
        {
            if (tab == TrunkApi.Outfits) return Tr.T("OUTFIT") + " " + (row + 1).ToString(CultureInfo.InvariantCulture);
            if (tab == TrunkApi.Accessories) return KindRows[row / PerKind];
            List<StashBag.Bag> bags = StashBag.Me.InTrunk(car);
            return row < bags.Count ? "STASH BAG" : "YOUR BAG";
        }

        private string Value(Vehicle car, int tab, int row)
        {
            if (tab == TrunkApi.Outfits) return row < _outfits.Count ? "STORED" : "EMPTY";
            if (tab == TrunkApi.Accessories) return _accD[row] >= 0 ? "STORED" : "EMPTY";
            List<StashBag.Bag> bags = StashBag.Me.InTrunk(car);
            StashBag.Bag b = row < bags.Count ? bags[row] : StashBag.Me.Worn();
            if (b == null) return "";
            string v = row < bags.Count && b.Loot > 0 ? "$" + b.Loot.ToString("N0", CultureInfo.InvariantCulture) + "  " : "";
            return v + b.Guns.Count.ToString(CultureInfo.InvariantCulture) + " / 2";
        }

        // E: wear / take out
        private string VerbE(Ped me, Vehicle car, int tab, int row)
        {
            if (tab == TrunkApi.Outfits) return row < _outfits.Count && !me.IsInVehicle() ? "WEAR" : null;
            if (tab == TrunkApi.Accessories) return _accD[row] >= 0 ? "WEAR" : null;
            return row < StashBag.Me.InTrunk(car).Count && StashBag.Me.Worn() == null ? "TAKE OUT" : null;
        }

        // R: put in
        private string VerbR(Ped me, Vehicle car, int tab, int row)
        {
            if (tab == TrunkApi.Outfits) return row >= _outfits.Count && _outfits.Count < MaxOutfits ? "PUT IN" : null;
            if (tab == TrunkApi.Accessories) return _accD[row] < 0 && Wearing(me, row / PerKind, out _, out _) ? "PUT IN" : null;
            return row >= StashBag.Me.InTrunk(car).Count && StashBag.Me.Worn() != null && StashBag.Me.InTrunk(car).Count < 3 ? "PUT IN" : null;
        }

        private void Run(Ped me, Vehicle car, int tab)
        {
            int n = RowCount(car, tab);
            bool up = KeyBinds.Down("ListUp") || (Glyphs.UsingPad && Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 172));
            bool dn = KeyBinds.Down("ListDown") || (Glyphs.UsingPad && Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 173));
            bool eKey = KeyBinds.Down("Interact") || KeyBinds.Down("ListAccept") || (Glyphs.UsingPad && Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 201));
            bool rKey = KeyBinds.Down("TrunkSwap") || (Glyphs.UsingPad && Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 203));
            if (n > 0)
            {
                if (up && !_upWas) _row = (_row + n - 1) % n;
                if (dn && !_downWas) _row = (_row + 1) % n;
                _row = Math.Max(0, Math.Min(_row, n - 1));
            }
            bool doE = eKey && !_eWas, doR = rKey && !_rWas;
            _upWas = up; _downWas = dn; _eWas = eKey; _rWas = rKey;
            string e = n > 0 ? VerbE(me, car, tab, _row) : null;
            string r = n > 0 ? VerbR(me, car, tab, _row) : null;
            if (doE && e != null) { ActE(me, car, tab, _row); n = RowCount(car, tab); }
            else if (doR && r != null) { ActR(me, car, tab, _row); n = RowCount(car, tab); }
            if (n > 0)
            {
                _row = Math.Max(0, Math.Min(_row, n - 1));
                e = VerbE(me, car, tab, _row);
                r = VerbR(me, car, tab, _row);
            }
            Draw(car, tab, n, e, r);
        }

        private void ActE(Ped me, Vehicle car, int tab, int row)
        {
            if (tab == TrunkApi.Outfits)
            {
                int[] now = StashBag.OutfitOf(me);
                StashBag.Apply(me, _outfits[row]);
                _outfits[row] = now;
                Save();
                Log.Write(Tag, "wore outfit " + (row + 1) + " from the trunk");
            }
            else if (tab == TrunkApi.Accessories)
            {
                int kind = row / PerKind;
                bool had = Wearing(me, kind, out int d, out int t);
                Wear(me, kind, _accD[row], _accT[row]);
                _accD[row] = had ? d : -1;
                _accT[row] = had ? t : 0;
                Save();
            }
            else
            {
                List<StashBag.Bag> bags = StashBag.Me.InTrunk(car);
                if (row < bags.Count) StashBag.Me.TakeFromTrunk(bags[row]);
            }
        }

        private void ActR(Ped me, Vehicle car, int tab, int row)
        {
            if (tab == TrunkApi.Outfits)
            {
                _outfits.Add(StashBag.OutfitOf(me));
                Save();
                Notice("Outfit stored in the trunk");
            }
            else if (tab == TrunkApi.Accessories)
            {
                int kind = row / PerKind;
                if (!Wearing(me, kind, out int d, out int t)) return;
                _accD[row] = d;
                _accT[row] = t;
                TakeOff(me, kind);
                Save();
            }
            else StashBag.Me.StoreWorn(car);
        }

        // ================================================================ accessories: 0 mask (component 1), 1 hat (prop 0), 2 glasses (prop 1)

        private static bool Wearing(Ped me, int kind, out int d, out int t)
        {
            if (kind == 0)
            {
                d = Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, me, 1);
                t = Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, me, 1);
                return d > 0;
            }
            int slot = kind == 1 ? 0 : 1;
            d = Function.Call<int>(Hash.GET_PED_PROP_INDEX, me, slot);
            t = Math.Max(0, Function.Call<int>(Hash.GET_PED_PROP_TEXTURE_INDEX, me, slot));
            return d >= 0;
        }

        private static void Wear(Ped me, int kind, int d, int t)
        {
            if (kind == 0)
            {
                if (Function.Call<bool>(Hash.IS_PED_COMPONENT_VARIATION_VALID, me, 1, d, t)) Function.Call(Hash.SET_PED_COMPONENT_VARIATION, me, 1, d, t, 0);
                return;
            }
            Function.Call(Hash.SET_PED_PROP_INDEX, me, kind == 1 ? 0 : 1, d, Math.Max(0, t), true);
        }

        private static void TakeOff(Ped me, int kind)
        {
            if (kind == 0) Function.Call(Hash.SET_PED_COMPONENT_VARIATION, me, 1, 0, 0, 0);
            else Function.Call(Hash.CLEAR_PED_PROP, me, kind == 1 ? 0 : 1);
        }

        // ================================================================ drawing

        private void Draw(Vehicle car, int tab, int n, string e, string r)
        {
            float w = 420f, x = Canvas.W - 24f - w, y = TrunkApi.PanelY + 12f, rowH = 40f;
            int shown = Math.Max(1, n);
            Canvas.Rect(x, y, w, 16f + rowH * shown + 54f, Color.FromArgb(200, 12, 12, 16));
            float ry0 = y + 8f;
            if (n == 0)
            {
                TextKit.Draw(tab == TrunkApi.Bags && StashBag.Me != null ? "NO BAGS" : "EMPTY", TextFace.Body, 20f, x + 22f, ry0 + 9f, Color.FromArgb(200, 200, 205));
            }
            for (int i = 0; i < n; i++)
            {
                float ry = ry0 + i * rowH;
                if (i == _row) Canvas.Rect(x + 8f, ry, w - 16f, rowH - 4f, Color.FromArgb(70, 255, 255, 255));
                TextKit.Draw(Label(car, tab, i), TextFace.Body, 20f, x + 22f, ry + 8f, Color.FromArgb(200, 200, 205), TextAlign.Left, false, 0f, w * 0.5f);
                TextKit.Draw(Value(car, tab, i), TextFace.Body, 20f, x + w - 22f, ry + 8f, Color.White, TextAlign.Right, false, 0f, w * 0.45f);
            }
            float py = ry0 + rowH * shown + 14f;
            float kx = x + 22f;
            if (e != null) kx = Hint(KeyBinds.InteractLabel, e, kx, py) + 28f;
            if (r != null) Hint(KeyBinds.Show(KeyBinds.Get("TrunkSwap")), r, kx, py);
        }

        private static float Hint(string key, string word, float x, float y)
        {
            Color c = Color.FromArgb(230, 230, 235);
            TextKit.Draw(key, TextFace.Body, 18f, x, y, c);
            x += TextKit.Measure(key, TextFace.Body, 18f) + 10f;
            TextKit.Draw(word, TextFace.Body, 18f, x, y, c);
            return x + TextKit.Measure(word, TextFace.Body, 18f);
        }

        private static void Notice(string s)
        {
            Feed.Post(s);   // quietfeed, side notes, the sender (Hud\Data\senders.txt)
        }

        // ================================================================ the save

        private static string Safe(string plate)
        {
            var sb = new StringBuilder();
            foreach (char c in (plate ?? "").Trim())
                sb.Append(char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : '_');
            return sb.ToString();
        }

        private void LoadFor(Ped me, Vehicle car)
        {
            string plate = Safe(car.Mods.LicensePlate);
            string file = plate.Length == 0 ? "" : Paths.Save("trunk_" + ((uint)me.Model.Hash).ToString("X8", CultureInfo.InvariantCulture) + "_" + plate + ".txt");
            if (file == _file) return;
            _file = file;
            _outfits.Clear();
            for (int i = 0; i < _accD.Length; i++) { _accD[i] = -1; _accT[i] = 0; }
            if (file.Length == 0 || !File.Exists(file)) return;
            try
            {
                int[] fill = new int[Kinds.Length];
                int size = 24 + StashBag.PropSlots.Length * 2;
                foreach (string line in File.ReadAllLines(file))
                {
                    string[] f = line.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (f.Length == 0 || f[0].StartsWith("#", StringComparison.Ordinal)) continue;
                    if (f[0] == "outfit" && f.Length == size + 1 && _outfits.Count < MaxOutfits)
                    {
                        var o = new int[size];
                        for (int i = 0; i < size; i++) int.TryParse(f[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out o[i]);
                        _outfits.Add(o);
                    }
                    else if (f[0] == "acc" && f.Length == 4)
                    {
                        int kind = Array.IndexOf(Kinds, f[1]);
                        if (kind < 0 || fill[kind] >= PerKind) continue;
                        if (!int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int d) || d < 0) continue;
                        int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int t);
                        int at = kind * PerKind + fill[kind]++;
                        _accD[at] = d;
                        _accT[at] = t;
                    }
                }
            }
            catch (Exception ex) { Log.Write(Tag, "load " + file + ": " + ex.Message); }
        }

        private void Save()
        {
            if (string.IsNullOrEmpty(_file)) { Notice("This car has no plate: its trunk can't keep anything"); return; }
            var sb = new StringBuilder();
            sb.AppendLine("# GTA VI-Inspired HUD trunk: outfit <components and props> | acc mask|hat|glasses <drawable> <texture>");
            foreach (int[] o in _outfits)
            {
                sb.Append("outfit");
                foreach (int v in o) sb.Append(' ').Append(v.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine();
            }
            for (int i = 0; i < _accD.Length; i++)
                if (_accD[i] >= 0)
                    sb.Append("acc ").Append(Kinds[i / PerKind]).Append(' ').Append(_accD[i].ToString(CultureInfo.InvariantCulture))
                      .Append(' ').Append(_accT[i].ToString(CultureInfo.InvariantCulture)).AppendLine();
            try { SaveFile.Write(_file, sb.ToString()); }
            catch (Exception ex) { Log.Write(Tag, "save " + _file + ": " + ex.Message); Notice("Can't save the trunk"); }
        }
    }
}
