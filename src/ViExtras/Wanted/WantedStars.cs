using System;
using System.Reflection;
using GTA;
using GTA.Native;

namespace ViExtras
{

    public sealed class WantedStars : Script
    {
        // HUD OPTIONS (HudMenu) changes this at once; read from ViExtras.ini at start
        internal static bool On;
        private readonly int _flashMs;

        private bool _looked;
        private object _hud;
        private FieldInfo _state, _seen;
        private MethodInfo _canSee;
        private object _white, _red, _hollow;

        private long _nextScan;
        private bool _contact;
        // PoliceCanSee is one line-of-sight test per cop, and in a chase it fails and passes from one
        // look to the next (a lamp post, a car between, the cop out of its 120 m), which turned the
        // stars white and flashing in turn several times a second. They stay white SightHoldMs after
        // the last look that saw you.
        private readonly int _sightHoldMs;
        private long _lastSeen = long.MinValue;

        // [WantedStars] Debug: what GTA6Hud's "cops are searching for you" box
        // (DrawPoliceSearchTip) hangs on, logged whenever it changes.
        private readonly bool _debug;
        private FieldInfo _policeMem, _tipActive, _tipTime;
        private PropertyInfo _hasAnything;
        private bool _wasLost, _wasHas, _wasTip;
        private long _lastFlip;

        public static string State { get; private set; }

        internal const int LookWhite = 1, LookHollow = 2, LookGrey = 3, LookRed = 4, LookRedHollow = 5, LookOff = 6, LookGreyHollow = 7;
        private bool _greyHollowOk;

        /// <summary>The star look now (0: GTA6Hud's own stars, as before).</summary>
        public static int StarLook { get; private set; }

        /// <summary>Stars to draw with no wanted level: 1 while the heat star shows, else 0.</summary>
        public static int HeatStars { get; private set; }

        /// <summary>Where the heat is (the last place they knew you were) and how far it reaches, metres.</summary>
        public static GTA.Math.Vector3 HeatCentre { get; private set; }
        public static float HeatRadius { get; private set; }

        private readonly bool _gta6Looks;
        private readonly int _heatMs;
        private readonly float _heatRadius;
        private long _heatUntil = long.MinValue;
        private bool _heatKnown;                 // they had seen the face: red, else red hollow
        private int _lastWanted;
        private int _heatLevel;   // the wanted level the heat came from: its star count
        private GTA.Math.Vector3 _lastKnown;
        private FieldInfo _lookField, _heatField;

        private static FieldInfo _shownState;

