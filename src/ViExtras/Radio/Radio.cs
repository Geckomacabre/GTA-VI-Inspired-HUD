// ---------------------------------------------------------------------------
// Radio: the FiveM version's radio wheel (resources/vi_radio), for single player.
//
// vi_radio is itself a FiveM port of "VI Radio", the GTA V single-player mod by
// sej0bec (GTA5-Mods user sbc17, https://www.gta5-mods.com/scripts/vi-radio-v1-0):
// the concept, the HUD design, the station logos, icons and sound effects are
// sej0bec's, redistributed with credit. Nine of the logos (West Coast Talk
// Radio, Blonded Los Santos 97.8, LS Underground Radio, iFruit Radio, Still
// Slipping Los Santos, Kult FM, The Music Locker, Media Player, MOTOMAMI Los
// Santos) come from Logopedia (logos.fandom.com); the station names and logos
// are Rockstar Games' trademarks. Anton is by Vernon Adams (SIL Open Font
// License 1.1). vi_radio's own code, which this follows, is under the PolyForm
// Noncommercial License 1.0.0 (LICENSE.md in this folder); the artwork and
// sounds are not covered by that licence.
// ---------------------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using GTA;
using GTA.Native;

namespace ViExtras
{
    /// <summary>
    /// vi_radio's client.lua, for single player.
    ///
    /// Hold the game's own radio wheel button in a vehicle (Q, D-pad Left on a
    /// pad, or wherever the game's settings put it), as for GTA's radio wheel,
    /// which this one replaces: the world drops into slow motion behind a blur,
    /// the minimap goes, and the station carousel comes up at the top of the
    /// screen. Left / Right or the mouse wheel step through the stations (right
    /// stick, D-pad Right / Up on a pad), each one tuned as it is reached. Space
    /// (a right-stick click) mutes while the wheel is open; O mutes anywhere, flashing the
    /// HUD. Letting go closes it. GTA's next / previous station keys still
    /// change station without the wheel on a keyboard. Under the station name
    /// go the song playing and its artist, the game's own names for them (the
    /// genre when there is no song, as on a talk station). While you are wanted
    /// and chase music plays (the game's wanted music, or GTA6Hud's own chase
    /// tracks), the car radio goes quiet and comes back when it ends
    /// ([Radio] ChaseMusicTakesOver). On Demand is your own music, thrown to
    /// the way vi_radio throws its switch: Down (the arrow key) or the right stick
    /// pushed down in the wheel, Up back to the radio. Its list is the tracks in
    /// scripts\Hud\Radio\CustomMusic as MY MUSIC and each subfolder with tracks
    /// as a station of its own (CustomMusic, played by MusicPlayer). In the
    /// wheel, Left / Right (the right stick on a pad) step through its stations as
    /// they do the radio's, and the mouse wheel (D-pad Right / Up) or the game's
    /// next / previous track keys change the song; the track keys skip with the
    /// wheel shut too, and it stops when you leave the car. Nothing opens or mutes
    /// while something else has the keys (HudBridge.UiInTheWay): a GTA6Hud
    /// menu or wheel, the phone, the on-screen keyboard, a 2.5 panel.
    ///
    /// vi_radio's own On Demand (YouTube through the car radio) needs xsound and a
    /// server, which single player does not have; the switch plays your own music
    /// instead, with vi_radio's ON DEMAND icon.
    ///
    /// GTA6Hud has a radio wheel of its own on the same control. This one stands
    /// down while GTA6Hud.ini [Radio] Enabled is True; set it False to use it.
    ///
    /// GTA VI's look ([Radio] Gta6Look, the default; RadioHud draws it): the
    /// switch is a column, VEHICLE / RADIO / ON DEMAND, moved along with Up /
    /// Down (the right stick up / down); the wheel opens on RADIO (ON DEMAND
    /// while your music plays), as before. There is no RADIO OFF tile and no mute
    /// icon: Cross (Space, Enter, or a right-stick click as the mute was) is
    /// TURN OFF / TURN ON on the right. Off is the old mute (MuteKey still does it
    /// anywhere), or the car's radio off: every tile goes to 40 %, the line under
    /// the name reads OFF, and stepping only browses; TURN ON puts on the station
    /// in the frame. LB / RB step on a pad too. On Demand keeps its keys as they
    /// were. VEHICLE ([Radio] VehicleTab) is the car's controls (VehicleControls):
    /// Cross does the tile's verb; on DOORS, WINDOWS and SEAT, Square (X) opens a
    /// list of each. A passenger can open the wheel on VEHICLE alone while the
    /// radio is the driver's (DriverOnly). Gta6Look = False brings back the old
    /// wheel as it was.
    /// </summary>
    public sealed class RadioWheel : Script
    {
        // client.lua's control ids
        private const int VehRadioWheel = 85, VehNextRadio = 81, VehPrevRadio = 82, VehNextTrack = 83, VehPrevTrack = 84;
        private const int Phone = 27, Handbrake = 76;
        private const int CellUp = 172, CellDown = 173, CellLeft = 174, CellRight = 175;
        private const int WheelNext = 14, WheelPrev = 15;
        private const int LookLR = 1, LookUD = 2, RightX = 220, RightY = 221;
        private const int FrontendRs = 210, VehLookBehind = 79;   // a right-stick click
        private const int CharacterWheel = 19, MultiplayerInfo = 20, Headlight = 74, VehNextWeapon = 99, VehPrevWeapon = 100;
        private const int HudRadioStations = 16;
        private const string OffName = "OFF";
        // GTA VI's look: Cross / Square / Circle and the bumpers on a pad, read from the frontend controls
        private const int FrontendAccept = 201, FrontendCancel = 202, FrontendX = 203, FrontendLb = 205, FrontendRb = 206;
        private const int PhoneSelect = 176, PhoneCancel = 177, PhoneOption = 178, PhoneExtraOption = 179;
        // and the car's own on those buttons while it is open: aim, attack, duck, cinematic camera, jump,
        // shuffle, drop (never the throttle, brake or steering)
        private static readonly int[] ViHeld = { 68, 69, 70, 73, 80, 99, 100, 102, 104, 105 };
        private const int TcFadeMs = 450;

        // ---- settings, [Radio] in ViExtras.ini (defaults: vi_radio's config.lua) --------
        private bool _enabled, _wasOn;   // _enabled: [Radio] Enabled, switched live from GTA6Hud's HUD OPTIONS (HudMenu)
        private readonly Keys _key, _muteKey;
        private readonly bool _scrollRadio, _autoRepeat;
        private readonly int _autoRepeatDelay, _autoRepeatRate;
        private readonly bool _pad, _lockCamera;
        private readonly float _deadzone;
        private readonly bool _muteInWheel, _disableVanillaControls, _driverOnly, _allowOnFoot;
        private readonly float _timeScale;
        private readonly int _timeScaleFade;
        private readonly string _timecycle;
        private readonly float _timecycleStrength;
        private readonly bool _hiDof, _hideRadar, _disableRadioHud, _sounds, _hudEnabled, _includeOff, _loud, _chaseTakesOver;
        private readonly float _soundVolume;
        private readonly string _offLabel;
        private readonly HashSet<string> _hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly string[] _mutingScenes;
        private const float CardRightRoom = 400f;
        private readonly bool _gta6, _vehicleTab, _cardRight;   // [Radio] Gta6Look, VehicleTab, CardRight
        private readonly Keys _listKey;             // [Radio] ListKey: Square on a keyboard
        // vi_radio's YouTube On Demand (xsound, its search panel, the commit on release)
        // is left out: single player has no xsound. Its switch plays your own music.

        // ---- state, as client.lua's ------------------------------------------------------
        private readonly Dictionary<string, RadioHud.Item> _table = new Dictionary<string, RadioHud.Item>(StringComparer.OrdinalIgnoreCase);
        private string _tableOffLabel;
        private readonly RadioHud _hud;
        private List<RadioHud.Item> _stations = new List<RadioHud.Item>();
        private int _index;
        private bool _wheelOpen, _muted, _openedByControl;
        // (client.lua's stationPicked / panelOnClose only steer its YouTube panel, left out.)
        private int _mutedVehicle;
        private long _navHeldSince, _navLastStep;
        private int _navDir;
        private bool _stickLatched, _muteWasDown;
        private bool _started;
        private long _nextHousekeeping, _nextScenes;
        private string _lastStation = "\0";
        private readonly HashSet<string> _suspendedScenes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _restartedScenes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private string _tuned;   // the station last put on from this wheel (OffName: the radio off, or your own music)
        private bool _minimapHeld;
        private bool _timeOwned;
        private float _timeScaleNow = 1f;
        private long _lastEase;
        private bool _standingDown;
        private string _lastError;
        // the song playing (GET_AUDIBLE_MUSIC_TRACK_TEXT_ID)
        private long _nextTrackPoll, _stationSince;
        private string _trackStation, _trackTitle, _trackArtist;
        private int _audible = -1, _audibleAtSwitch = -1, _trackId = -1;
        // the chase music has the car's speakers (not the player's own mute)
        private bool _chaseQuiet;
        private long _chaseSeenAt;
        private static readonly Hash AudioIsMusicPlaying = (Hash)0x845FFC3A4FEEFA3EUL;   // AUDIO_IS_MUSIC_PLAYING: the game's score
        private FieldInfo _hudMusic, _musicLevel;
        private bool _musicLooked;
        // your own music (CustomMusic): the station playing and the car it plays in
        private readonly CustomMusic _custom;
        private readonly float _customGain;
        private float _customVolume;   // the volume it last played at (MusicPlayer only uses it while on)
        private RadioHud.Item _customOn;
        private int _customVeh;
        // On Demand: the switch, its list, the radio's list, and what the radio played before it
        private bool _onDemand, _stickYLatched;
        private readonly bool _invertSwitch;
        private List<RadioHud.Item> _radioStations = new List<RadioHud.Item>(), _odStations = new List<RadioHud.Item>();
        private string _radioBefore;
        private long _customSince, _muteToggledAt;   // when your music last took the car; the last mute toggle
        // GTA VI's look: the category shown (VEHICLE is a view only: _onDemand stays what plays), the
        // radio off (muted, or the car's radio off), the car's controls, the blur easing out after a close
        private RadioHud.View _cat = RadioHud.View.Radio;
        private bool _radioOff, _listKeyWasDown, _vehBroken, _viKeysWarned;
        private readonly VehicleControls _veh = new VehicleControls();
        private long _actionAt, _vehPollAt, _tcFadeAt = -1;
        private int _tcIndex, _radioIndexBefore;
        private long _tunedAt;
        private readonly RadioHud.Item _offItem = new RadioHud.Item { Name = OffName, Label = "OFF", Off = true };

