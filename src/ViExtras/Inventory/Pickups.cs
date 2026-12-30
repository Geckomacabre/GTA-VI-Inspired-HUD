using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using GTA;
using GTA.Math;
using GTA.Native;

namespace ViExtras
{
    /// <summary>
    /// Picking things up off the ground, each with its animation, as players asked for (3.0 beta suggestions): a bag
    /// becomes your stash bag (StashBag), a hat or glasses go on and join the owned headwear and eyewear on the
    /// wheel's ITEMS page (GTA6Hud's Clothing.NoteWornProps), food and drink go to GTA6Hud's consumables (off by
    /// default: [Inventory] FoodPickups).
    ///
    /// What can be picked up is scripts\ViExtras\pickups.txt: kind, model, name, and for food the consumable's number
    /// (GTA6Hud's list: 0 snack ... 16 energy drink). Models the game doesn't have are skipped (logged once). Nothing a
    /// mission owns, nothing attached to someone, nothing in a vehicle.
    /// </summary>
    public sealed class Pickups : Script
    {
        private const string Tag = "Pickups";
        private const float Reach = 1.6f;
        private const int ScanMs = 250;

        private sealed class Kind
        {
            public string What;     // BAG, HAT, GLASSES, FOOD
            public Model Model;
            public string Name;
            public int Item = -1;
        }

        private readonly List<Kind> _kinds = new List<Kind>();
        private readonly bool _on, _food;
        private long _scanAt;
        private Prop _near;
        private Kind _nearKind;
        private bool _wasDown;

        private bool _looked;
        private object _hud;
        private Func<Vector3, bool> _focused;
        private Func<bool> _contextDown;
        private Action<float, float, string, string, string, bool, bool, bool> _drawMarker;
        private Action<string> _notice;
        private MethodInfo _noteWorn;
        private FieldInfo _consumables;
        private MethodInfo _consAdd;

        public Pickups()
        {
            Paths.Init(this);
            _on = Config.Get("Inventory", "Enabled", true) && Config.Get("Inventory", "Pickups", true);
            _food = Config.Get("Inventory", "FoodPickups", false);
            if (!_on) return;
            Read();
            if (_kinds.Count == 0) return;
            Tick += OnTick;
        }

        private void Read()
        {
            string path = Path.Combine(Paths.Root, "pickups.txt");
            if (!File.Exists(path)) { Log.Write(Tag, "no " + path + ": nothing to pick up"); return; }
            var missing = new List<string>();
            foreach (string raw in File.ReadAllLines(path))
            {
                string l = raw.Trim();
                if (l.Length == 0 || l[0] == '#') continue;
                string[] f = l.Split('\t');
                if (f.Length < 3) continue;
                var k = new Kind { What = f[0].Trim().ToUpperInvariant(), Model = new Model(f[1].Trim()), Name = f[2].Trim().ToUpperInvariant() };
                if (f.Length > 3) int.TryParse(f[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out k.Item);
                if (k.What == "FOOD" && !_food) continue;
                if (k.What != "BAG" && k.What != "HAT" && k.What != "GLASSES" && k.What != "FOOD") continue;
                if (!k.Model.IsValid || !k.Model.IsInCdImage) { missing.Add(f[1].Trim()); continue; }
                _kinds.Add(k);
            }
            Log.Write(Tag, _kinds.Count + " kinds of things to pick up from " + path + (missing.Count > 0 ? "; not in this game: " + string.Join(", ", missing) : ""));
        }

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
            _focused = HudBridge.Bind<Func<Vector3, bool>>(hud, t.GetMethod("Focused", Stat, null, new[] { typeof(Vector3) }, null));
            _contextDown = HudBridge.Bind<Func<bool>>(hud, t.GetMethod("ContextDown", Stat, null, Type.EmptyTypes, null));
            _drawMarker = HudBridge.Bind<Action<float, float, string, string, string, bool, bool, bool>>(hud, t.GetMethod("DrawWorldMarker", Own, null,
                new[] { typeof(float), typeof(float), typeof(string), typeof(string), typeof(string), typeof(bool), typeof(bool), typeof(bool) }, null));
            _notice = HudBridge.Bind<Action<string>>(hud, t.GetMethod("InventoryNotice", Own, null, new[] { typeof(string) }, null));
            _noteWorn = t.Assembly.GetType("GTA6Hud.Clothing", false)?.GetMethod("NoteWornProps", Stat, null, new[] { typeof(Ped) }, null);
            _consumables = t.GetField("_consumables", Own);
            _consAdd = _consumables?.FieldType.GetMethod("Add", Own, null, new[] { typeof(int), typeof(int) }, null);
            if (_focused == null || _contextDown == null || _drawMarker == null)
            {
                Log.Write(Tag, "GTA6Hud's prompt pieces weren't found: no pick-ups");
                _hud = null;
                return false;
            }
            Log.Write(Tag, "on. Owned headwear " + (_noteWorn != null) + ", consumables " + (_consAdd != null));
            return true;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!GameReady.Now || !Look()) return;
            try
            {
                Ped me = Game.Player.Character;
                if (me == null || !me.Exists() || me.IsDead || me.IsInVehicle() || me.IsRagdoll
                    || ScreenCover.Covered || HudBridge.UiInTheWay || Game.IsMissionActive) { _near = null; return; }
                long now = RealTime.Ms;
                if (now >= _scanAt) { _scanAt = now + ScanMs; Scan(me); }
                // GTA6Hud's ContextDown takes E from the game for the frame it's asked in. Asked every frame on foot it left
                // the game's own E prompts dead (shops, wardrobes, beds, golf): now only while PICK UP is on screen.
                bool ours = false;
                System.Drawing.PointF p = System.Drawing.PointF.Empty;
                if (_near != null && _near.Exists())
                {
                    Vector3 at = _near.Position + new Vector3(0f, 0f, 0.25f);
                    if (GTA.UI.Screen.IsSphereVisible(at, 0.3f) && _focused(at))
                    {
                        p = GTA.UI.Screen.WorldToScreen(at, true);
                        ours = !(p.X <= 0f && p.Y <= 0f);
                    }
                }
                bool down = HudBridge.InteractDown(_contextDown, ours);
                bool pressed = down && !_wasDown;
                _wasDown = down;
                if (!ours) return;
                _drawMarker(p.X * 1.5f, p.Y * 1.5f, "PICK UP " + _nearKind.Name, "cross", "E", false, false, true);
                if (pressed) Take(me, _near, _nearKind);
            }
            catch (Exception ex)
            {
                Log.Write(Tag, ex.Message);
                _near = null;
            }
        }

