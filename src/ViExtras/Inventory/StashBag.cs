using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using ViExtras.Inventory;

namespace ViExtras
{
    /// <summary>
    /// GTA VI's stash bag (Help > INVENTORY: "Stash bags hold robbery loot; value and contents visible in the loadout";
    /// the trunk stores them), as players asked for it: a bag you wear, that holds the loot, a change of clothes, a
    /// spare mask and two guns, and that you can drop or leave in a car's trunk.
    ///
    /// One thing with GTA6Hud's robbery bag: loot going into GTA6Hud's bag (_bag) puts the stash bag on your back,
    /// and the bag's loot is GTA6Hud's _bag while you wear it (its money row, the stash blips and the fence all see it).
    /// Put in a trunk or on the ground, the loot goes with the bag (out of _bag) and comes back when you take it.
    ///
    /// Worn as a bag model on the back (SKEL_Spine3), so the ped's component 9 stays the mask slot (Michael's and
    /// Trevor's story masks): GTA VI wears a mask and a bag together. GTA6Hud's own robbery bag is component 9; while
    /// [Inventory] BagLook = Prop that's put back to what it was, and the prop shows instead. BagLook = Component
    /// leaves GTA6Hud's component 9 bag (no prop).
    ///
    /// The bag's page: B (or hold R3 on foot) while you wear it; [Inventory] BagKey. At an open trunk the same B / R3
    /// stores or takes the bag. (D-pad Left steps the radio; D-pad Right + RB switches character; Y gets in a car and greets; G is
    /// GTA6Hud's cancel and the grenade: none of those.) GTA VI's loadout shows it
    /// as a tab: with GTA6Hud chain step 39 the wheel has a BAG tab (after ITEMS) while the bag is worn, and the page
    /// is drawn in the wheel there; the trunk's BAGS tab (TrunkTabs) stores and takes bags. Without step 39 the B / R3
    /// page and the STORE BAG prompt at a trunk stay. Lost when wasted or busted, as in GTA VI.
    /// Saved per character in ViExtras\Save\bags_&lt;model&gt;.txt.
    /// </summary>
    public sealed class StashBag : Script
    {
        private const string Tag = "StashBag";
        internal static StashBag Me;

        internal enum Where { Worn, Trunk, Ground }

        internal sealed class Gun { public uint Hash; public int Ammo, Tint; public string Comps = ""; }

        internal sealed class Bag
        {
            public Where At;
            public string Plate = "";
            public int CarModel;
            public Vector3 Ground;
            public int Loot;
            public readonly List<Gun> Guns = new List<Gun>();
            public int MaskD = -1, MaskT;
            public int[] Outfit;          // OutfitSlots x (drawable, texture) and props
            public Prop Prop;             // on the ground: the bag model
            public Blip Blip;
            public bool Clothes;          // worn as the character's own clothing bag (component 9), no model on the back
        }

        internal static bool IsEmpty(Bag b) => b.Loot <= 0 && b.Guns.Count == 0 && b.MaskD < 0 && b.Outfit == null;

        private const int MaxGuns = 2;
        internal static readonly int[] PropSlots = { 0, 1, 2, 6, 7 };

        private readonly bool _on;
        private readonly bool _lookProp;
        private readonly Keys _bagKey;
        private readonly string[] _models;
        private readonly string _offsetDefault;
        private readonly bool _clothesBags;
        private readonly bool _goesWhenStashed, _lootPerCharacter, _bagOnBack;   // N15, N26
        private int _hudBagWas;
        private readonly Dictionary<int, List<int>> _clothesBagDrawables = new Dictionary<int, List<int>>();

        private readonly List<Bag> _bags = new List<Bag>();
        private int _char;              // the character's model: whose bags these are
        private Prop _worn;             // the bag model on the back
        private int _wornModel;
        private bool _wasDead, _wasArrested;

        // the page
        private bool _open;
        private int _row;
        private long _padHeldSince = -1;
        private bool _atTrunk;
        private bool _keyWas, _actWas, _closeWas, _upWas, _downWas, _trunkKeyWas, _pickWas;

        // GTA6Hud's pieces (all by reflection; each missing one turns only its part off)
        private bool _looked;
        private object _hud;
        private FieldInfo _bagField, _goodsField, _trunkOpen, _trunkVehicle;
        private MethodInfo _saveRob;
        private FieldInfo _viBagOn, _viBagPed, _viBagWas, _viBagWasTex;
        private bool _comp9Undone;
        private Func<Vector3, bool> _focused;
        private Func<bool> _contextDown;
        private Action<float, float, string, string, string, bool, bool, bool> _drawMarker;
        private Action<string> _notice;
        private MethodInfo _wtGive, _wtRemove, _wtShare;

        public StashBag()
        {
            Paths.Init(this);
            _on = Config.Get("Inventory", "Enabled", true) && Config.Get("Inventory", "StashBag", true);
            if (!_on) return;
            _lookProp = !string.Equals(Config.Get("Inventory", "BagLook", "Prop"), "Component", StringComparison.OrdinalIgnoreCase);
            if (!Enum.TryParse(Config.Get("Inventory", "BagKey", "B"), true, out _bagKey)) _bagKey = Keys.B;
            _models = Config.Get("Inventory", "BagModels", "p_ld_heist_bag_s_pro_o, p_ld_heist_bag_s_1, prop_cs_heist_bag_02, p_ld_heist_bag_01")
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            _offsetDefault = Config.Get("Inventory", "BagOffset", "0.07, -0.20, -0.02, 0, 90, 175");

            _clothesBags = Config.Get("Inventory", "ClothesBags", true);
            _bagOnBack = Config.Get("Inventory", "BagOnBack", true);
            _goesWhenStashed = Config.Get("Inventory", "BagGoesWhenStashed", true);
            _lootPerCharacter = Config.Get("Inventory", "LootStaysWithCharacter", true);
            ParseClothesBags(Config.Get("Inventory", "ClothesBagDrawables", "player_zero:1, player_one:1 6, player_two:1"));
            Me = this;
            Tick += OnTick;
            Aborted += (s, e) => { RemoveWorn(); foreach (Bag b in _bags) Unspawn(b); };
        }

        // ================================================================ GTA6Hud