        /// <summary>
        /// The star the corner row is drawing now, as GTA6Hud's DrawKitStars picks it from its _starState
        /// (whoever set it: this script, or GTA6Hud alone with VI WANTED STARS off): hud_star_filled for
        /// white, hud_star_possible for red, hud_star_searching otherwise, in the vipause dictionary. The
        /// wanted box draws the same one, so its star is the corner row's, as vice_hud's is. Null if
        /// GTA6Hud isn't there.
        /// </summary>
        public static string CornerTexture()
        {
            object hud = HudBridge.Gta6Hud();
            if (hud == null) return null;
            try
            {
                if (_shownState == null)
                    _shownState = hud.GetType().GetField("_starState", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                switch (_shownState?.GetValue(hud)?.ToString())
                {
                    case null: return null;
                    case "White": return "hud_star_filled";
                    case "Red": return "hud_star_possible";
                    default: return "hud_star_searching";
                }
            }
            catch { return null; }
        }

        public WantedStars()
        {
            Paths.Init(this);
            On = Config.Get("WantedStars", "Enabled", true);

            _flashMs = Math.Max(100, Config.Get("WantedStars", "FlashMs", 2000));
            _sightHoldMs = Math.Max(0, Config.Get("WantedStars", "SightHoldMs", 2000));
            _debug = Config.Get("WantedStars", "Debug", false);
            _gta6Looks = Config.Get("WantedStars", "Gta6Looks", true);
            _heatMs = Math.Max(0, Config.Get("WantedStars", "HeatSeconds", 150)) * 1000;
            _heatRadius = Math.Max(0f, Config.Get("WantedStars", "HeatRadius", 250f));
            Tick += OnTick;
        }

        private bool Look()
        {
            if (_hud != null) return true;
            object hud = HudBridge.Gta6Hud();
            if (hud == null || _looked) return false;
            _looked = true;
            try
            {
                const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                Type t = hud.GetType();
                _state = t.GetField("_starState", Own);
                _seen = t.GetField("_seenThisChase", Own);
                _canSee = t.GetMethod("PoliceCanSee", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (_state == null || _seen == null || _canSee == null || !_state.FieldType.IsEnum)
                {
                    Log.Write("WantedStars", "GTA6Hud’s wanted stars were not found; left as they are");
                    return false;
                }
                _white = Enum.Parse(_state.FieldType, "White");
                _red = Enum.Parse(_state.FieldType, "Red");
                _hollow = Enum.Parse(_state.FieldType, "Hollow");
                _hud = hud;
                // wantedvi_patch's fields (static, added by the patch); absent on an older GTA6Hud: its own stars then
                _lookField = t.GetField("_viStarLook", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                _heatField = t.GetField("_viHeatStars", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                _greyHollowOk = t.GetField("_viStarGreyHollow", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) != null;
                _policeMem = t.GetField("_police", Own);
                _hasAnything = _policeMem?.FieldType.GetProperty("HasAnything", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                _tipActive = t.GetField("_searchTipActive", Own);
                _tipTime = t.GetField("_searchTipTime", Own);
            }
            catch (Exception ex) { Log.Write("WantedStars", ex.Message); }
            return _hud != null;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!GameReady.Now) { State = null; Publish(0, 0); return; }
            int wanted = Game.Player.WantedLevel;
            if (!On || _broken || !Look()) { State = null; _lastSeen = long.MinValue; Publish(0, 0); return; }
            if (wanted <= 0)
            {
                _lastSeen = long.MinValue;
                Heat(RealTime.Ms);
                return;
            }
            try
            {
                long now = RealTime.Ms;
                Ped ped = Game.Player.Character;
                _lastWanted = wanted;
                _heatUntil = long.MinValue;
                HeatStars = 0;
                // as often as GTA6Hud looks (UpdateStarState, every 300 ms)
                if (now >= _nextScan)
                {
                    _nextScan = now + 300;
                    if ((bool)_canSee.Invoke(null, new object[] { ped }))
                    {
                        _lastSeen = now;
                        _lastKnown = ped.Position;
                        WantedMemory.SawFace(ped);
                    }
                }
                _contact = _lastSeen != long.MinValue && now - _lastSeen <= _sightHoldMs;
                object state;
                int look;
                bool known = WantedMemory.FaceSeen;
                if (_contact) { state = _white; State = "contact"; look = known ? LookWhite : LookHollow; }
                else if (!(bool)_seen.GetValue(_hud)) { state = _hollow; State = "hollow"; look = LookGrey; }   // Cops Responding
                else if (Evading())
                {
                    // out of their search: GTA VI's stars flash until you lose them
                    state = _red; State = "red";
                    look = now % _flashMs < _flashMs / 2 ? LookGrey : LookOff;
                }
                else { state = now % _flashMs < _flashMs / 2 ? _hollow : _white; State = "searching"; look = _greyHollowOk ? LookGreyHollow : LookGrey; }   // Visual Lost
                _state.SetValue(_hud, state);
                Publish(_gta6Looks ? look : 0, 0);
                if (_debug) Watch(now);
            }
            catch (Exception ex)
            {
                // GTA6Hud's stars are left to it from here on
                Log.Write("WantedStars", ex.Message);
                _broken = true;
            }
        }

        private bool _broken;

        /// <summary>
        /// GTA VI's heat: once you've lost the cops, the area round where they last knew you were keeps it, and
        /// the corner keeps the chase's stars in dark red (hollow if they never saw your face) with the recognition icons
        /// under it, until you've been gone from there HeatRadius metres or HeatSeconds have passed. It only
        /// shows: nobody comes after you for it (GTA6Hud's police memory, which did, stays off).
        /// Not after WASTED, BUSTED or a mission.
        /// </summary>
        private void Heat(long now)
        {
            try
            {
                Ped ped = Game.Player.Character;
                if (_lastWanted > 0)
                {

                    _heatLevel = Math.Min(6, _lastWanted);
                    _lastWanted = 0;
                    bool caught = ped == null || !ped.Exists() || ped.IsDead
                        || Function.Call<bool>(Hash.IS_PLAYER_BEING_ARRESTED, Game.Player, true) || Game.IsMissionActive;
                    if (_gta6Looks && !caught && _heatMs > 0)
                    {
                        _heatUntil = now + _heatMs;
                        _heatKnown = WantedMemory.FaceSeen;
                        HeatCentre = _lastKnown != default(GTA.Math.Vector3) ? _lastKnown : ped.Position;
                        HeatRadius = _heatRadius;
                    }
                }
                bool on = _heatUntil != long.MinValue && now < _heatUntil && ped != null && ped.Exists() && !ped.IsDead
                    && !Game.IsMissionActive && ped.Position.DistanceTo2D(HeatCentre) <= HeatRadius;
                if (!on)
                {
                    _heatUntil = long.MinValue;
                    HeatStars = 0;
                    State = null;
                    Publish(0, 0);
                    return;
                }
                HeatStars = Math.Max(1, _heatLevel);
                State = "heat";
                Publish(_heatKnown ? LookRed : LookRedHollow, HeatStars);
            }
            catch (Exception ex)
            {
                Log.Write("WantedStars", "heat: " + ex.Message);
                _heatUntil = long.MinValue;
                HeatStars = 0;
                State = null;
                Publish(0, 0);
            }
        }

        // The look and the heat stars, here and in GTA6Hud (when it has wantedvi_patch's fields).
        private void Publish(int look, int heat)
        {
            StarLook = look;
            if (_hud == null) return;
            try
            {
                if (_lookField != null && (int)_lookField.GetValue(null) != look) _lookField.SetValue(null, look);
                if (_heatField != null && (int)_heatField.GetValue(null) != heat) _heatField.SetValue(null, heat);
            }
            catch { }
        }

        private void Watch(long now)
        {
            bool lost = Game.Player.Wanted.TimeHiddenEvasionStarted > 0;
            bool has = _hasAnything != null && (bool)_hasAnything.GetValue(_policeMem.GetValue(_hud));
            bool tip = _tipTime != null && (float)_tipTime.GetValue(_hud) > 0f && (bool)_tipActive.GetValue(_hud);
            if (lost == _wasLost && has == _wasHas && tip == _wasTip) return;
            Log.Write("WantedStars", "+" + (now - _lastFlip) + " ms: lostSight=" + lost + " (evasion " + Game.Player.Wanted.TimeHiddenEvasionStarted
                + ") hasDescription=" + has + " boxShowing=" + tip + " contact=" + _contact + " greyed=" + Function.Call<bool>(Hash.ARE_PLAYER_STARS_GREYED_OUT, Game.Player));
            _wasLost = lost; _wasHas = has; _wasTip = tip; _lastFlip = now;
        }

        /// <summary>
        /// The game has started searching instead of chasing: its hidden evasion
        /// has run unbroken for a moment. In a close chase it restarts every frame
        /// or two as a cop catches a glimpse of you; that is still the chase.
        /// </summary>
        private static bool Evading()
        {
            try
            {
                int started = Game.Player.Wanted.TimeHiddenEvasionStarted;
                if (started > 0 && Game.GameTime - started >= 1500) return true;
            }
            catch { }
            return Function.Call<bool>(Hash.ARE_PLAYER_STARS_GREYED_OUT, Game.Player);
        }
    }
}