        private void Scan(Ped me)
        {
            _near = null;
            _nearKind = null;
            Vector3 pos = me.Position;
            float best = Reach;
            foreach (Kind k in _kinds)
            {
                int h = Function.Call<int>(Hash.GET_CLOSEST_OBJECT_OF_TYPE, pos.X, pos.Y, pos.Z, Reach, k.Model.Hash, false, false, false);
                if (h == 0) continue;
                var prop = Entity.FromHandle(h) as Prop;
                if (prop == null || !prop.Exists() || !prop.IsVisible) continue;
                if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, prop) || Function.Call<bool>(Hash.IS_ENTITY_ATTACHED, prop)) continue;
                float d = prop.Position.DistanceTo(pos);
                if (d >= best) continue;
                best = d;
                _near = prop;
                _nearKind = k;
            }
        }

        private void Take(Ped me, Prop prop, Kind k)
        {
            if (k.What == "BAG" && (StashBag.Me == null || StashBag.Me.Worn() != null))
            {
                Notice(StashBag.Me == null ? "Stash bags are off ([Inventory] StashBag)" : "You already have a bag on");
                return;
            }
            Function.Call(Hash.TASK_TURN_PED_TO_FACE_ENTITY, me, prop, 600);
            Script.Wait(350);
            bool low = prop.Position.Z < me.Position.Z - 0.3f;
            StashBag.PlayAnim(me, "pickup_object", low ? "pickup_low" : "putdown_low", 1100);
            Script.Wait(500);
            if (!prop.Exists()) return;
            Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, prop, true, true);
            prop.Delete();
            switch (k.What)
            {
                case "BAG":
                    StashBag.Me.GiveBag();
                    Notice("Stash bag: B to open it");
                    break;
                case "HAT":
                    Wear(me, 0, "No hat fits this character", "Hat on: on the wheel's ITEMS page from now on");
                    break;
                case "GLASSES":
                    Wear(me, 1, "No glasses fit this character", "Glasses on: on the wheel's ITEMS page from now on");
                    break;
                case "FOOD":
                    try
                    {
                        if (_consAdd != null && k.Item >= 0) { _consAdd.Invoke(_consumables.GetValue(_hud), new object[] { k.Item, 1 }); Notice("+ " + k.Name); }
                    }
                    catch (Exception ex) { Log.Write(Tag, "food: " + ex.Message); }
                    break;
            }
            Log.Write(Tag, "picked up " + k.Name + " (" + k.What + ")");
        }

        // a hat or glasses the character doesn't own yet (any, if he owns them all), worn, and owned from now on
        private void Wear(Ped me, int slot, string none, string worn)   // whole lines, so each translates as one
        {
            int count = Function.Call<int>(Hash.GET_NUMBER_OF_PED_PROP_DRAWABLE_VARIATIONS, me, slot);
            if (count <= 0) { Notice(none); return; }
            int now = Function.Call<int>(Hash.GET_PED_PROP_INDEX, me, slot);
            var rnd = new Random();
            int pick = -1;
            for (int tries = 0; tries < 12 && pick < 0; tries++)
            {
                int d = rnd.Next(count);
                if (d != now && Function.Call<int>(Hash.GET_NUMBER_OF_PED_PROP_TEXTURE_VARIATIONS, me, slot, d) > 0) pick = d;
            }
            if (pick < 0) pick = (now + 1) % count;
            Function.Call(Hash.SET_PED_PROP_INDEX, me, slot, pick, 0, true);
            try { _noteWorn?.Invoke(null, new object[] { me }); } catch (Exception ex) { Log.Write(Tag, "owned: " + ex.Message); }
            Notice(worn);
        }

        private void Notice(string s)
        {
            if (_notice != null) _notice(s);
            else Feed.Post(s);   // quietfeed, side notes, the sender (Hud\Data\senders.txt)
        }
    }
}