        private bool Look()
        {
            if (_looked) return _hud != null;
            object hud = HudBridge.Gta6Hud();
            if (hud == null) return false;
            _looked = true;
            _hud = hud;
            const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            const BindingFlags Stat = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Type t = hud.GetType();
            _bagField = t.GetField("_bag", Own);
            _goodsField = t.GetField("_goodsValue", Own);
            _trunkOpen = t.GetField("_trunkOpen", Own);
            _trunkVehicle = t.GetField("_trunkVehicle", Own);
            _saveRob = t.GetMethod("SaveRobState", Own, null, Type.EmptyTypes, null);
            _viBagOn = t.GetField("_viBagOn", Stat);
            _viBagPed = t.GetField("_viBagPed", Stat);
            _viBagWas = t.GetField("_viBagWas", Stat);
            _viBagWasTex = t.GetField("_viBagWasTex", Stat);
            _focused = HudBridge.Bind<Func<Vector3, bool>>(hud, t.GetMethod("Focused", Stat, null, new[] { typeof(Vector3) }, null));
            _contextDown = HudBridge.Bind<Func<bool>>(hud, t.GetMethod("ContextDown", Stat, null, Type.EmptyTypes, null));
            _drawMarker = HudBridge.Bind<Action<float, float, string, string, string, bool, bool, bool>>(hud, t.GetMethod("DrawWorldMarker", Own, null,
                new[] { typeof(float), typeof(float), typeof(string), typeof(string), typeof(string), typeof(bool), typeof(bool), typeof(bool) }, null));
            _notice = HudBridge.Bind<Action<string>>(hud, t.GetMethod("InventoryNotice", Own, null, new[] { typeof(string) }, null));
            Type wt = t.Assembly.GetType("GTA6Hud.WeaponTransfer", false);
            _wtGive = wt?.GetMethod("Give", Stat, null, new[] { typeof(Ped), typeof(WeaponHash), typeof(int) }, null);
            _wtRemove = wt?.GetMethod("Remove", Stat, null, new[] { typeof(Ped), typeof(Weapon) }, null);
            // GitHub #30 (GTA6Hud step 116): the ammo a single gun takes with it; the rest of a shared ammo pool stays
            _wtShare = t.GetMethod("ViDropAmmo", Stat, null, new[] { typeof(Weapon) }, null);
            Log.Write(Tag, "on. GTA6Hud's bag " + (_bagField != null) + ", goods " + (_goodsField != null) + ", trunk " + (_trunkOpen != null && _trunkVehicle != null)
                + ", robbery bag look " + (_viBagOn != null && _viBagWas != null) + ", prompts " + (_drawMarker != null && _focused != null && _contextDown != null)
                + ", weapons " + (_wtGive != null && _wtRemove != null) + "; worn as " + (_lookProp ? "a bag model on the back" : "GTA6Hud's component 9 bag"));
            return true;
        }

        private int HudBag
        {
            get { try { return _bagField != null ? (int)_bagField.GetValue(_hud) : 0; } catch { return 0; } }
            set
            {
                try
                {
                    if (_bagField == null) return;
                    _bagField.SetValue(_hud, Math.Max(0, value));
                    _saveRob?.Invoke(_hud, null);
                }
                catch (Exception ex) { Log.Write(Tag, "loot: " + ex.Message); }
            }
        }

        private int HudGoods
        {
            get { try { return _goodsField != null ? (int)_goodsField.GetValue(_hud) : 0; } catch { return 0; } }
        }

        private void Notice(string s)
        {
            if (_notice != null) _notice(s);
            else Feed.Post(s);   // quietfeed, side notes, the sender (Hud\Data\senders.txt)
        }

        // ================================================================ the tick

        private void OnTick(object sender, EventArgs e)
        {
            if (!GameReady.Now) return;
            try
            {
                Ped me = Game.Player.Character;
                if (me == null || !me.Exists()) return;
                if (!Look()) return;
                int model = me.Model.Hash;
                if (model != _char)
                {
                    // N26: GTA6Hud's robbery loot is one for everyone; on a switch it stays in the old character's worn
                    // bag (Bag.Loot, saved with their bags) and the new character's comes out of theirs
                    if (_lootPerCharacter && _char != 0)
                    {
                        Bag was = Worn();
                        int loot = HudBag;
                        if (was != null && loot > 0) { was.Loot += loot; HudBag = 0; Save(); Log.Write(Tag, "switch: $" + loot + " loot stays in the bag of the character left"); }
                    }
                    RemoveWorn(); foreach (Bag b in _bags) Unspawn(b); _char = model; Load();
                    if (_lootPerCharacter)
                    {
                        Bag now = Worn();
                        if (now != null && now.Loot > 0) { int loot = now.Loot; now.Loot = 0; HudBag = HudBag + loot; Save(); Log.Write(Tag, "switch: $" + loot + " loot back out of this character's bag"); }
                    }
                    _hudBagWas = HudBag;
                }

                // wasted or busted: a worn bag is lost, as in GTA VI
                bool dead = me.IsDead;
                bool arrested = Function.Call<bool>(Hash.IS_PLAYER_BEING_ARRESTED, Game.Player, true);
                if ((dead && !_wasDead) || (arrested && !_wasArrested)) LoseWorn(dead ? "wasted" : "busted");
                _wasDead = dead;
                _wasArrested = arrested;
                if (dead) { Close(); return; }

                // the robbery's loot goes in the stash bag: loot and no bag on the back puts one on
                Bag worn = ClothesBag(me, Worn());
                // N15: the loot left the bag (stashed at a safehouse, fenced): an empty bag model comes off the back.
                // A bag with guns, a mask or clothes in it stays, and so does a clothing bag.
                int hudBag = HudBag;
                if (_goesWhenStashed && worn != null && !worn.Clothes && _hudBagWas > 0 && hudBag <= 0 && IsEmpty(worn))
                {
                    _bags.Remove(worn);
                    worn = null;
                    Close();
                    RemoveWorn();
                    Save();
                    Log.Write(Tag, "the loot is out of the bag ($" + _hudBagWas + "): the empty bag comes off");
                }
                _hudBagWas = hudBag;
                if (worn == null && HudBag > 0)
                {
                    worn = new Bag { At = Where.Worn };
                    _bags.Add(worn);
                    Save();
                    Log.Write(Tag, "the robbery's loot ($" + HudBag + ") is in a stash bag");
                }
                BagApi.Worn = worn != null;
                HudInv.PushBag(worn != null);   // GTA6Hud's wheel offers the BAG tab

                UpdateLook(me, worn);
                Ground(me);
                if (ScreenCover.Covered || HudBridge.Paused) { if (_open) Close(); return; }
                Trunk(me, worn);
                if (worn != null) Page(me, worn);
            }
            catch (Exception ex)
            {
                Log.Write(Tag, ex.ToString());
                Close();
            }
        }