        /// <summary>exports IsOpen / IsMuted.</summary>
        public static bool IsOpen { get; private set; }
        public static bool IsMuted { get; private set; }

        public RadioWheel()
        {
            Paths.Init(this);
            const string S = "Radio";
            _enabled = Config.Get(S, "Enabled", true);
            Instance = this;
            _key = Config.Get(S, "Key", Keys.None);
            _muteKey = Config.Get(S, "MuteKey", Keys.O);
            _scrollRadio = Config.Get(S, "ScrollRadio", true);
            _autoRepeat = Config.Get(S, "ArrowAutoRepeat", true);
            _autoRepeatDelay = Config.Get(S, "AutoRepeatDelay", 350);
            _autoRepeatRate = Config.Get(S, "AutoRepeatRate", 120);
            _pad = Config.Get(S, "Controller", true);
            _deadzone = Config.Get(S, "ControllerDeadzone", 0.5f);
            _lockCamera = Config.Get(S, "ControllerLockCamera", true);
            _muteInWheel = Config.Get(S, "MuteInWheel", true);
            _disableVanillaControls = Config.Get(S, "DisableVanillaRadioControls", true);
            _driverOnly = Config.Get(S, "DriverOnly", true);
            _allowOnFoot = Config.Get(S, "AllowOnFoot", false);
            _timeScale = Config.Get(S, "TimeScale", 0.075f);
            _timeScaleFade = Config.Get(S, "TimeScaleFade", 180);
            _timecycle = Config.Get(S, "Timecycle", "hud_def_blur") ?? "";
            _timecycleStrength = Config.Get(S, "TimecycleStrength", 1f);
            _hiDof = Config.Get(S, "HiDof", true);
            _hideRadar = Config.Get(S, "HideRadar", true);
            _disableRadioHud = Config.Get(S, "DisableRadioHUD", true);
            _sounds = Config.Get(S, "RadioSounds", true);
            _soundVolume = Config.Get(S, "SoundVolume", 20) / 100f;   // the open / close clicks, kept subtle
            _hudEnabled = Config.Get(S, "Hud", true);
            _includeOff = Config.Get(S, "IncludeOff", true);
            _offLabel = Config.Get(S, "OffLabel", "RADIO OFF") ?? "RADIO OFF";
            _loud = Config.Get(S, "LoudRadio", true);
            _chaseTakesOver = Config.Get(S, "ChaseMusicTakesOver", true);
            if (Config.Get(S, "CustomMusic", true))
                _custom = new CustomMusic(Path.Combine(Paths.Scripts, "Hud", "Radio", "CustomMusic"), Config.Get(S, "CustomMusicShuffle", true));
            _customGain = Config.Get(S, "CustomMusicVolume", 0.20f);   // GTA6Hud's own CustomGain is 0.12
            _invertSwitch = Config.Get(S, "InvertSwitchAxis", false);
            foreach (string name in Split(Config.Get(S, "HiddenStations", ""))) _hidden.Add(name);
            _mutingScenes = Split(Config.Get(S, "RadioMutingScenes", "CHARACTER_CHANGE_IN_SKY_SCENE")).ToArray();
            _gta6 = Config.Get(S, "Gta6Look", true);
            _vehicleTab = _gta6 && Config.Get(S, "VehicleTab", true);
            _cardRight = Config.Get(S, "CardRight", true);
            _listKey = Config.Get(S, "ListKey", Keys.X);
            _hud = new RadioHud(Config.Get(S, "SlideTime", _gta6 ? 170 : 110), Config.Get(S, "MuteDim", true), Config.Get(S, "SideIcons", true),
                !string.Equals(Config.Get(S, "Subtitle", "genre"), "none", StringComparison.OrdinalIgnoreCase), _gta6);
            _hud.SteadyFastScroll = Config.Get(S, "SteadyFastScroll", true);

            LoadTable();
            if (_enabled)
                Log.Write("Radio", _custom != null
                    ? "On Demand plays your own music from scripts\\Hud\\Radio\\CustomMusic (Down in the wheel)"
                    : "On Demand is off ([Radio] CustomMusic = False)");

            Tick += OnTick;
            Aborted += (s, e) => Cleanup();
        }

        private static IEnumerable<string> Split(string list) =>
            (list ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0);