        // "player_one:1 6, player_two:1": per character, the component 9 drawables that are bags
        private void ParseClothesBags(string s)
        {
            foreach (string part in s.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] kv = part.Split(':');
                if (kv.Length != 2) continue;
                string name = kv[0].Trim();
                int model;
                if (!int.TryParse(name, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out model) || name.Length != 8) model = Game.GenerateHash(name);
                var list = new List<int>();
                foreach (string d in kv[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    if (int.TryParse(d, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v > 0) list.Add(v);
                if (list.Count > 0) _clothesBagDrawables[model] = list;
            }
        }

        private bool WearsClothesBag(Ped me)
        {
            if (!_clothesBagDrawables.TryGetValue(me.Model.Hash, out List<int> list)) return false;
            // GTA6Hud's own robbery bag is component 9 too (the stash bag's look, not a bag of its own): while it's on,
            // what counts is the drawable it replaced (_viBagWas), which UpdateLook puts back
            if (_viBagOn != null && _viBagPed != null && _viBagWas != null && (bool)_viBagOn.GetValue(null) && (int)_viBagPed.GetValue(null) == me.Handle)
                return list.Contains((int)_viBagWas.GetValue(null));
            return list.Contains(Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, me, 9));
        }

        // A clothing bag on the back is a worn stash bag (the BAG tab, the bag's page). Taken off with nothing in it,
        // it's gone again; taken off with something in it, it stays a stash bag (the model on the back shows).
        private Bag ClothesBag(Ped me, Bag worn)
        {
            if (!_clothesBags) return worn;
            bool wears = WearsClothesBag(me);
            if (worn == null && wears)
            {
                worn = new Bag { At = Where.Worn, Clothes = true };
                _bags.Add(worn);
                Save();
                Log.Write(Tag, "a clothing bag (component 9 drawable " + Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, me, 9) + ") is worn: it's a stash bag");
            }
            else if (worn != null && worn.Clothes && !wears)
            {
                if (IsEmpty(worn) && HudBag <= 0)
                {
                    _bags.Remove(worn);
                    worn = null;
                    Close();
                    Log.Write(Tag, "the clothing bag was taken off (empty)");
                }
                else
                {
                    worn.Clothes = false;
                    Log.Write(Tag, "the clothing bag was taken off with things in it: kept as a stash bag");
                }
                Save();
            }
            return worn;
        }

        // the bag leaves the back (dropped, into a trunk): a clothing bag comes off the ped and becomes a bag model
        private void TakeOffClothesBag(Bag b)
        {
            if (!b.Clothes) return;
            b.Clothes = false;
            Ped me = Game.Player.Character;
            if (me == null || !me.Exists()) return;
            if (Function.Call<bool>(Hash.IS_PED_COMPONENT_VARIATION_VALID, me, 9, 0, 0))
                Function.Call(Hash.SET_PED_COMPONENT_VARIATION, me, 9, 0, 0, 0);
            // GTA6Hud's robbery bag remembers the drawable it replaced and puts it back when it ends: not the bag
            try
            {
                if (_viBagOn != null && _viBagPed != null && _viBagWas != null && _viBagWasTex != null &&
                    (bool)_viBagOn.GetValue(null) && (int)_viBagPed.GetValue(null) == me.Handle)
                {
                    _viBagWas.SetValue(null, 0);
                    _viBagWasTex.SetValue(null, 0);
                }
            }
            catch (Exception ex) { Log.Write(Tag, "clothing bag: " + ex.Message); }
        }

        internal Bag Worn()
        {
            foreach (Bag b in _bags) if (b.At == Where.Worn) return b;
            return null;
        }

        /// <summary>A bag picked up in the world (Pickups): worn, empty. False if one is on the back already.</summary>
        internal bool GiveBag()
        {
            if (!_on || Worn() != null) return false;
            _bags.Add(new Bag { At = Where.Worn });
            Save();
            return true;
        }

        private void LoseWorn(string how)
        {
            Bag b = Worn();
            if (b == null) return;
            _bags.Remove(b);
            Close();
            RemoveWorn();
            TakeOffClothesBag(b);   // a clothing bag goes with it, or it would be a new (empty) bag on the next tick
            Save();
            Log.Write(Tag, "the worn bag was lost (" + how + "): " + b.Guns.Count + " gun(s), mask " + (b.MaskD >= 0) + ", clothes " + (b.Outfit != null));
        }

        // ================================================================ how it looks

        private void UpdateLook(Ped me, Bag worn)
        {
            // GTA6Hud's robbery bag is component 9 (ViBagUpdate): put it back, the model on the back shows instead
            if (_lookProp && _viBagOn != null && _viBagPed != null && _viBagWas != null && _viBagWasTex != null)
            {
                bool on = (bool)_viBagOn.GetValue(null);
                if (!on) _comp9Undone = false;
                else if (!_comp9Undone && (int)_viBagPed.GetValue(null) == me.Handle)
                {
                    _comp9Undone = true;
                    int d = (int)_viBagWas.GetValue(null), t = (int)_viBagWasTex.GetValue(null);
                    if (Function.Call<bool>(Hash.IS_PED_COMPONENT_VARIATION_VALID, me, 9, d, t))
                        Function.Call(Hash.SET_PED_COMPONENT_VARIATION, me, 9, d, t, 0);
                }
            }
            if (worn == null || !_lookProp || worn.Clothes) { RemoveWorn(); return; }
            if (_worn == null || !_worn.Exists())
            {
                _worn = null;
                Model m = BagModel();
                if (m == null) return;
                Vector3 p = me.Position;
                _worn = World.CreateProp(m, p + new Vector3(0f, 0f, -5f), false, false);
                if (_worn == null) return;
                _wornModel = me.Model.Hash;
                Function.Call(Hash.SET_ENTITY_COLLISION, _worn, false, false);
                float[] o = Offset(me);
                Function.Call(Hash.ATTACH_ENTITY_TO_ENTITY, _worn, me, Function.Call<int>(Hash.GET_PED_BONE_INDEX, me, 24818),
                    o[0], o[1], o[2], o[3], o[4], o[5], false, false, false, false, 2, true);
                m.MarkAsNoLongerNeeded();
                _bagTries = 0;
                _bagLookAt = Game.GameTime + 300;
            }
            else if (_bagOnBack) KeepOnBack(me);
            // not drawn in a vehicle (the seat would cut through it), as GTA VI's own bag isn't
            bool show = !me.IsInVehicle();
            if (_worn.IsVisible != show) _worn.IsVisible = show;
        }

        // Beta 14 (a bag floating beside the character): the bag models' own middles differ, so one offset can't fit them
        // all. Standing upright, the bag's middle is measured against the back; well off it, the offset is corrected along
        // the bone's own directions (read from the game), at most three times. [Inventory] BagOnBack.
        private int _bagTries, _bagLookAt;
        private float _bagDx, _bagDy, _bagDz;

        private void KeepOnBack(Ped me)
        {
            if (_bagTries >= 3 || Game.GameTime < _bagLookAt || me.IsInVehicle() || me.IsRagdoll || me.IsDead || me.IsSwimming || me.IsClimbing
                || Function.Call<bool>(Hash.IS_PED_USING_ANY_SCENARIO, me) || me.Velocity.Length() > 0.3f || me.UpVector.Z < 0.97f
                || Function.Call<bool>(Hash.GET_PED_STEALTH_MOVEMENT, me)) return;
            _bagLookAt = Game.GameTime + 400;
            if (_bagTries == 0) _bagDx = _bagDy = _bagDz = 0f;
            var size = _worn.Model.Dimensions;
            Vector3 middle = _worn.GetOffsetPosition((size.rearBottomLeft + size.frontTopRight) * 0.5f);
            Vector3 bone = BonePoint(me, 0f, 0f, 0f);
            Vector3 want = bone - me.ForwardVector * 0.21f - me.UpVector * 0.05f;
            Vector3 off = want - middle;
            if (off.Length() < 0.14f) { _bagTries = 3; return; }
            Vector3 x = BonePoint(me, 1f, 0f, 0f) - bone, y = BonePoint(me, 0f, 1f, 0f) - bone, z = BonePoint(me, 0f, 0f, 1f) - bone;
            if (x.Length() < 0.9f || y.Length() < 0.9f || z.Length() < 0.9f || off.Length() > 4f) { _bagTries = 3; return; }
            _bagTries++;
            _bagDx += Vector3.Dot(off, x); _bagDy += Vector3.Dot(off, y); _bagDz += Vector3.Dot(off, z);
            float[] o = Offset(me);
            Function.Call(Hash.ATTACH_ENTITY_TO_ENTITY, _worn, me, Function.Call<int>(Hash.GET_PED_BONE_INDEX, me, 24818),
                o[0] + _bagDx, o[1] + _bagDy, o[2] + _bagDz, o[3], o[4], o[5], false, false, false, false, 2, true);
            Log.Write(Tag, "the bag was " + off.Length().ToString("0.00") + " m off the back: moved (offset now "
                + (o[0] + _bagDx).ToString("0.00", CultureInfo.InvariantCulture) + ", " + (o[1] + _bagDy).ToString("0.00", CultureInfo.InvariantCulture)
                + ", " + (o[2] + _bagDz).ToString("0.00", CultureInfo.InvariantCulture) + ")");
        }

        private static Vector3 BonePoint(Ped me, float x, float y, float z)
        {
            return Function.Call<Vector3>(Hash.GET_PED_BONE_COORDS, me, 24818, x, y, z);
        }

        private Model BagModel()
        {
            foreach (string n in _models)
            {
                var m = new Model(n.Trim());
                if (!m.IsValid || !m.IsInCdImage) continue;
                if (!m.Request(1000)) continue;
                return m;
            }
            Log.Write(Tag, "none of [Inventory] BagModels is in the game: the bag isn't drawn");
            return null;
        }