        // Config.Stations, as tools/render/radio.py wrote it beside the art.
        private void LoadTable()
        {
            string path = Path.Combine(Paths.Root, "Radio", "stations.txt");
            try
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    if (line.StartsWith("#") || line.Trim().Length == 0) continue;
                    string[] p = line.Split('\t');
                    if (p.Length < 5) continue;
                    if (p[0] == OffName) { _tableOffLabel = p[1]; continue; }
                    _table[p[0]] = new RadioHud.Item
                    {
                        Name = p[0], Label = p[1], Genre = p[2].Length > 0 ? p[2] : null,
                        Key = p[3].Length > 0 ? p[3] : null, GenreKey = p[4].Length > 0 ? p[4] : null,
                    };
                }
            }
            catch (Exception ex)
            {
                Log.Write("Radio", "station table " + path + ": " + ex.Message);
            }
        }

        // ---- the frame --------------------------------------------------------------------

        private void OnTick(object sender, EventArgs e)
        {
            if (!GameReady.Now)
            {
                if (_wheelOpen) CloseWheel();   // its slow motion and blur must not outlast a switch or loading screen
                EndBlurFade();
                if (_timeOwned)
                {
                    Function.Call(Hash.SET_TIME_SCALE, 1f);
                    _timeScaleNow = 1f;
                    _timeOwned = false;
                }
                _custom?.Update(false, 0f);
                ReleaseSwapWheel();
                return;
            }
            // GTA VI shows the vehicle card bottom-right while this menu is open ([Radio] CardRight)
            if (IsOpen && _cardRight)
            {
                HudBridge.CardRightFor(300);
                // GTA's feed stays above the card: GTA6Hud keeps it at the height it has on the left, over the map
                // (about 300 px up the 1080 canvas with the street line; an estimate with room to spare)
                FeedRoom.Claim(Canvas.H - CardRightRoom);
            }
            if (IsOpen) HudBridge.HoldPause(400);   // its Back closes the menu, not the game
            if (!_enabled)
            {
                if (_wasOn) StandDown();
                return;
            }
            _wasOn = true;
            try
            {
                long now = RealTime.Ms;

                // GTA6Hud's radio wheel uses the same control. Both at once would
                // fight over it, the station and the slow motion: stand down.
                if (Gta6HudRadio.Enabled)
                {
                    if (!_standingDown)
                    {
                        _standingDown = true;
                        Log.Write("Radio", "GTA6Hud.ini [Radio] Enabled is True, so GTA6Hud's radio is in charge; set it False to use this one.");
                        // GTA6Hud's radio gets the car as it is: not muted by this one
                        if (_muted || _chaseQuiet)
                        {
                            _muted = _chaseQuiet = false;
                            ApplyMute();
                        }
                    }
                    if (_wheelOpen) CloseWheel();
                    EndBlurFade();
                    EaseTime(now);
                    _custom?.Update(false, 0f);
                    ReleaseSwapWheel();
                    return;
                }
                _standingDown = false;

                if (!_started)
                {
                    // the startup thread: build the list and hand it to the page
                    _started = true;
                    BuildStations();
                    PushState(true);
                }

                SuppressVanilla();
                if (now >= _nextHousekeeping)
                {
                    _nextHousekeeping = now + 500;
                    Housekeeping();
                }
                MainLoop(now);
                CustomTick(now);
                EaseTime(now);
                BlurFade(now);
                VehicleTick(now);
                if (now >= _nextScenes)
                {
                    _nextScenes = now + 500;
                    MutingScenes();
                }
                if (_hudEnabled && now >= _nextTrackPoll)
                {
                    _nextTrackPoll = now + 250;
                    UpdateTrack(now);
                }
                if (_hudEnabled && !HudBridge.Paused && !HudBridge.Busy && !ScreenCover.Covered)
                {
                    if (_gta6) ViHud();
                    _hud.Draw();
                }
                HoldSwapWheel();
            }
            catch (Exception ex)
            {
                if (ex.Message != _lastError) Log.Write("Radio", ex.ToString());
                _lastError = ex.Message;
            }
        }

        // D-pad Down is GTA6Hud's character swap wheel, which reads it even disabled: the swap wheel
        // is held shut while the wheel is open, and after it closes until D-pad Down is let go (as
        // the binoculars do). It used to mute in the wheel too; a right-stick click does that now.
        private bool _swapHeld;

        private void HoldSwapWheel()
        {
            bool hold = _wheelOpen || (_swapHeld && Pressed(CharacterWheel));
            if (hold && !_wheelOpen) Disable(CharacterWheel);
            if (!hold && !_swapHeld) return;
            _swapHeld = hold;
            HudBridge.HoldSwapWheelOff("radio", hold);   // every frame while held: its settings reload turns it back on
        }

        private void ReleaseSwapWheel()
        {
            if (!_swapHeld) return;
            _swapHeld = false;
            HudBridge.HoldSwapWheelOff("radio", false);
        }

        // ---- helpers (client.lua) ------------------------------------------------------------

        private int CurrentVehicle()
        {
            int ped = Function.Call<int>(Hash.PLAYER_PED_ID);
            if (!Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, ped, false)) return 0;
            int veh = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, ped, false);
            if (veh == 0) return 0;
            if (_driverOnly && Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, veh, -1, false) != ped) return 0;
            return veh;
        }

        private bool CanUseRadio()
        {
            if (CurrentVehicle() != 0) return true;
            return _allowOnFoot && Function.Call<bool>(Hash.IS_MOBILE_PHONE_RADIO_ACTIVE);
        }

        // The car the player is in, whatever the seat (the VEHICLE tab's; the radio's is CurrentVehicle).
        private static int PlayerVehicle()
        {
            int ped = Function.Call<int>(Hash.PLAYER_PED_ID);
            if (!Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, ped, false)) return 0;
            return Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, ped, false);
        }

        // Whether the VEHICLE row is there: switched on, working, and a car to control.
        private bool VehicleRow() => _vehicleTab && !_vehBroken && PlayerVehicle() != 0;

        // The wheel may open: for the radio, or (GTA VI's look) for the VEHICLE tab alone, as a passenger.
        private bool CanOpen() => CanUseRadio() || VehicleRow();

        private static string PlayerStation() => Function.Call<string>(Hash.GET_PLAYER_RADIO_STATION_NAME);

        private RadioHud.Item StationInfo(string name)
        {
            if (_table.TryGetValue(name, out RadioHud.Item cfg))
                return new RadioHud.Item { Name = name, Label = cfg.Label, Genre = cfg.Genre, Key = cfg.Key, GenreKey = cfg.GenreKey };
            // Unknown / add-on station: a readable version of the raw name.
            string pretty = Regex.Replace(name, "^RADIO_[0-9]+_", "");
            pretty = Regex.Replace(pretty, "^DLC_", "").Replace('_', ' ');
            return new RadioHud.Item { Name = name, Label = pretty };
        }

        private void BuildStations()
        {
            var list = new List<RadioHud.Item>();
            bool seenOff = false;
            int count = Function.Call<int>(Hash.GET_NUM_UNLOCKED_RADIO_STATIONS);
            for (int i = 0; i < count; i++)
            {
                string name = Function.Call<string>(Hash.GET_RADIO_STATION_NAME, i);
                if (string.IsNullOrEmpty(name)) continue;
                if (name == OffName) seenOff = true;
                else if (!name.StartsWith("HIDDEN_", StringComparison.Ordinal) && !_hidden.Contains(name))
                    list.Add(StationInfo(name));
            }
            // (GTA VI's look has no RADIO OFF tile: TURN OFF / TURN ON instead)
            if (!_gta6 && (_includeOff || seenOff))
            {
                // the RADIO OFF tile; its art was rendered for vi_radio's OffLabel
                bool baked = _tableOffLabel != null && _tableOffLabel == _offLabel;
                list.Add(new RadioHud.Item { Name = OffName, Label = _offLabel, Off = true, Key = baked ? "off" : null });
            }
            _radioStations = list;

            // On Demand: your own music's stations, or a tile saying how to add some
            var od = new List<RadioHud.Item>();
            if (_custom != null)
                foreach (CustomMusic.Station st in _custom.Stations())
                    od.Add(new RadioHud.Item { Name = "CUSTOM:" + st.Folder, Label = st.Label, Custom = st.Folder });
            if (od.Count == 0)
                od.Add(new RadioHud.Item { Name = "CUSTOM:", Label = "NO MUSIC YET", Empty = true,
                    Genre = _custom != null ? "ADD TRACKS TO SCRIPTS\\HUD\\RADIO\\CUSTOMMUSIC" : "NEEDS GTA6HUD" });
            _odStations = od;
            // the lists are new: your own music's station playing is its new entry of the same name
            if (_customOn != null) _customOn = od.Find(x => x.Name == _customOn.Name) ?? _customOn;
            if (_customOn != null) _onDemand = true;
            _stations = _onDemand ? _odStations : _radioStations;
            _hud.SetOnDemand(_onDemand);

            // keep the highlight on whatever is actually playing
            string playing = _customOn != null ? _customOn.Name : PlayerStation();
            if (string.IsNullOrEmpty(playing)) playing = OffName;
            if (_onDemand && _customOn == null) _index = 0;
            for (int i = 0; i < _stations.Count; i++)
                if (string.Equals(_stations[i].Name, playing, StringComparison.OrdinalIgnoreCase)) { _index = i; break; }
            if (_index >= _stations.Count) _index = 0;
        }

        private void ApplyStation(RadioHud.Item entry)
        {
            if (entry.Empty) return;   // On Demand with no music: the radio carries on
            int veh = CurrentVehicle();
            if (entry.Custom != null)
            {
                // your own music: the car's radio off, MusicPlayer on this folder
                if (veh != 0) Function.Call(Hash.SET_VEH_RADIO_STATION, veh, OffName);
                Function.Call(Hash.SET_RADIO_TO_STATION_NAME, OffName);
                _customOn = entry;
                _customVeh = veh;
                _lastStation = OffName;
                _custom.Select(entry.Custom);
                _customSince = RealTime.Ms;
                _tuned = OffName;
                return;
            }
            _customOn = null;
            if (veh != 0)
            {
                Function.Call(Hash.SET_VEH_RADIO_STATION, veh, entry.Name);
                // vi_radio makes the car's radio carry outside it, as the game's
                // "big speaker" cars do. (Its invisible stand-in driver, which keeps
                // an empty car's radio playing on a server, is not ported: GTA6Hud's
                // [Radio] OutsideCar already keeps your car's radio audible on foot.)
                if (_loud) Function.Call(Hash.SET_VEHICLE_RADIO_LOUD, veh, entry.Name != OffName);
            }
            Function.Call(Hash.SET_RADIO_TO_STATION_NAME, entry.Name);
            _tuned = entry.Name;
            _tunedAt = RealTime.Ms;
            // a muting scene left running holds the radio off and makes it name no station, so
            // waiting to see one play would wait for good: a station put on lifts them now
            if (entry.Name != OffName && !_muted) LiftScenes();
        }

        private void ApplyMute()
        {
            int veh = CurrentVehicle();
            bool silent = _muted || _chaseQuiet;   // the player's mute, or the chase music's turn
            // the car muted before gets its radio back: on unmute, and when the mute moves to another
            // car (unmuting on foot or from another car used to leave it silent for good)
            if (_mutedVehicle != 0 && (!silent || veh != _mutedVehicle))
            {
                if (Function.Call<bool>(Hash.DOES_ENTITY_EXIST, _mutedVehicle)) Function.Call(Hash.SET_VEHICLE_RADIO_ENABLED, _mutedVehicle, true);
                _mutedVehicle = 0;
            }
            if (veh != 0)
            {
                Function.Call(Hash.SET_VEHICLE_RADIO_ENABLED, veh, !silent);
                _mutedVehicle = silent ? veh : 0;
            }
            // The mobile radio is only this wheel's business when it may be used on
            // foot; otherwise unmuting would switch the on-foot radio on in story mode.
            if (_allowOnFoot) Function.Call(Hash.SET_MOBILE_RADIO_ENABLED_DURING_GAMEPLAY, !silent);
            IsMuted = _muted;
        }

        // The chase music takes over from the radio: while you are wanted and the
        // game's wanted music (or GTA6Hud's chase tracks) plays, the car radio is
        // off. It stays off until the music has been gone 3 s, so a gap between
        // tracks doesn't bring it back, and comes back at once when the stars go.
        private void ChaseMusic()
        {
            if (!_chaseTakesOver) return;
            long now = RealTime.Ms;
            bool wanted = Game.Player.WantedLevel > 0;
            bool music = wanted && (Function.Call<bool>(AudioIsMusicPlaying) || Gta6HudChaseMusic());
            if (music) _chaseSeenAt = now;
            bool quiet = wanted && (music || (_chaseQuiet && now - _chaseSeenAt < 3000));
            if (quiet == _chaseQuiet) return;
            _chaseQuiet = quiet;
            Log.Write("Radio", quiet ? "chase music: the radio is off" : "chase music over: the radio is back");
            ApplyMute();
        }

        // GTA6Hud's MusicPlayer (its [Music] chase tracks) audible: its fade level above nothing.
        private bool Gta6HudChaseMusic()
        {
            object hud = HudBridge.Gta6Hud();
            if (hud == null) return false;
            if (!_musicLooked)
            {
                _musicLooked = true;
                const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                _hudMusic = hud.GetType().GetField("_music", Own);
                _musicLevel = _hudMusic?.FieldType.GetField("_level", Own);
                if (_musicLevel != null && _musicLevel.FieldType != typeof(float)) _musicLevel = null;
            }
            if (_musicLevel == null) return false;
            try
            {
                object music = _hudMusic.GetValue(hud);
                return music != null && (float)_musicLevel.GetValue(music) > 0.01f;
            }
            catch { return false; }
        }

        // ---- NUI (the HUD) ------------------------------------------------------------------

        private void PushState(bool withList)
        {
            if (!_hudEnabled) return;
            if (_gta6 && _cat == RadioHud.View.Vehicle)
            {
                // the car's tiles (a new list each time VehicleControls reads the car)
                _hud.State(_veh.Tiles, _veh.Index, _muted, _wheelOpen);
                return;
            }
            _hud.State(withList ? new List<RadioHud.Item>(_stations) : null, _index, _muted, _wheelOpen);
        }

        // The song playing, from the game's own labels for the audible track:
        // <id>S is its title, <id>A its artist. Just after a change of station the
        // old station's track can still be the one heard, so for up to 3 s the
        // track heard before the change shows nothing.
        private void UpdateTrack(long now)
        {
            string playing = CanUseRadio() ? PlayerStation() : null;
            int id = Function.Call<int>(Hash.GET_AUDIBLE_MUSIC_TRACK_TEXT_ID);
            if (!string.Equals(playing, _trackStation, StringComparison.OrdinalIgnoreCase))
            {
                _trackStation = playing;
                _audibleAtSwitch = _audible;
                _stationSince = now;
            }
            _audible = id;
            if (_gta6) _radioOff = RadioOff();
            RadioHud.Item at = _index >= 0 && _index < _stations.Count ? _stations[_index] : null;
            if (at != null && at.Custom != null)
            {
                // your own music: the song and artist from the files' tags
                string title = null, artist = null;
                bool mine = _customOn != null && at.Name == _customOn.Name && _custom.NowPlaying(at.Custom, out title, out artist);
                _hud.NowPlaying(mine ? title : null, mine ? artist : null);
                return;
            }
            bool show = at != null && !at.Off && id > 0
                        && string.Equals(playing, at.Name, StringComparison.OrdinalIgnoreCase)
                        && !(id == _audibleAtSwitch && now - _stationSince < 3000);
            if (show && id != _trackId)
            {
                _trackId = id;
                _trackTitle = TrackLabel(id + "S");
                _trackArtist = TrackLabel(id + "A");
            }
            _hud.NowPlaying(show ? _trackTitle : null, show ? _trackArtist : null);
        }

        // Your own music, every frame: it plays while its station is on in the car
        // it was put on in (not muted, not under chase music; quiet over the pause
        // menu, a cutscene, a black screen or death, as GTA6Hud's own player was), at the game's radio
        // volume times [Radio] CustomMusicVolume; the game's next / previous track
        // keys skip through it. Leaving or changing car ends it.
        private void CustomTick(long now)
        {
            if (_custom == null) return;
            // None of yours on and the switch on the radio (most of the time): no car to
            // follow, nothing to play, and the volume isn't heard while it is off.
            if (_customOn == null && !_onDemand)
            {
                _custom.Update(false, _customVolume);
                return;
            }
            int veh = CurrentVehicle();
            if ((_customOn != null || _onDemand) && veh != _customVeh)
            {
                // a new car plays its own radio, and the car left gets back the station it
                // had before your music (its radio was switched off for it)
                if (_onDemand && _customVeh != 0 && Function.Call<bool>(Hash.DOES_ENTITY_EXIST, _customVeh))
                    Function.Call(Hash.SET_VEH_RADIO_STATION, _customVeh, string.IsNullOrEmpty(_radioBefore) ? OffName : _radioBefore);
                _customOn = null;
                if (_onDemand) SetOnDemand(false, false);
                else PushState(false);
            }
            bool on = _customOn != null && veh != 0 && !_muted && !_chaseQuiet
                && !HudBridge.Paused && !HudBridge.Busy && !Game.Player.Character.IsDead;
            if (on) _customVolume = Math.Max(0, Math.Min(10, Function.Call<int>(Hash.GET_PROFILE_SETTING, 301))) / 10f * _customGain;
            _custom.Update(on, _customVolume);
            if (!on || _wheelOpen) return;
            Disable(VehNextTrack);
            Disable(VehPrevTrack);
            if (JustPressed(VehNextTrack)) _custom.Next();
            if (JustPressed(VehPrevTrack)) _custom.Previous();
        }

        // The radio / On Demand switch. Thrown to On Demand, the wheel lists your own
        // music and plays the station highlighted there (the one playing, or the
        // first); thrown back, it lists the radio again and puts back the station
        // the radio played before. apply: false only changes the lists.
        private void SetOnDemand(bool on, bool apply = true)
        {
            if (on == _onDemand) return;
            _onDemand = on;
            _customVeh = CurrentVehicle();
            if (on)
            {
                // unmuted first, as browsing does: a muted car's radio names no station,
                // and switching it off for your music wouldn't take
                if (apply && _muted)
                {
                    _muted = false;
                    ApplyMute();
                }
                _radioBefore = PlayerStation();
                if (_stations == _radioStations) _radioIndexBefore = _index;
                _stations = _odStations;
                _index = Math.Max(0, _customOn != null ? _stations.FindIndex(x => x.Name == _customOn.Name) : 0);
            }
            bool backOff = false;
            if (!on)
            {
                _customOn = null;
                _stations = _radioStations;
                string back = string.IsNullOrEmpty(_radioBefore) ? OffName : _radioBefore;
                int at = _stations.FindIndex(x => string.Equals(x.Name, back, StringComparison.OrdinalIgnoreCase));
                // GTA VI's look has no OFF tile: a radio that was off goes back off, on the station it last had
                backOff = _gta6 && at < 0 && back == OffName;
                _index = backOff ? Math.Max(0, Math.Min(_radioIndexBefore, _stations.Count - 1)) : Math.Max(0, at);
                if (_gta6 && _cat == RadioHud.View.OnDemand) _cat = RadioHud.View.Radio;
            }
            else if (_gta6 && _cat != RadioHud.View.Vehicle) _cat = RadioHud.View.OnDemand;
            if (apply && backOff) ApplyStation(_offItem);
            else if (apply && _index < _stations.Count) ApplyStation(_stations[_index]);
            _hud.SetOnDemand(on);
            PushView();
            PushState(true);
            Log.Write("Radio", on ? "On Demand: your own music" : "On Demand off: back to the radio");
        }

        private static string TrackLabel(string key)
        {
            if (!Function.Call<bool>(Hash.DOES_TEXT_LABEL_EXIST, key)) return null;
            string text = Game.GetLocalizedString(key);
            return string.IsNullOrWhiteSpace(text) || text == "NULL" ? null : text.Trim();
        }

        private void PlaySound(string file)
        {
            if (!_sounds) return;
            RadioSound.Play(Path.Combine(Paths.Root, "Radio", file), _soundVolume);
        }

        // ---- the wheel ------------------------------------------------------------------------

        private void Step(int dir)
        {
            if (_stations.Count == 0) return;
            _index += dir;
            if (_index < 0) _index = _stations.Count - 1;
            else if (_index >= _stations.Count) _index = 0;

            // Browsing unmutes. Done before the station is applied (client.lua does
            // it after), so the new station is not set on a radio that is still
            // switched off.
            if (_muted)
            {
                _muted = false;
                ApplyMute();
            }
            // Every station, and each of your own music's, is applied as it is reached.
            ApplyStation(_stations[_index]);
            PushState(false);
        }

        private bool _wheelButtonHeld;
        private bool _blockLogged;

        private void OpenWheel()
        {
            if (_wheelOpen || !CanOpen()) return;
            BuildStations();
            _wheelOpen = true;
            IsOpen = true;
            _navDir = 0;
            _navHeldSince = _navLastStep = 0;
            if (_gta6)
            {
                // RADIO, or ON DEMAND while your music plays, as before; VEHICLE alone where the radio isn't yours
                _tcFadeAt = -1;
                _veh.CloseList();
                _cat = !CanUseRadio() ? RadioHud.View.Vehicle : _onDemand ? RadioHud.View.OnDemand : RadioHud.View.Radio;
                _vehPollAt = 0;
                if (_cat == RadioHud.View.Vehicle) ReadVehicle(RealTime.Ms);
                _radioOff = RadioOff();
                PushView();
            }
            PlaySound("radioopen.wav");
            // GTA6Hud's in-car weapon wheel listens on the button that steps the
            // station here (see HudBridge.HoldVehicleWheelButton).
            if (!_wheelButtonHeld)
            {
                _wheelButtonHeld = true;
                HudBridge.HoldVehicleWheelButton(true);
            }
            if (_hideRadar && !_minimapHeld)
            {
                // the 3D minimap; DISPLAY_RADAR below covers the game's own
                _minimapHeld = true;
                HudBridge.HoldMinimapHidden(true);
                HudBridge.HoldTopRightHidden(true);   // N62: the stars, police icons and ammo too
            }
            PushState(true);
        }

        private void CloseWheel()
        {
            if (!_wheelOpen) return;
            _wheelOpen = false;
            IsOpen = false;
            _stickLatched = false;
            _openedByControl = false;
            PlaySound("radioclose.wav");
            _veh.CloseList();

            // GTA VI's look lets the blur ease off after the menu has gone (BlurFade)
            if (_timecycle.Length > 0 && _gta6 && !OtherFeature.CrashCamPlaying && GameReady.Now)
            {
                _tcFadeAt = RealTime.Ms;
                _tcIndex = Function.Call<int>(Hash.GET_TIMECYCLE_MODIFIER_INDEX);
            }
            else if (_timecycle.Length > 0) Function.Call(Hash.CLEAR_TIMECYCLE_MODIFIER);
            if (_hideRadar) Function.Call(Hash.DISPLAY_RADAR, true);
            if (_minimapHeld)
            {
                _minimapHeld = false;
                HudBridge.HoldMinimapHidden(false);
                HudBridge.HoldTopRightHidden(false);
            }
            if (_wheelButtonHeld)
            {
                _wheelButtonHeld = false;
                HudBridge.HoldVehicleWheelButton(false);
            }
            // Releasing the key commits a YouTube On Demand choice in client.lua; your
            // own music was put on as it was reached, so there is nothing to commit.
            PushState(false);
        }

        private void ToggleMute()
        {
            if (!CanUseRadio()) return;
            _muted = !_muted;
            ApplyMute();
            if (_gta6)
            {
                // GTA VI's look: muted is the radio off. A flash shows the radio (or your music), not the car.
                _radioOff = RadioOff();
                if (!_wheelOpen && _cat == RadioHud.View.Vehicle)
                {
                    _cat = _onDemand ? RadioHud.View.OnDemand : RadioHud.View.Radio;
                    PushView();
                    PushState(true);
                }
            }
            PushState(false);
            // brief HUD flash so the player sees the mute state change
            if (!_wheelOpen && _hudEnabled) _hud.Flash(_muted);
        }

        private static bool JustPressed(int control) => Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, control);
        private static bool Pressed(int control) => Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, control);
        private static void Disable(int control) => Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, control, true);

        // Something else has the keys, or the player can't use them.
        private static bool KeysTaken()
        {
            Ped ped = Game.Player.Character;
            return HudBridge.UiInTheWay || OtherFeature.CrashCamPlaying || Binoculars.IsActive
                   || ped == null || !ped.Exists() || ped.IsDead;
        }

        private void MainLoop(long now)
        {
            // The game's own radio wheel control, on the keyboard and the pad
            // alike, so it follows the player's binds as GTA's radio does
            // (SuppressVanilla keeps GTA's own wheel shut). [Radio] Key adds a
            // keyboard key of its own if wanted; Controller = False leaves pads out.
            bool usingPad = Glyphs.UsingPad;
            bool keyHeld = !usingPad && _key != Keys.None && Game.IsKeyPressed(_key);
            bool ctrlHeld = (_pad || !usingPad) && Pressed(VehRadioWheel);
            bool muteDown = _muteKey != Keys.None && Game.IsKeyPressed(_muteKey);
            // only asked when one of the keys is down: nothing else here needs it
            bool blocked = (keyHeld || ctrlHeld || (muteDown && !_muteWasDown)) && KeysTaken();
            bool wantOpen = (keyHeld || ctrlHeld) && !blocked;
            // Pressed but kept shut: say why, once a press.
            if ((keyHeld || ctrlHeld) && blocked && !_wheelOpen && !_blockLogged)
            {
                _blockLogged = true;
                Log.Write("Radio", "the radio button was pressed while " + (HudBridge.InTheWay() ?? (OtherFeature.CrashCamPlaying ? "the crash cam" : Binoculars.IsActive ? "the binoculars" : "the player could not use it")) + " had the keys");
            }
            if (!keyHeld && !ctrlHeld) _blockLogged = false;

            if (wantOpen && !_wheelOpen)
            {
                // a pad steps with the stick and D-pad; a keyboard with the arrows
                _openedByControl = usingPad;
                OpenWheel();
            }
            else if (_wheelOpen && (!wantOpen || !CanOpen()))
            {
                CloseWheel();
            }

            // vi_radio_mute (O), anywhere
            if (muteDown && !_muteWasDown && !blocked) ToggleMute();
            _muteWasDown = muteDown;

            if (!_wheelOpen) return;

            // effects
            if (_timecycle.Length > 0)
            {
                Function.Call(Hash.SET_TIMECYCLE_MODIFIER, _timecycle);
                Function.Call(Hash.SET_TIMECYCLE_MODIFIER_STRENGTH, _timecycleStrength);
            }
            if (_hiDof) Function.Call(Hash.SET_USE_HI_DOF);
            if (_hideRadar) Function.Call(Hash.DISPLAY_RADAR, false);
            if (_minimapHeld) { Function.Call(Hash.HIDE_HUD_COMPONENT_THIS_FRAME, 1); Function.Call(Hash.HIDE_HUD_COMPONENT_THIS_FRAME, 2); }   // N62: GTA's own stars / weapon icon

            // swallow the inputs being replaced
            Disable(VehRadioWheel);
            Disable(VehNextRadio);
            Disable(VehPrevRadio);
            Disable(VehNextTrack);
            Disable(VehPrevTrack);
            Disable(Phone);
            Disable(Handbrake);   // Spacebar = mute here
            Disable(CellUp);
            Disable(CellDown);
            Disable(CellLeft);
            Disable(CellRight);
            if (_scrollRadio)
            {
                Disable(WheelNext);
                Disable(WheelPrev);
                // single player: the car's own drive-by weapon select is on the wheel too
                Disable(VehNextWeapon);
                Disable(VehPrevWeapon);
            }
            // Single player only: the keys the wheel uses also open the character
            // wheel (D-pad Down, held) and switch the headlights (D-pad Right).
            Disable(CharacterWheel);
            Disable(MultiplayerInfo);
            Disable(Headlight);

            bool pad = _openedByControl;
            if (pad) Disable(VehLookBehind);   // a right-stick click mutes in here
            if (pad && _lockCamera)
            {
                Disable(LookLR);
                Disable(LookUD);
                Disable(RightX);
                Disable(RightY);
            }

            if (!_gta6) { ClassicInput(now, pad); return; }
            try { ViInput(now, pad); }
            catch (Exception ex)
            {
                // logged once; the rest of the frame (slow motion, the HUD) carries on
                if (!_viKeysWarned) { _viKeysWarned = true; Log.Write("Radio", "GTA VI's radio menu keys: " + ex); }
            }
        }

        // The wheel's keys as they always were ([Radio] Gta6Look = False).
        private void ClassicInput(long now, bool pad)
        {
            // The radio / On Demand switch, as vi_radio throws it: RADIO is the top
            // position and ON DEMAND the bottom one, so down engages On Demand and up
            // hands the radio back. The arrow keys on a keyboard; the right stick's
            // up / down on a pad (its left / right steps), latched to one throw a push.
            {
                bool up = false, down = false;
                if (pad)
                {
                    float y = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, RightY);
                    if (_invertSwitch) y = -y;
                    if (Math.Abs(y) >= _deadzone)
                    {
                        if (!_stickYLatched)
                        {
                            _stickYLatched = true;
                            if (y < 0f) up = true; else down = true;
                        }
                    }
                    else _stickYLatched = false;
                }
                else
                {
                    _stickYLatched = false;
                    up = JustPressed(CellUp);
                    down = JustPressed(CellDown);
                }
                if (down) SetOnDemand(true);
                else if (up) SetOnDemand(false);
            }

            // Mute: Spacebar on a keyboard, a right-stick click on a pad (D-pad Down is the
            // character wheel's).
            if (_muteInWheel)
            {
                // (the click reads as two controls; one toggle per click however they arrive)
                if (pad)
                {
                    if ((JustPressed(FrontendRs) || JustPressed(VehLookBehind)) && now - _muteToggledAt > 250)
                    {
                        _muteToggledAt = now;
                        ToggleMute();
                    }
                }
                else if (JustPressed(Handbrake)) ToggleMute();
            }

            // navigation. Left / Right (the right stick on a pad) step through the stations, the radio's and your
            // own music's alike, as the row of cards shows them; while your own music plays, the mouse wheel (D-pad
            // Right / Up on a pad) and GTA's next / previous track keys change the song (a player: "the track restarts
            // and gets stuck on the same radio", Left / Right having changed the song).
            bool songs = _onDemand && _customOn != null;
            int dir = 0, held = 0, song = 0;
            if (pad)
            {

                if (Pressed(FrontendRs) || Pressed(VehLookBehind)) _stickLatched = true;
                float axis = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, RightX);
                if (Math.Abs(axis) >= _deadzone)
                {
                    if (!_stickLatched)
                    {
                        dir = axis > 0f ? 1 : -1;
                        _stickLatched = true;
                    }
                }
                else
                {
                    _stickLatched = false;
                    int dpad = JustPressed(CellRight) ? 1 : JustPressed(CellUp) ? -1 : 0;
                    if (songs) song = dpad;
                    else
                    {
                        dir = dpad;
                        if (Pressed(CellRight)) held = 1;
                        else if (Pressed(CellUp)) held = -1;
                    }
                }
            }
            else
            {
                _stickLatched = false;
                int wheel = !_scrollRadio ? 0 : JustPressed(WheelNext) ? 1 : JustPressed(WheelPrev) ? -1 : 0;
                if (JustPressed(CellRight)) dir = 1;
                else if (JustPressed(CellLeft)) dir = -1;
                else if (songs) song = wheel;
                else dir = wheel;

                if (Pressed(CellRight)) held = 1;
                else if (Pressed(CellLeft)) held = -1;
            }
            if (songs && song == 0) song = JustPressed(VehNextTrack) ? 1 : JustPressed(VehPrevTrack) ? -1 : 0;

            if (song > 0) _custom.Next();
            else if (song < 0) _custom.Previous();

            if (dir != 0)
            {
                Step(dir);
                _navDir = dir;
                _navHeldSince = _navLastStep = now;
            }
            else if (_autoRepeat && held != 0 && held == _navDir)
            {
                if (now - _navHeldSince > _autoRepeatDelay && now - _navLastStep > _autoRepeatRate)
                {
                    Step(held);
                    _navLastStep = now;
                }
            }
            else if (held == 0)
            {
                _navDir = 0;
            }
        }

        // ---- GTA VI's look: the keys ----------------------------------------------------------------
        // Up / Down (the right stick up / down) move along VEHICLE / RADIO / ON DEMAND. Cross is Space
        // or Enter on a keyboard (and a right-stick click on RADIO, where it was the mute); Square is
        // ListKey (X). Left / Right, the mouse wheel, the right stick, D-pad Right / Up and LB / RB
        // step. On Demand keeps its own keys: Space or a right-stick click mutes, the mouse wheel and
        // D-pad change the song. While a list (Square) is up it has the keys: Up / Down along it,
        // Cross on a row, Square or Circle (Backspace) puts it away.

        private void ViInput(long now, bool pad)
        {
            foreach (int c in ViHeld) Disable(c);
            Disable(FrontendAccept);
            Disable(FrontendCancel);
            Disable(FrontendX);
            Disable(FrontendLb);
            Disable(FrontendRb);
            Disable(PhoneSelect);
            Disable(PhoneCancel);
            Disable(PhoneOption);
            Disable(PhoneExtraOption);
            if (pad) Disable(FrontendRs);

            // a passenger while the radio is the driver's (DriverOnly), or moved there with SEAT: the car's controls only
            bool radioOurs = CanUseRadio();
            if (!radioOurs && _cat != RadioHud.View.Vehicle)
            {
                if (!VehicleRow()) return;
                SetCat(RadioHud.View.Vehicle);
            }

            // Up / Down: the stick latched to one move a push, as the switch was
            bool up = false, down = false;
            if (pad)
            {
                float y = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, RightY);
                if (_invertSwitch) y = -y;
                if (Math.Abs(y) >= _deadzone)
                {
                    if (!_stickYLatched)
                    {
                        _stickYLatched = true;
                        if (y < 0f) up = true; else down = true;
                    }
                }
                else _stickYLatched = false;
            }
            else
            {
                _stickYLatched = false;
                up = JustPressed(CellUp);
                down = JustPressed(CellDown);
            }
            bool cross = JustPressed(FrontendAccept) || (!pad && JustPressed(Handbrake));
            // (the click reads as two controls; one press per click however they arrive)
            bool rsClick = pad && (JustPressed(FrontendRs) || JustPressed(VehLookBehind)) && now - _muteToggledAt > 250;
            if (rsClick) _muteToggledAt = now;
            bool listKey = !pad && _listKey != Keys.None && Game.IsKeyPressed(_listKey);
            bool square = pad ? JustPressed(FrontendX) : listKey && !_listKeyWasDown;
            _listKeyWasDown = listKey;
            bool back = JustPressed(PhoneCancel) || (pad && JustPressed(FrontendCancel));

            if (_cat == RadioHud.View.Vehicle && _veh.ListOpen)
            {
                if (pad && !up && !down)
                {
                    up = JustPressed(CellUp);
                    down = JustPressed(CellDown);
                }
                if (up) _veh.ListStep(-1);
                else if (down) _veh.ListStep(1);
                if (cross) VehSafe(() => { if (_veh.ListAct(RealTime.Ms)) _hud.Pressed(0); PushState(false); });
                else if (square || back) _veh.CloseList();
                // the list has the keys: the strip holds still, the stick until it is let go
                _stickLatched = true;
                _navDir = 0;
                return;
            }

            if (radioOurs)
            {
                if (up) MoveCat(-1);
                else if (down) MoveCat(1);
            }

            switch (_cat)
            {
                case RadioHud.View.Vehicle:
                    if (cross) VehSafe(() => { if (_veh.Act(RealTime.Ms)) _hud.Pressed(0); PushState(false); });
                    else if (square && _veh.CurrentHasList) VehSafe(() => { _veh.OpenList(RealTime.Ms); _hud.Pressed(1); });
                    break;
                case RadioHud.View.Radio:
                    if (cross || rsClick) PowerToggle(now);
                    break;
                default:
                    // On Demand, as it was: Space, or a right-stick click, mutes ([Radio] MuteInWheel)
                    if (_muteInWheel && (pad ? rsClick : JustPressed(Handbrake)))
                    {
                        ToggleMute();
                        _hud.Pressed(0);
                    }
                    break;
            }

            ViNavigate(now, pad);
        }

        // Stepping, as the old wheel's (ClassicInput), with LB / RB on a pad as GTA VI steps.
        private void ViNavigate(long now, bool pad)
        {
            bool songs = _cat == RadioHud.View.OnDemand && _onDemand && _customOn != null;
            int dir = 0, held = 0, song = 0;
            if (pad)
            {
                if (Pressed(FrontendRs) || Pressed(VehLookBehind)) _stickLatched = true;
                float axis = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, RightX);
                if (Math.Abs(axis) >= _deadzone)
                {
                    if (!_stickLatched)
                    {
                        dir = axis > 0f ? 1 : -1;
                        _stickLatched = true;
                    }
                }
                else
                {
                    _stickLatched = false;
                    int dpad = JustPressed(CellRight) ? 1 : JustPressed(CellUp) ? -1 : 0;
                    if (songs) song = dpad;
                    else
                    {
                        dir = dpad;
                        if (Pressed(CellRight)) held = 1;
                        else if (Pressed(CellUp)) held = -1;
                    }
                }
                if (dir == 0) dir = JustPressed(FrontendRb) ? 1 : JustPressed(FrontendLb) ? -1 : 0;
                if (held == 0) held = Pressed(FrontendRb) ? 1 : Pressed(FrontendLb) ? -1 : 0;
            }
            else
            {
                _stickLatched = false;
                int wheel = !_scrollRadio ? 0 : JustPressed(WheelNext) ? 1 : JustPressed(WheelPrev) ? -1 : 0;
                if (JustPressed(CellRight)) dir = 1;
                else if (JustPressed(CellLeft)) dir = -1;
                else if (songs) song = wheel;
                else dir = wheel;

                if (Pressed(CellRight)) held = 1;
                else if (Pressed(CellLeft)) held = -1;
            }
            if (songs && song == 0) song = JustPressed(VehNextTrack) ? 1 : JustPressed(VehPrevTrack) ? -1 : 0;

            if (song > 0) _custom.Next();
            else if (song < 0) _custom.Previous();

            if (dir != 0)
            {
                ViStep(dir);
                _navDir = dir;
                _navHeldSince = _navLastStep = now;
            }
            else if (_autoRepeat && held != 0 && held == _navDir)
            {
                if (now - _navHeldSince > _autoRepeatDelay && now - _navLastStep > _autoRepeatRate)
                {
                    ViStep(held);
                    _navLastStep = now;
                }
            }
            else if (held == 0)
            {
                _navDir = 0;
            }
        }

        private void ViStep(int dir)
        {
            switch (_cat)
            {
                case RadioHud.View.Vehicle:
                    VehSafe(() => _veh.Step(dir));
                    PushState(false);
                    break;
                case RadioHud.View.Radio:
                {
                    int n = _stations.Count;
                    if (n == 0) return;
                    _index = ((_index + dir) % n + n) % n;
                    // on, each station is tuned as it is reached; off, stepping only browses
                    if (!RadioOff()) ApplyStation(_stations[_index]);
                    _hud.NowPlaying(null, null);   // the last station's song doesn't stay under the new name
                    _nextTrackPoll = 0;
                    PushState(false);
                    break;
                }
                default:
                    Step(dir);   // On Demand, as it was
                    break;
            }
        }

        private void MoveCat(int delta)
        {
            int lo = VehicleRow() ? (int)RadioHud.View.Vehicle : (int)RadioHud.View.Radio;
            int next = (int)_cat + delta;
            if (next < lo || next > (int)RadioHud.View.OnDemand) return;
            SetCat((RadioHud.View)next);
        }

        // A category: VEHICLE is only a view; into ON DEMAND your music plays and out of it the radio
        // is back, as the switch did.
        private void SetCat(RadioHud.View cat)
        {
            if (cat == _cat) return;
            _veh.CloseList();
            _cat = cat;
            _navDir = 0;
            if (cat == RadioHud.View.Vehicle) ReadVehicle(RealTime.Ms);
            _radioOff = RadioOff();
            PushView();
            if (cat == RadioHud.View.OnDemand) SetOnDemand(true);
            else if (cat == RadioHud.View.Radio && _onDemand) SetOnDemand(false);
            _radioOff = RadioOff();
            PushView();
            PushState(true);
        }

        // GTA VI's look: the radio is off while muted (TURN OFF, MuteKey) or with the car's radio off.
        private bool RadioOff() => _muted || StationOff();

        private bool StationOff()
        {
            // just tuned here: the game can take a moment to name it
            if (_tuned != null && RealTime.Ms - _tunedAt < 1500) return _tuned == OffName;
            string st = PlayerStation();
            if (!string.IsNullOrEmpty(st)) return st == OffName;
            // a muting scene can leave it naming none: then what was put on here
            return _tuned == null || _tuned == OffName;
        }

        // Cross on RADIO. TURN OFF is the mute (MuteKey's too); TURN ON lifts it and puts on the
        // station in the frame, the one browsed to while off.
        private void PowerToggle(long now)
        {
            if (!CanUseRadio() || now - _actionAt < 200) return;
            _actionAt = now;
            if (RadioOff())
            {
                if (_muted)
                {
                    _muted = false;
                    ApplyMute();
                }
                if (_index >= 0 && _index < _stations.Count
                    && !string.Equals(PlayerStation(), _stations[_index].Name, StringComparison.OrdinalIgnoreCase))
                    ApplyStation(_stations[_index]);
            }
            else
            {
                _muted = true;
                ApplyMute();
            }
            _radioOff = RadioOff();
            _hud.Pressed(0);
            PushState(false);
        }

        // ---- GTA VI's look: the VEHICLE tab ----------------------------------------------------
        // Anything it throws is logged once and the tab is put away for the session, so a car
        // the natives don't like can't take the radio with it.

        private void VehSafe(Action a)
        {
            if (_vehBroken) return;
            try { a(); }
            catch (Exception ex) { VehBroke(ex); }
        }

        private void VehBroke(Exception ex)
        {
            if (_vehBroken) return;
            _vehBroken = true;
            Log.Write("Radio", "the VEHICLE tab stopped (the radio carries on): " + ex);
            try { _veh.Release(); } catch { }
            if (_cat == RadioHud.View.Vehicle)
            {
                // the wheel shuts itself next frame if the radio isn't the player's
                _cat = _onDemand ? RadioHud.View.OnDemand : RadioHud.View.Radio;
                PushView();
                PushState(true);
            }
        }

        private void ReadVehicle(long now)
        {
            if (!_vehicleTab) return;
            VehSafe(() => _veh.Refresh(PlayerVehicle(), Function.Call<int>(Hash.PLAYER_PED_ID), now));
        }

        // Every frame: VehicleControls' own upkeep, and while the tab is up the car read again
        // every 150 ms (doors swing, the engine starts, someone takes a seat).
        private void VehicleTick(long now)
        {
            if (!_vehicleTab || _vehBroken) return;
            try
            {
                int ped = Function.Call<int>(Hash.PLAYER_PED_ID);
                int veh = PlayerVehicle();
                _veh.Tick(veh, ped, _wheelOpen, now);
                if (_wheelOpen && _cat == RadioHud.View.Vehicle && now >= _vehPollAt)
                {
                    _vehPollAt = now + 150;
                    _veh.Refresh(veh, ped, now);
                    PushState(false);
                }
            }
            catch (Exception ex) { VehBroke(ex); }
        }

        // ---- GTA VI's look: what the HUD shows --------------------------------------------------

        private void PushView()
        {
            if (!_gta6 || !_hudEnabled) return;
            _hud.SetView(_cat, VehicleRow(), !CanUseRadio());
            _hud.SetOff(ViOff());
        }

        // The strip's off look: the radio off; On Demand muted or with nothing of yours playing.
        private bool ViOff() =>
            _cat == RadioHud.View.Radio ? _radioOff : _cat == RadioHud.View.OnDemand && (_muted || _customOn == null);

        // Every frame the HUD is up: the off look, the list, and the prompts for what the keys do now.
        private void ViHud()
        {
            if (!_wheelOpen && !_hud.Showing) return;
            var none = default(RadioHud.Prompt);
            _hud.SetPad(_wheelOpen ? _openedByControl : Glyphs.UsingPad);
            _hud.SetOff(ViOff());
            _hud.SetList(_wheelOpen && _cat == RadioHud.View.Vehicle && _veh.ListOpen, _veh.Rows, _veh.RowIndex);
            if (!_wheelOpen)
            {
                // a flash (MuteKey): its key and what it does now (closing, the prompts stay as they were)
                if (_hud.Flashing) _hud.SetPrompts(1, new RadioHud.Prompt(_muted ? "TURN ON" : "TURN OFF", null, KeyToken(_muteKey)), none);
                return;
            }
            switch (_cat)
            {
                case RadioHud.View.Vehicle:
                {
                    if (_veh.ListOpen)
                    {
                        _hud.SetPrompts(2, new RadioHud.Prompt(_veh.ListVerb, "A", "SPACE", _veh.ListRowDisabled),
                            new RadioHud.Prompt("BACK", "B", "BKSP"));
                        break;
                    }
                    RadioHud.Item it = _veh.Current;
                    if (it == null) _hud.SetPrompts(0, none, none);
                    else _hud.SetPrompts(it.Verb2 != null ? 2 : 1, new RadioHud.Prompt(it.Verb, "A", "SPACE", it.Disabled),
                        new RadioHud.Prompt(it.Verb2, "X", KeyToken(_listKey)));
                    break;
                }
                case RadioHud.View.Radio:
                    _hud.SetPrompts(1, new RadioHud.Prompt(_radioOff ? "TURN ON" : "TURN OFF", "A", "SPACE"), none);
                    break;
                default:
                {
                    // On Demand's own keys, as they were
                    bool songs = _onDemand && _customOn != null;
                    var mute = new RadioHud.Prompt(_muted ? "UNMUTE" : "MUTE", "RS", "SPACE");
                    var next = new RadioHud.Prompt("NEXT SONG", "DPAD_RIGHT", _scrollRadio ? "WHEEL_DOWN" : null);
                    if (_muteInWheel) _hud.SetPrompts(songs ? 2 : 1, mute, next);
                    else _hud.SetPrompts(songs ? 1 : 0, next, none);
                    break;
                }
            }
        }

        private static string KeyToken(Keys k)
        {
            if (k >= Keys.A && k <= Keys.Z) return k.ToString();
            if (k >= Keys.D0 && k <= Keys.D9) return ((char)('0' + (k - Keys.D0))).ToString();
            if (k >= Keys.F1 && k <= Keys.F12) return k.ToString();
            switch (k)
            {
                case Keys.Space: return "SPACE";
                case Keys.Enter: return "ENTER";
                case Keys.Back: return "BKSP";
                case Keys.Tab: return "TAB";
                case Keys.Delete: return "DEL";
                case Keys.Insert: return "INS";
                case Keys.Home: return "HOME";
                case Keys.End: return "END";
                case Keys.PageUp: return "PGUP";
                case Keys.PageDown: return "PGDN";
                default: return null;
            }
        }

        // GTA VI's close: the menu goes at once, the blur eases off after it.
        private void BlurFade(long now)
        {
            if (_tcFadeAt < 0) return;
            if (_wheelOpen) { _tcFadeAt = -1; return; }
            // something else has put its own on since: it's theirs now
            if (Function.Call<int>(Hash.GET_TIMECYCLE_MODIFIER_INDEX) != _tcIndex) { _tcFadeAt = -1; return; }
            float p = (now - _tcFadeAt) / (float)TcFadeMs;
            if (p >= 1f) { EndBlurFade(); return; }
            Function.Call(Hash.SET_TIMECYCLE_MODIFIER_STRENGTH, _timecycleStrength * (1f - Num.EaseOut(p)));
        }

        // The blur off now (a loading screen, standing down, the script stopping).
        private void EndBlurFade()
        {
            if (_tcFadeAt < 0) return;
            _tcFadeAt = -1;
            Function.Call(Hash.CLEAR_TIMECYCLE_MODIFIER);
        }

        // ---- slow motion -------------------------------------------------------------------
        // client.lua's own thread: eased toward TimeScale while the wheel is open,
        // back to 1 when it closes, TimeScaleFade ms either way (client.lua steps
        // 16 / TimeScaleFade a frame, i.e. at 60 fps; here by real time). It
        // leaves time alone while the crash cam or Focus is running it.

        private void EaseTime(long now)
        {
            long dt = Math.Max(0, Math.Min(100, now - _lastEase));
            _lastEase = now;
            if (_timeScale >= 1f) return;
            if (!_timeOwned && !_wheelOpen) return;   // nothing of ours running (as below, without asking the others)
            if (OtherFeature.CrashCamPlaying || OtherFeature.FocusActive)
            {
                _timeOwned = false;
                return;
            }
            if (!_timeOwned)
            {
                if (!_wheelOpen) return;
                _timeOwned = true;
                float current = Game.TimeScale;
                _timeScaleNow = current > 0.001f && current <= 1f ? current : 1f;
            }

            float target = _wheelOpen ? _timeScale : 1f;
            if (Math.Abs(_timeScaleNow - target) > 0.001f)
            {
                float step = dt / (float)Math.Max(_timeScaleFade, 1);
                _timeScaleNow = _timeScaleNow < target ? Math.Min(target, _timeScaleNow + step) : Math.Max(target, _timeScaleNow - step);
                Function.Call(Hash.SET_TIME_SCALE, _timeScaleNow);
            }
            else if (!_wheelOpen)
            {
                if (_timeScaleNow != 1f) Function.Call(Hash.SET_TIME_SCALE, 1f);
                _timeScaleNow = 1f;
                _timeOwned = false;
            }
        }

        // ---- vanilla radio HUD and controls ----------------------------------------------------
        // The stock wheel shares its button with this one (Q, D-pad Left), so it is
        // suppressed every frame, not only while open. client.lua hides HUD
        // component 20 here, which is the weapon wheel's stats panel; the radio
        // stations HUD it means (HUD_RADIO_STATIONS) is 16.

        private void SuppressVanilla()
        {
            // (and while this one is up, whatever the setting: one station name on screen, not two)
            if (_disableRadioHud || _wheelOpen || _hud.Showing) Function.Call(Hash.HIDE_HUD_COMPONENT_THIS_FRAME, HudRadioStations);
            if (_disableVanillaControls)
            {
                Disable(VehRadioWheel);
                // A keyboard's next / previous station keys keep working as in GTA
                // (the HUD follows the station). On a pad they share D-pad Left
                // with the wheel, which owns it here.
                if (Glyphs.UsingPad)
                {
                    Disable(VehNextRadio);
                    Disable(VehPrevRadio);
                }
            }
        }

        // ---- housekeeping ------------------------------------------------------------------------
        // Re-apply mute when the player changes vehicle, and keep the idle HUD on
        // whatever station is playing.

        private void Housekeeping()
        {
            if ((_muted || _chaseQuiet) && CurrentVehicle() != _mutedVehicle) ApplyMute();
            ChaseMusic();

            string playing = PlayerStation();
            if (_onDemand)
            {
                // On Demand has the car while its radio stays off; a station put on another
                // way (GTA's next / previous station keys) throws the switch back to the radio
                // (the game names no station, an empty name, while the radio is off)
                // (with nothing of yours playing yet, the radio simply carries on underneath)
                if (_customOn == null || string.IsNullOrEmpty(playing) || playing == OffName) return;
                // A muted (or chase-quiet) car keeps naming the station it had, and a car whose
                // radio has only just been put off, or switched back on after a mute, can still
                // name it for a moment: neither is someone tuning in. In those first 2 s the
                // radio is put off again instead.
                if (_muted || _chaseQuiet) return;
                if (RealTime.Ms - _customSince < 2000)
                {
                    int veh = CurrentVehicle();
                    if (veh != 0) Function.Call(Hash.SET_VEH_RADIO_STATION, veh, OffName);
                    Function.Call(Hash.SET_RADIO_TO_STATION_NAME, OffName);
                    return;
                }
                Log.Write("Radio", "On Demand: the car's radio was switched on (" + playing + ")");
                _radioBefore = playing;
                SetOnDemand(false, false);
            }
            if (playing != _lastStation)
            {
                _lastStation = playing;
                if (!_wheelOpen && _stations.Count > 0)
                {
                    for (int i = 0; i < _stations.Count; i++)
                        if (string.Equals(_stations[i].Name, playing, StringComparison.OrdinalIgnoreCase)) { _index = i; break; }
                    PushState(false);
                }
            }
        }

        // ---- audio scenes that silence the radio ---------------------------------------------------
        // Config.RadioMutingScenes: a scene some other script leaves running that
        // takes the car radio down with it is stopped while a station plays, and
        // started again when it stops. Left alone during a character switch,
        // where the game runs CHARACTER_CHANGE_IN_SKY_SCENE itself and would
        // otherwise have it started again after it had finished with it.

        private void MutingScenes()
        {
            if (_mutingScenes.Length == 0) return;
            bool inCar = CurrentVehicle() != 0;
            string station = inCar ? PlayerStation() : null;
            // the station the game names, or the one put on from the wheel (a scene can hide it)
            bool playing = inCar && !_muted && ((station != null && station != OffName) || (_tuned != null && _tuned != OffName));
            if (playing) LiftScenes();
            else if (_suspendedScenes.Count > 0) RestoreScenes();
        }

        private void LiftScenes()
        {
            if (_mutingScenes.Length == 0 || HudBridge.Busy) return;
            foreach (string scene in _mutingScenes)
            {
                if (!Function.Call<bool>(Hash.IS_AUDIO_SCENE_ACTIVE, scene)) continue;
                Function.Call(Hash.STOP_AUDIO_SCENE, scene);
                _suspendedScenes.Add(scene);
                _restartedScenes.Remove(scene);
                Log.Write("Radio", "stopped " + scene + " while a station plays");
            }
        }

        private void RestoreScenes()
        {
            foreach (string scene in _suspendedScenes)
            {
                if (Function.Call<bool>(Hash.IS_AUDIO_SCENE_ACTIVE, scene)) continue;
                Function.Call(Hash.START_AUDIO_SCENE, scene);
                _restartedScenes.Add(scene);
                Log.Write("Radio", "started " + scene + " again (no station playing)");
            }
            _suspendedScenes.Clear();
        }

        // Switched off: GTA's own radio wheel takes over, and neither a scene this wheel started
        // again nor one left running (the save's sky descent can leave one) should keep that radio
        // off, nor be started again later by a wheel that is no longer looking after them.
        private void HandOverScenes()
        {
            LiftScenes();
            foreach (string scene in _restartedScenes)
                if (Function.Call<bool>(Hash.IS_AUDIO_SCENE_ACTIVE, scene)) Function.Call(Hash.STOP_AUDIO_SCENE, scene);
            _restartedScenes.Clear();
            _suspendedScenes.Clear();
        }

        // ---- cleanup ------------------------------------------------------------------------------

        private void Cleanup()
        {
            try
            {
                RestoreScenes();
                if (_timeOwned) Function.Call(Hash.SET_TIME_SCALE, 1f);
                EndBlurFade();
                _veh.Release();
                if (_wheelOpen)
                {
                    if (_timecycle.Length > 0) Function.Call(Hash.CLEAR_TIMECYCLE_MODIFIER);
                    Function.Call(Hash.DISPLAY_RADAR, true);
                }
                if (_minimapHeld)
                {
                    _minimapHeld = false;
                    HudBridge.HoldMinimapHidden(false);
                    HudBridge.HoldTopRightHidden(false);
                }
                if (_wheelButtonHeld)
                {
                    _wheelButtonHeld = false;
                    HudBridge.HoldVehicleWheelButton(false);
                }
                if (_muted || _chaseQuiet)
                {
                    _muted = _chaseQuiet = false;
                    ApplyMute();
                }
                _customOn = null;
                _custom?.Release();
                ReleaseSwapWheel();
                IsOpen = false;
            }
            catch { }
        }

        // ---- switched from GTA6Hud's HUD OPTIONS menu (HudMenu) ------------------------------------

        internal static RadioWheel Instance { get; private set; }

        /// <summary>Whether this wheel is on ([Radio] Enabled, as switched since).</summary>
        internal static bool On => Instance != null && Instance._enabled;

        /// <summary>On or off from now on; the next frame does the rest.</summary>
        internal static void Switch(bool on)
        {
            if (Instance != null) Instance._enabled = on;
        }

        // Switched off: GTA's own radio wheel is back, so this one lets go of everything it
        // holds, and a car playing your own music gets back the station it had before.
        private void StandDown()
        {
            _wasOn = false;
            try
            {
                if (_wheelOpen) CloseWheel();
                EndBlurFade();
                _veh.Release();
                if (_timeOwned)
                {
                    Function.Call(Hash.SET_TIME_SCALE, 1f);
                    _timeScaleNow = 1f;
                    _timeOwned = false;
                }
                if (_onDemand)
                {
                    if (_customVeh != 0 && Function.Call<bool>(Hash.DOES_ENTITY_EXIST, _customVeh))
                        Function.Call(Hash.SET_VEH_RADIO_STATION, _customVeh, string.IsNullOrEmpty(_radioBefore) ? OffName : _radioBefore);
                    SetOnDemand(false, false);
                }
                _customOn = null;
                _custom?.Update(false, 0f);
                if (_muted || _chaseQuiet)
                {
                    _muted = _chaseQuiet = false;
                    ApplyMute();
                }
                ReleaseSwapWheel();
                HandOverScenes();
                Log.Write("Radio", "switched off in HUD OPTIONS: GTA's own radio wheel is back");
            }
            catch (Exception ex) { Log.Write("Radio", "switching off: " + ex.Message); }
        }

        // ---- GTA6Hud's radio -----------------------------------------------------------------------

        /// <summary>
        /// Whether GTA6Hud's radio wheel is on: its live setting (GTA6Hud.Ref.
        /// RadioUiEnabled, read by reflection), or GTA6Hud.ini [Radio] Enabled
        /// until GTA6Hud is found. Off when GTA6Hud is not installed.
        /// </summary>
        private static class Gta6HudRadio
        {
            private static FieldInfo _field;
            private static long _nextLook;
            private static int _looks;
            private static bool? _ini;

            public static bool Enabled
            {
                get
                {
                    if (_field == null && _looks < 30 && RealTime.Ms >= _nextLook)
                    {
                        _looks++;
                        _nextLook = RealTime.Ms + 1000;
                        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                        {
                            try
                            {
                                Type t = asm.GetType("GTA6Hud.Ref", false);
                                FieldInfo f = t?.GetField("RadioUiEnabled", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                                if (f != null && f.FieldType == typeof(bool)) { _field = f; break; }
                            }
                            catch { }
                        }
                    }
                    if (_field != null)
                    {
                        try { return (bool)_field.GetValue(null); } catch { }
                    }
                    if (_ini == null)
                    {
                        string path = Path.Combine(Paths.Scripts ?? ".", "GTA6Hud.ini");
                        bool on = false;
                        try { UserLayer.SyncPath(path); if (File.Exists(path)) on = ScriptSettings.Load(path).GetValue("Radio", "Enabled", true); } catch { }
                        _ini = on;
                    }
                    return _ini.Value;
                }
            }
        }

        /// <summary>The other 2.5 features that run time themselves, looked up by name.</summary>
        private static class OtherFeature
        {
            private static PropertyInfo _crash, _focus;
            private static bool _looked;

            private static void Look()
            {
                if (_looked) return;
                _looked = true;
                Assembly asm = typeof(RadioWheel).Assembly;
                _crash = asm.GetType("ViExtras.CrashCam", false)?.GetProperty("IsPlaying", BindingFlags.Public | BindingFlags.Static);
                _focus = asm.GetType("ViExtras.Focus", false)?.GetProperty("IsActive", BindingFlags.Public | BindingFlags.Static);
            }

            private static bool Read(PropertyInfo p)
            {
                try { return p != null && (bool)p.GetValue(null); } catch { return false; }
            }

            public static bool CrashCamPlaying { get { Look(); return Read(_crash); } }
            public static bool FocusActive { get { Look(); return Read(_focus); } }
        }
    }
}