        // [Inventory] BagOffset, or BagOffset_<character model> (e.g. BagOffset_player_one): x, y, z, pitch, roll, yaw
        private float[] Offset(Ped me)
        {
            string s = Config.Get("Inventory", "BagOffset_" + ModelName(me.Model.Hash), "");
            if (string.IsNullOrWhiteSpace(s)) s = _offsetDefault;
            var o = new float[6];
            string[] f = s.Split(',');
            for (int i = 0; i < 6 && i < f.Length; i++) float.TryParse(f[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out o[i]);
            return o;
        }

        private static string ModelName(int hash)
        {
            if (hash == Game.GenerateHash("player_zero")) return "player_zero";
            if (hash == Game.GenerateHash("player_one")) return "player_one";
            if (hash == Game.GenerateHash("player_two")) return "player_two";
            return ((uint)hash).ToString("X8", CultureInfo.InvariantCulture);
        }

        private void RemoveWorn()
        {
            if (_worn != null && _worn.Exists()) _worn.Delete();
            _worn = null;
        }

        // ================================================================ the ground

        private void Ground(Ped me)
        {
            Bag near = null;
            float best = 1.6f;
            foreach (Bag b in _bags)
            {
                if (b.At != Where.Ground) continue;
                float d = b.Ground.DistanceTo(me.Position);
                if (d < 150f) Spawn(b); else Unspawn(b);
                if (d < best && !me.IsInVehicle()) { best = d; near = b; }
            }
            // GTA6Hud's ContextDown takes E from the game for the frame it's asked in. Asked every frame (as before) it left
            // the game's own E prompts dead: now only while PICK UP BAG is on screen, otherwise the key is only looked at.
            if (near == null || Worn() != null || ScreenCover.Covered || HudBridge.UiInTheWay) { _pickWas = HudBridge.InteractDown(_contextDown, false); return; }
            bool shown = Prompt(near.Ground + new Vector3(0f, 0f, 0.35f), "PICK UP BAG");
            bool down = HudBridge.InteractDown(_contextDown, shown);
            bool pressed = down && !_pickWas;
            _pickWas = down;
            if (!shown || !pressed) return;
            PlayAnim(me, "pickup_object", "pickup_low", 1200);
            Unspawn(near);
            near.At = Where.Worn;
            if (near.Loot > 0) { HudBag = HudBag + near.Loot; near.Loot = 0; }
            Save();
            Log.Write(Tag, "bag picked up off the ground");
        }

        private void Spawn(Bag b)
        {
            if (b.Prop != null && b.Prop.Exists()) return;
            Model m = BagModel();
            if (m == null) return;
            b.Prop = World.CreateProp(m, b.Ground, false, true);
            m.MarkAsNoLongerNeeded();
            if (b.Prop == null) return;
            b.Prop.IsPositionFrozen = true;
            if (b.Blip == null || !b.Blip.Exists())
            {
                b.Blip = World.CreateBlip(b.Ground);
                b.Blip.Sprite = (BlipSprite)586;
                b.Blip.Color = BlipColor.Green;
                b.Blip.Scale = 0.7f;
                b.Blip.IsShortRange = true;
                b.Blip.Name = Tr.T("Stash bag");   // a blip's name is set once: in the language of the day
            }
        }

        private static void Unspawn(Bag b)
        {
            if (b.Prop != null && b.Prop.Exists()) b.Prop.Delete();
            b.Prop = null;
            if (b.Blip != null && b.Blip.Exists()) b.Blip.Delete();
            b.Blip = null;
        }

        private void Drop(Ped me, Bag b)
        {
            if (me.IsInVehicle() || Game.IsMissionActive) { Notice("Can't drop the bag now"); return; }
            Close();
            PlayAnim(me, "pickup_object", "putdown_low", 1000);
            b.At = Where.Ground;
            b.Ground = me.Position + me.ForwardVector * 0.6f;
            float z;
            if (World.GetGroundHeight(b.Ground + new Vector3(0f, 0f, 1f), out z)) b.Ground = new Vector3(b.Ground.X, b.Ground.Y, z);
            b.Loot = HudBag;
            if (b.Loot > 0) HudBag = 0;
            RemoveWorn();
            TakeOffClothesBag(b);
            Spawn(b);
            Save();
            Log.Write(Tag, "bag dropped ($" + b.Loot + " loot)");
        }

        // ================================================================ the trunk

        private void Trunk(Ped me, Bag worn)
        {
            _atTrunk = false;
            if (_trunkOpen == null || _trunkVehicle == null) return;
            bool open = false;
            Vehicle car = null;
            try { open = (bool)_trunkOpen.GetValue(_hud); car = _trunkVehicle.GetValue(_hud) as Vehicle; } catch { }
            bool down = Game.IsKeyPressed(_bagKey) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, (int)GTA.Control.FrontendRs);   // B / R3
            bool pressed = down && !_trunkKeyWas;
            _trunkKeyWas = down;
            _atTrunk = open && car != null && car.Exists();
            if (!_atTrunk) return;
            if (TrunkTabs.On && TrunkApi.Tab >= 0) return;   // the trunk's BAGS tab (TrunkTabs) has it
            string plate = car.Mods.LicensePlate ?? "";
            Bag stored = null;
            foreach (Bag b in _bags) if (b.At == Where.Trunk && b.CarModel == car.Model.Hash && string.Equals(b.Plate, plate, StringComparison.OrdinalIgnoreCase)) { stored = b; break; }
            string label = worn != null ? "STORE BAG" : stored != null ? "TAKE BAG" + (stored.Loot > 0 ? "  $" + stored.Loot.ToString("N0", CultureInfo.InvariantCulture) : "") : null;
            if (label == null) return;
            Vector3 at = car.GetOffsetPosition(new Vector3(0f, -car.Model.Dimensions.frontTopRight.Y - 0.1f, 0.6f));
            var p = GTA.UI.Screen.WorldToScreen(at, true);
            if (_drawMarker != null && (p.X > 0f || p.Y > 0f)) _drawMarker(p.X * 1.5f, p.Y * 1.5f, label, "r3", _bagKey.ToString(), false, false, true);
            if (!pressed) return;
            if (worn != null) StoreWorn(car);
            else TakeFromTrunk(stored);
        }

        /// <summary>The bags in this car's trunk (TrunkTabs' BAGS tab).</summary>
        internal List<Bag> InTrunk(Vehicle car)
        {
            var list = new List<Bag>();
            if (car == null || !car.Exists()) return list;
            string plate = car.Mods.LicensePlate ?? "";
            foreach (Bag b in _bags)
                if (b.At == Where.Trunk && b.CarModel == car.Model.Hash && string.Equals(b.Plate, plate, StringComparison.OrdinalIgnoreCase)) list.Add(b);
            return list;
        }

        /// <summary>The worn bag into this car's trunk, the loot with it.</summary>
        internal bool StoreWorn(Vehicle car)
        {
            Bag worn = Worn();
            if (worn == null || car == null || !car.Exists()) return false;
            string plate = car.Mods.LicensePlate ?? "";
            if (string.IsNullOrWhiteSpace(plate)) { Notice("This car has no plate: its trunk can't keep the bag"); return false; }
            worn.At = Where.Trunk;
            worn.Plate = plate;
            worn.CarModel = car.Model.Hash;
            worn.Loot = HudBag;
            if (worn.Loot > 0) HudBag = 0;
            Close();
            RemoveWorn();
            TakeOffClothesBag(worn);
            Save();
            Notice("Bag stored in the trunk");
            Log.Write(Tag, "bag stored in the trunk of " + plate + " ($" + worn.Loot + " loot)");
            return true;
        }

        /// <summary>A bag from a trunk onto the back (not while one is worn).</summary>
        internal bool TakeFromTrunk(Bag stored)
        {
            if (stored == null || stored.At != Where.Trunk || Worn() != null) return false;
            stored.At = Where.Worn;
            if (stored.Loot > 0) { HudBag = HudBag + stored.Loot; stored.Loot = 0; }
            Save();
            Notice("Bag taken from the trunk");
            Log.Write(Tag, "bag taken from the trunk of " + stored.Plate);
            return true;
        }

        // ================================================================ the bag's page

        private static readonly string[] Rows = { "LOOT", "GOODS", "GUN", "GUN", "SPARE MASK", "CHANGE OF CLOTHES", "DROP BAG" };

        private void Page(Ped me, Bag b)
        {
            if (BagApi.InWheel) { WheelPage(me, b); return; }
            if (_inWheel) { _inWheel = false; _keyWas = Game.IsKeyPressed(_bagKey); }
            // B, or hold R3 on foot for half a second (look-behind is held off meanwhile, so the camera doesn't flip)
            bool key = Game.IsKeyPressed(_bagKey);
            bool keyPressed = key && !_keyWas;
            _keyWas = key;
            bool pad = !Function.Call<bool>(Hash.IS_USING_KEYBOARD_AND_MOUSE, 2) && !me.IsInVehicle()
                && Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, (int)GTA.Control.FrontendRs)
                && !Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, (int)GTA.Control.FrontendLs);   // L3 + R3: the special ability (Focus)
            if (pad) Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, (int)GTA.Control.LookBehind, true);
            if (_atTrunk) { _keyWas = key; _padHeldSince = pad ? long.MaxValue : -1; return; }
            bool padOpen = false;
            if (pad) { if (_padHeldSince < 0) _padHeldSince = RealTime.Ms; else if (RealTime.Ms - _padHeldSince >= 500 && _padHeldSince != long.MaxValue) { padOpen = true; _padHeldSince = long.MaxValue; } }
            else _padHeldSince = -1;
            if (!_open)
            {
                if ((keyPressed || padOpen) && !HudBridge.UiInTheWay) { _open = true; _row = 2; Log.Write(Tag, "page open"); }
                return;
            }
            if (keyPressed || padOpen) { Close(); return; }

            HudBridge.HoldPause(400);
            foreach (int c in new[] { 24, 25, 37, 140, 141, 142, 257, 263, 172, 173, 174, 175, 199, 200, 201, 202, 203 })
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, c, true);
            bool up = KeyBinds.Down("ListUp") || (Glyphs.UsingPad && Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 172));
            bool dn = KeyBinds.Down("ListDown") || (Glyphs.UsingPad && Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 173));
            bool act = KeyBinds.Down("Interact") || KeyBinds.Down("ListAccept") || (Glyphs.UsingPad && Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 201));
            bool close = KeyBinds.Down("ListBack") || (Glyphs.UsingPad && Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 202));
            if (up && !_upWas) _row = (_row + Rows.Length - 1) % Rows.Length;
            if (dn && !_downWas) _row = (_row + 1) % Rows.Length;
            bool doAct = act && !_actWas, doClose = close && !_closeWas;
            _upWas = up; _downWas = dn; _actWas = act; _closeWas = close;
            if (doClose) { Close(); return; }
            string verb = Verb(me, b, _row);
            if (doAct && verb != null) Act(me, b, _row);
            if (_open) Draw(me, b, verb);
        }

        // GTA6Hud's wheel on the BAG tab: the page over the ring. The wheel is held open, so there's no close key;
        // no animations either (the wheel slows the game to 0.15).
        private bool _inWheel;

        private void WheelPage(Ped me, Bag b)
        {
            if (!_inWheel)
            {
                _inWheel = true;
                _open = false;
                _row = 2;
                _upWas = _downWas = _actWas = true;
            }
            foreach (int c in new[] { 172, 173, 201 })
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, c, true);
            bool up = KeyBinds.Down("ListUp") || (Glyphs.UsingPad && Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 172));
            bool dn = KeyBinds.Down("ListDown") || (Glyphs.UsingPad && Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 173));
            bool act = KeyBinds.Down("Interact") || KeyBinds.Down("ListAccept") || (Glyphs.UsingPad && Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 201));
            if (up && !_upWas) _row = (_row + Rows.Length - 1) % Rows.Length;
            if (dn && !_downWas) _row = (_row + 1) % Rows.Length;
            bool doAct = act && !_actWas;
            _upWas = up; _downWas = dn; _actWas = act;
            string verb = Verb(me, b, _row);
            if (doAct && verb != null)
            {
                NoAnim = true;
                try { Act(me, b, _row); }
                finally { NoAnim = false; }
                if (Worn() == null) return;   // dropped: the tab goes with it
                verb = Verb(me, b, _row);
            }
            DrawAt(me, b, verb, Canvas.W * 0.5f - 210f, 380f, false);
        }

        private void Close()
        {
            if (_open) Log.Write(Tag, "page closed");
            _open = false;
        }

        private string Verb(Ped me, Bag b, int row)
        {
            switch (row)
            {
                case 2:
                case 3:
                {
                    int i = row - 2;
                    if (i < b.Guns.Count) return "TAKE OUT";
                    Weapon w = me.Weapons.Current;
                    return w != null && w.Hash != WeaponHash.Unarmed && i == b.Guns.Count ? "PUT IN" : null;
                }
                case 4:
                    if (b.MaskD >= 0) return "WEAR";
                    return Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, me, 1) > 0 ? "PUT IN" : null;
                case 5:
                    return b.Outfit != null ? "CHANGE" : "PACK THESE";
                case 6:
                    return "DROP";
            }
            return null;
        }

        private void Act(Ped me, Bag b, int row)
        {
            if (row == 2 || row == 3)
            {
                int i = row - 2;
                if (i < b.Guns.Count) TakeGun(me, b, i);
                else PutGun(me, b);
            }
            else if (row == 4) SwapMask(me, b);
            else if (row == 5) Change(me, b);
            else if (row == 6) Drop(me, b);
            Save();
        }

        private void PutGun(Ped me, Bag b)
        {
            Weapon w = me.Weapons.Current;
            if (w == null || w.Hash == WeaponHash.Unarmed || b.Guns.Count >= MaxGuns) return;
            int ammo = w.Ammo;
            if (_wtShare != null && _wtRemove != null) { try { ammo = (int)_wtShare.Invoke(null, new object[] { w }); } catch { ammo = w.Ammo; } }
            var g = new Gun { Hash = (uint)w.Hash, Ammo = ammo, Tint = Function.Call<int>(Hash.GET_PED_WEAPON_TINT_INDEX, me, (uint)w.Hash) };
            var comps = new StringBuilder();
            try
            {
                foreach (WeaponComponent c in w.Components)
                    if (c.Active) comps.Append(comps.Length > 0 ? ";" : "").Append(((uint)c.ComponentHash).ToString(CultureInfo.InvariantCulture));
            }
            catch { }
            g.Comps = comps.ToString();
            if (_wtRemove != null) _wtRemove.Invoke(null, new object[] { me, w });
            else me.Weapons.Remove(w);
            b.Guns.Add(g);
            Notice(Weapon.GetHumanNameFromHash((WeaponHash)g.Hash) + " in the bag");
        }

        private void TakeGun(Ped me, Bag b, int i)
        {
            Gun g = b.Guns[i];
            b.Guns.RemoveAt(i);
            if (_wtGive != null) _wtGive.Invoke(null, new object[] { me, (WeaponHash)g.Hash, g.Ammo });
            else me.Weapons.Give((WeaponHash)g.Hash, g.Ammo, true, true);
            foreach (string s in g.Comps.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                if (uint.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint c))
                    Function.Call(Hash.GIVE_WEAPON_COMPONENT_TO_PED, me, g.Hash, c);
            if (g.Tint > 0) Function.Call(Hash.SET_PED_WEAPON_TINT_INDEX, me, g.Hash, g.Tint);
        }

        // the worn mask (component 1) into the bag, or the bag's on (and the worn one into the bag)
        private void SwapMask(Ped me, Bag b)
        {
            int d = Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, me, 1);
            int t = Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, me, 1);
            PlayAnim(me, "mp_masks@standard_car@ds@", "put_on_mask", 900);
            if (b.MaskD >= 0)
            {
                Function.Call(Hash.SET_PED_COMPONENT_VARIATION, me, 1, b.MaskD, b.MaskT, 0);
                if (d > 0) { b.MaskD = d; b.MaskT = t; } else b.MaskD = -1;
            }
            else if (d > 0)
            {
                b.MaskD = d; b.MaskT = t;
                Function.Call(Hash.SET_PED_COMPONENT_VARIATION, me, 1, 0, 0, 0);
            }
        }

        // the change of clothes: packed (a copy of what's worn), or swapped with what's worn
        private void Change(Ped me, Bag b)
        {
            int[] now = OutfitOf(me);
            if (b.Outfit == null) { b.Outfit = now; Notice("A change of clothes in the bag"); return; }
            if (me.IsInVehicle()) { Notice("Not in a vehicle"); return; }
            Close();
            PlayAnim(me, "clothingshirt", "try_shirt_positive_a", 2500);
            Apply(me, b.Outfit);
            b.Outfit = now;
            Log.Write(Tag, "changed into the bag's clothes");
        }

        internal static int[] OutfitOf(Ped me)
        {
            var o = new int[12 * 2 + PropSlots.Length * 2];
            for (int c = 0; c < 12; c++)
            {
                o[c * 2] = Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, me, c);
                o[c * 2 + 1] = Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, me, c);
            }
            for (int i = 0; i < PropSlots.Length; i++)
            {
                o[24 + i * 2] = Function.Call<int>(Hash.GET_PED_PROP_INDEX, me, PropSlots[i]);
                o[24 + i * 2 + 1] = Function.Call<int>(Hash.GET_PED_PROP_TEXTURE_INDEX, me, PropSlots[i]);
            }
            return o;
        }

        internal static void Apply(Ped me, int[] o)
        {
            for (int c = 0; c < 12; c++)
            {
                // component 9 stays as it is (the story masks); component 1, the mask, too: the spare mask is its own row
                if (c == 9 || c == 1) continue;
                if (Function.Call<bool>(Hash.IS_PED_COMPONENT_VARIATION_VALID, me, c, o[c * 2], o[c * 2 + 1]))
                    Function.Call(Hash.SET_PED_COMPONENT_VARIATION, me, c, o[c * 2], o[c * 2 + 1], 0);
            }
            for (int i = 0; i < PropSlots.Length; i++)
            {
                int d = o[24 + i * 2], t = o[24 + i * 2 + 1];
                if (d < 0) Function.Call(Hash.CLEAR_PED_PROP, me, PropSlots[i]);
                else Function.Call(Hash.SET_PED_PROP_INDEX, me, PropSlots[i], d, Math.Max(0, t), true);
            }
        }

        private void Draw(Ped me, Bag b, string verb)
        {
            DrawAt(me, b, verb, Canvas.W - 60f - 420f, 300f, true);
        }

        private void DrawAt(Ped me, Bag b, string verb, float x, float y, bool closeHint)
        {
            float w = 420f, rowH = 44f;
            Canvas.Rect(x, y - 70f, w, 70f + rowH * Rows.Length + 64f, Color.FromArgb(200, 12, 12, 16));
            // TextKit: the words in the player's language (Tr), and in the game's own font when the HUD's has no such letters
            TextKit.Draw("STASH BAG", TextFace.Display, 30f, x + 22f, y - 56f, Color.White);
            for (int i = 0; i < Rows.Length; i++)
            {
                float ry = y + i * rowH;
                if (i == _row) Canvas.Rect(x + 8f, ry, w - 16f, rowH - 4f, Color.FromArgb(70, 255, 255, 255));
                TextKit.Draw(Rows[i], TextFace.Body, 20f, x + 22f, ry + 10f, Color.FromArgb(200, 200, 205), TextAlign.Left, false, 0f, w * 0.55f);
                TextKit.Draw(Value(me, b, i), TextFace.Body, 20f, x + w - 22f, ry + 10f, Color.White, TextAlign.Right, false, 0f, w * 0.4f);
            }
            float py = y + rowH * Rows.Length + 14f;
            float kx = x + 22f;
            if (verb != null) kx = Hint(KeyBinds.InteractLabel, verb, kx, py) + 28f;
            if (closeHint) Hint(KeyBinds.Show(KeyBinds.Get("ListBack")), "CLOSE", kx, py);
        }

        // a key and what it does, each word on its own so each is translated on its own
        private static float Hint(string key, string word, float x, float y)
        {
            Color c = Color.FromArgb(230, 230, 235);
            TextKit.Draw(key, TextFace.Body, 18f, x, y, c);
            x += TextKit.Measure(key, TextFace.Body, 18f) + 10f;
            TextKit.Draw(word, TextFace.Body, 18f, x, y, c);
            return x + TextKit.Measure(word, TextFace.Body, 18f);
        }

        private string Value(Ped me, Bag b, int i)
        {
            switch (i)
            {
                case 0: return "$" + HudBag.ToString("N0", CultureInfo.InvariantCulture);
                case 1: return "$" + HudGoods.ToString("N0", CultureInfo.InvariantCulture);
                case 2:
                case 3: return i - 2 < b.Guns.Count ? Weapon.GetHumanNameFromHash((WeaponHash)b.Guns[i - 2].Hash).ToUpperInvariant() : "EMPTY";
                case 4: return b.MaskD >= 0 ? "PACKED" : "EMPTY";
                case 5: return b.Outfit != null ? "PACKED" : "EMPTY";
            }
            return "";
        }

        // ================================================================ helpers

        private bool Prompt(Vector3 at, string label)
        {
            if (_drawMarker == null || _focused == null) return false;
            if (!GTA.UI.Screen.IsSphereVisible(at, 0.3f) || !_focused(at)) return false;
            var p = GTA.UI.Screen.WorldToScreen(at, true);
            if (p.X <= 0f && p.Y <= 0f) return false;
            _drawMarker(p.X * 1.5f, p.Y * 1.5f, label, "cross", "E", false, false, true);
            return true;
        }

        /// <summary>Set while acting from the wheel's BAG tab: no animation then.</summary>
        internal static bool NoAnim;

        internal static void PlayAnim(Ped me, string dict, string name, int ms)
        {
            if (NoAnim) return;
            if (!Function.Call<bool>(Hash.DOES_ANIM_DICT_EXIST, dict)) { Log.Write(Tag, "no animation dictionary " + dict); return; }
            Function.Call(Hash.REQUEST_ANIM_DICT, dict);
            long until = RealTime.Ms + 1000;
            while (!Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, dict) && RealTime.Ms < until) Script.Yield();
            if (!Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, dict)) return;
            Function.Call(Hash.TASK_PLAY_ANIM, me, dict, name, 8f, -8f, ms, 48, 0f, false, false, false);
            Function.Call(Hash.REMOVE_ANIM_DICT, dict);
        }

        // ================================================================ the save

        private string SavePath => Paths.Save("bags_" + ((uint)_char).ToString("X8", CultureInfo.InvariantCulture) + ".txt");

        private void Save()
        {
            if (_char == 0) return;
            var sb = new StringBuilder();
            sb.AppendLine("# GTA VI-Inspired HUD stash bags: where|plate|car model|x|y|z|loot|guns|mask|clothes");
            foreach (Bag b in _bags)
            {
                var guns = new StringBuilder();
                foreach (Gun g in b.Guns)
                    guns.Append(guns.Length > 0 ? "," : "").Append(g.Hash).Append(':').Append(g.Ammo).Append(':').Append(g.Tint).Append(':').Append(g.Comps);
                string outfit = b.Outfit == null ? "" : string.Join(" ", Array.ConvertAll(b.Outfit, v => v.ToString(CultureInfo.InvariantCulture)));
                sb.Append(b.At).Append('|').Append(b.Plate).Append('|').Append(b.CarModel.ToString(CultureInfo.InvariantCulture)).Append('|')
                  .Append(b.Ground.X.ToString("0.00", CultureInfo.InvariantCulture)).Append('|').Append(b.Ground.Y.ToString("0.00", CultureInfo.InvariantCulture)).Append('|')
                  .Append(b.Ground.Z.ToString("0.00", CultureInfo.InvariantCulture)).Append('|').Append(b.Loot.ToString(CultureInfo.InvariantCulture)).Append('|')
                  .Append(guns).Append('|').Append(b.MaskD >= 0 ? b.MaskD + ":" + b.MaskT : "").Append('|').Append(outfit)
                  .Append(b.Clothes ? "|clothes" : "").AppendLine();
            }
            SaveFile.Write(SavePath, sb.ToString());
        }

        private void Load()
        {
            _bags.Clear();
            try
            {
                string path = SavePath;
                if (!File.Exists(path)) return;
                foreach (string line in File.ReadAllLines(path))
                {
                    if (line.Length == 0 || line[0] == '#') continue;
                    string[] f = line.Split('|');
                    if (f.Length < 10 || !Enum.TryParse(f[0], out Where at)) continue;
                    var b = new Bag { At = at, Plate = f[1] };
                    int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out b.CarModel);
                    float.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float gx);
                    float.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float gy);
                    float.TryParse(f[5], NumberStyles.Float, CultureInfo.InvariantCulture, out float gz);
                    b.Ground = new Vector3(gx, gy, gz);
                    int.TryParse(f[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out b.Loot);
                    foreach (string gs in f[7].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string[] p = gs.Split(':');
                        if (p.Length < 3 || !uint.TryParse(p[0], out uint h)) continue;
                        var g = new Gun { Hash = h, Comps = p.Length > 3 ? p[3] : "" };
                        int.TryParse(p[1], out g.Ammo);
                        int.TryParse(p[2], out g.Tint);
                        b.Guns.Add(g);
                    }
                    string[] m = f[8].Split(':');
                    if (m.Length == 2 && int.TryParse(m[0], out int md) && int.TryParse(m[1], out int mt)) { b.MaskD = md; b.MaskT = mt; }
                    if (f[9].Length > 0)
                    {
                        string[] o = f[9].Split(' ');
                        if (o.Length == 24 + PropSlots.Length * 2)
                        {
                            b.Outfit = new int[o.Length];
                            for (int i = 0; i < o.Length; i++) int.TryParse(o[i], out b.Outfit[i]);
                        }
                    }
                    b.Clothes = f.Length > 10 && f[10] == "clothes" && b.At == Where.Worn;
                    // a bag left on the ground is where it was; one worn when the game closed is worn again
                    _bags.Add(b);
                }
                Log.Write(Tag, _bags.Count + " bag(s) for this character from " + path);
            }
            catch (Exception ex) { Log.Write(Tag, "load: " + ex.Message); }
        }
    }
}
