// The radio wheel's VEHICLE tab: what each tile does to the car, and what it
// shows. The controls are v-vehControl's (vipex, github.com/vipexv/v-vehControl:
// engine, indicators, hazards, interior light, every door and window, the
// seats) plus GTA VI's own headlights and underglow, done with single player's
// natives; none of v-vehControl's code or look is used.
// Credits and licence: see Radio.cs.
using System;
using System.Collections.Generic;
using System.Drawing;
using GTA.Native;

namespace ViExtras
{
    /// <summary>
    /// The VEHICLE tab's tiles, in GTA VI's order and then v-vehControl's:
    /// HEADLIGHTS, HAZARDS, UNDERGLOW, ENGINE, TRUNK, HOOD, DOORS, WINDOWS, SEAT,
    /// LEFT INDICATOR, RIGHT INDICATOR, INTERIOR LIGHT. A tile the car lacks is
    /// left out (no neons, no trunk, a bike's doors); one the player may not use
    /// is dimmed with its prompt greyed: the driver may use everything, a
    /// passenger only their own door and window, and SEAT.
    ///
    /// Single player has no getter for the indicators, the hazards, the interior
    /// light or a window rolled down (FiveM's are its own, and SHVDN's read
    /// memory), so those are kept here, per car, from what was last set. Doors and
    /// the engine are read from the game, except just after one is changed here:
    /// the wheel runs in slow motion, and a door closing reads open until it
    /// latches, an engine starting reads off until it has turned over. Until the
    /// game agrees (or 10 s pass) the tile shows what was asked for.
    /// </summary>
    internal sealed class VehicleControls
    {
        internal enum Fn { Headlights, Hazards, Underglow, Engine, Trunk, Hood, Doors, Windows, Seat, LeftIndicator, RightIndicator, InteriorLight }

        private static readonly Fn[] Order =
        {
            Fn.Headlights, Fn.Hazards, Fn.Underglow, Fn.Engine, Fn.Trunk, Fn.Hood, Fn.Doors, Fn.Windows, Fn.Seat,
            Fn.LeftIndicator, Fn.RightIndicator, Fn.InteriorLight,
        };

        internal static readonly Color Plain = Color.FromArgb(182, 182, 178);
        private static readonly Color AutoYellow = Color.FromArgb(237, 229, 65);
        private static readonly Color LowGreen = Color.FromArgb(181, 237, 156);
        private static readonly Color HighBlue = Color.FromArgb(107, 217, 235);
        private static readonly Color OnGreen = Color.FromArgb(175, 234, 152);
        private static readonly Color EngineOff = Color.FromArgb(220, 96, 23);
        private static readonly Color HazardAmber = Color.FromArgb(255, 176, 46);

        private const int PreventAutoShuffle = 184;   // CPED_CONFIG_FLAG_PreventAutoShuffleToDriversSeat
        private const int HoodDoor = 4, TrunkDoor = 5;
        private const int ActCooldownMs = 250, TrustMs = 10000;

        // What is kept per car (by handle).
        private sealed class Car
        {
            public int Lights;                     // 0 automatic, 1 off, 2 low beam, 3 high beam
            public bool Hazards, Left, Right, Interior;
            public int NeonMask;                   // the sides with neons (bits 0..3), as last seen lit
            public bool NeonOff;                   // switched off here
            public readonly bool[] WindowDown = new bool[4];
            public readonly long[] DoorAt = new long[6];
            public readonly bool[] DoorWant = new bool[6];
            public long EngineAt;
            public bool EngineWant;
            public long LightsAt;
        }

        private readonly Dictionary<int, Car> _cars = new Dictionary<int, Car>();
        private readonly Dictionary<Fn, RadioHud.Item> _items = new Dictionary<Fn, RadioHud.Item>();
        private Fn _focus = Fn.Headlights;
        private long _actAt;
        private int _noShufflePed;

        // the car and where the player sits in it, as last read
        private int _veh, _ped, _seat = -2, _seats;
        private bool _bicycle, _bike, _quad;
        private readonly bool[] _doorOk = new bool[6];

        /// <summary>The tiles shown, in order. A new list after each Refresh.</summary>
        public List<RadioHud.Item> Tiles { get; private set; } = new List<RadioHud.Item>();
        public int Index { get; private set; }
        public RadioHud.Item Current => Index >= 0 && Index < Tiles.Count ? Tiles[Index] : null;

        // ---- the list (Square): every door, window or seat ----------------------------
        public bool ListOpen { get; private set; }
        public List<RadioHud.Row> Rows { get; private set; } = new List<RadioHud.Row>();
        public int RowIndex { get; private set; }
        private Fn _listFn;

        // ---- every frame ------------------------------------------------------------------

        /// <summary>
        /// Every frame, wheel open or not: flag 184 comes off once the player is out
        /// of the car it was set for, and the game's own headlight button (H, D-pad
        /// Right) takes a car whose lights were set here back to automatic.
        /// </summary>
        public void Tick(int veh, int ped, bool wheelOpen, long now)
        {
            if (_noShufflePed != 0 && (veh == 0 || ped != _noShufflePed))
            {
                if (Function.Call<bool>(Hash.DOES_ENTITY_EXIST, _noShufflePed))
                    Function.Call(Hash.SET_PED_CONFIG_FLAG, _noShufflePed, PreventAutoShuffle, false);
                _noShufflePed = 0;
            }
            if (veh == 0 || !_cars.TryGetValue(veh, out Car car) || car.Lights == 0) return;
            if (!wheelOpen && Function.Call<bool>(Hash.IS_CONTROL_JUST_PRESSED, 0, 74))
            {
                car.Lights = 0;
                ApplyLights(veh, 0);
                return;
            }
            // high beams set again now and then, in case the game drops them
            if (car.Lights == 3 && now - car.LightsAt > 500)
            {
                car.LightsAt = now;
                Function.Call(Hash.SET_VEHICLE_FULLBEAM, veh, true);
            }
        }

        /// <summary>Lets go of everything set on the player (the script stopping).</summary>
        public void Release()
        {
            if (_noShufflePed != 0 && Function.Call<bool>(Hash.DOES_ENTITY_EXIST, _noShufflePed))
                Function.Call(Hash.SET_PED_CONFIG_FLAG, _noShufflePed, PreventAutoShuffle, false);
            _noShufflePed = 0;
            ListOpen = false;
        }

        // ---- reading the car ----------------------------------------------------------------

        /// <summary>Reads the car (veh: the one the player is in, any seat; 0 for none) and rebuilds the tiles.</summary>
        public void Refresh(int veh, int ped, long now)
        {
            _veh = veh;
            _ped = ped;
            var list = new List<RadioHud.Item>();
            if (veh == 0 || !Function.Call<bool>(Hash.DOES_ENTITY_EXIST, veh))
            {
                _veh = 0;
                Tiles = list;
                Index = 0;
                ListOpen = false;
                return;
            }
            int model = Function.Call<int>(Hash.GET_ENTITY_MODEL, veh);
            _bicycle = Function.Call<bool>(Hash.IS_THIS_MODEL_A_BICYCLE, model);
            _bike = Function.Call<bool>(Hash.IS_THIS_MODEL_A_BIKE, model);
            _quad = Function.Call<bool>(Hash.IS_THIS_MODEL_A_QUADBIKE, model);
            _seats = Math.Max(1, Function.Call<int>(Hash.GET_VEHICLE_MODEL_NUMBER_OF_SEATS, model));
            _seat = -2;
            for (int s = -1; s <= _seats - 2; s++)
                if (Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, veh, s, false) == ped) { _seat = s; break; }
            for (int i = 0; i < _doorOk.Length; i++)
                _doorOk[i] = Function.Call<bool>(Hash.GET_IS_DOOR_VALID, veh, i) && !Function.Call<bool>(Hash.IS_VEHICLE_DOOR_DAMAGED, veh, i);

            Car car = CarOf(veh);
            ReadNeons(veh, car);
            foreach (Fn fn in Order)
            {
                if (!Has(fn, car)) continue;
                RadioHud.Item item = ItemOf(fn);
                Fill(item, fn, car, now);
                list.Add(item);
            }
            Tiles = list;
            int at = list.FindIndex(x => x.Tag == (int)_focus);
            Index = at >= 0 ? at : Math.Max(0, Math.Min(Index, list.Count - 1));
            if (list.Count > 0) _focus = (Fn)list[Index].Tag;
            if (ListOpen)
            {
                if (at < 0 || !HasList(_focus)) ListOpen = false;
                else BuildRows(car, now);
            }
        }

        private bool Driver => _seat == -1;

        // The player's own door and window (0 front left .. 3 rear right), or -1.
        private int Own => _seat >= -1 && _seat <= 2 ? _seat + 1 : -1;

        private bool AnySideDoor => _doorOk[0] || _doorOk[1] || _doorOk[2] || _doorOk[3];

        private bool Has(Fn fn, Car car)
        {
            switch (fn)
            {
                case Fn.Underglow: return !_bicycle && car.NeonMask != 0;
                case Fn.Trunk: return _doorOk[TrunkDoor];
                case Fn.Hood: return _doorOk[HoodDoor];
                case Fn.Doors: return AnySideDoor;
                case Fn.Windows: return AnySideDoor && !_bike && !_bicycle && !_quad;
                case Fn.Seat: return _seats > 1;
                case Fn.InteriorLight: return !_bicycle && !_bike && !_quad;
                default: return !_bicycle;   // headlights, hazards, engine, indicators
            }
        }

        private static bool HasList(Fn fn) => fn == Fn.Doors || fn == Fn.Windows || fn == Fn.Seat;

        private Car CarOf(int veh)
        {
            if (_cars.TryGetValue(veh, out Car car)) return car;
            if (_cars.Count > 32)
            {
                var gone = new List<int>();
                foreach (int h in _cars.Keys) if (!Function.Call<bool>(Hash.DOES_ENTITY_EXIST, h)) gone.Add(h);
                foreach (int h in gone) _cars.Remove(h);
            }
            car = new Car();
            _cars[veh] = car;
            return car;
        }

        // The sides with neons: whatever is lit, unless they were switched off here (then the
        // sides seen lit before). Lit again by something else (Leonida Customs), they count as on.
        private static void ReadNeons(int veh, Car car)
        {
            int mask = 0;
            for (int i = 0; i < 4; i++)
                if (Function.Call<bool>(Hash.GET_VEHICLE_NEON_ENABLED, veh, i)) mask |= 1 << i;
            if (!car.NeonOff) car.NeonMask = mask;
            else if (mask != 0) { car.NeonOff = false; car.NeonMask = mask; }
        }

        private bool DoorOpen(Car car, int door, long now)
        {
            bool actual = Function.Call<float>(Hash.GET_VEHICLE_DOOR_ANGLE_RATIO, _veh, door) > 0.01f;
            if (car.DoorAt[door] != 0)
            {
                if (actual == car.DoorWant[door] || now - car.DoorAt[door] > TrustMs) car.DoorAt[door] = 0;
                else return car.DoorWant[door];
            }
            return actual;
        }

        private bool EngineOn(Car car, long now)
        {
            bool actual = Function.Call<bool>(Hash.GET_IS_VEHICLE_ENGINE_RUNNING, _veh);
            if (car.EngineAt != 0)
            {
                if (actual == car.EngineWant || now - car.EngineAt > TrustMs) car.EngineAt = 0;
                else return car.EngineWant;
            }
            return actual;
        }

        private bool SeatFree(int s) => Function.Call<bool>(Hash.IS_VEHICLE_SEAT_FREE, _veh, s, false);

        private int NextFreeSeat()
        {
            int count = _seats;   // seats -1 .. count - 2
            int from = _seat >= -1 ? _seat : -1;
            for (int k = 1; k < count; k++)
            {
                int s = (from + 1 + k) % count - 1;   // the seat after `from`, round to the driver's
                if (s != _seat && SeatFree(s)) return s;
            }
            return -2;
        }

        // ---- what a tile shows -------------------------------------------------------------

        private RadioHud.Item ItemOf(Fn fn)
        {
            if (!_items.TryGetValue(fn, out RadioHud.Item item))
            {
                item = new RadioHud.Item { Name = "VEH:" + fn, Tag = (int)fn, Resolved = true };
                _items[fn] = item;
            }
            return item;
        }

        private void Fill(RadioHud.Item it, Fn fn, Car car, long now)
        {
            it.Verb2 = null;
            it.IconColor = Plain;
            it.Disabled = !Driver;
            switch (fn)
            {
                case Fn.Headlights:
                    it.Label = "HEADLIGHTS";
                    switch (car.Lights)
                    {
                        case 1: it.StateWord = "OFF"; it.Verb = "TURN ON - LOW"; it.Icon = "vehctl_headlights_off"; break;
                        case 2: it.StateWord = "LOW BEAM"; it.Verb = "TURN ON - HIGH"; it.Icon = "vehctl_headlights_low"; it.IconColor = LowGreen; break;
                        case 3: it.StateWord = "HIGH BEAM"; it.Verb = "TURN ON - AUTO"; it.Icon = "vehctl_headlights_high"; it.IconColor = HighBlue; break;
                        default: it.StateWord = "AUTOMATIC"; it.Verb = "TURN OFF"; it.Icon = "vehctl_headlights_auto"; it.IconColor = AutoYellow; break;
                    }
                    break;
                case Fn.Hazards:
                    it.Label = "HAZARDS";
                    OnOff(it, car.Hazards, "vehctl_hazards", HazardAmber, false);
                    break;
                case Fn.Underglow:
                    it.Label = "UNDERGLOW";
                    OnOff(it, !car.NeonOff, "vehctl_underglow", OnGreen, true);
                    break;
                case Fn.Engine:
                {
                    it.Label = "ENGINE";
                    bool on = EngineOn(car, now);
                    it.StateWord = on ? "ON" : "OFF";
                    it.Verb = on ? "TURN OFF" : "TURN ON";
                    it.Icon = "vehctl_engine";
                    if (!on) it.IconColor = EngineOff;
                    break;
                }
                case Fn.Trunk:
                    it.Label = "TRUNK";
                    Door(it, DoorOpen(car, TrunkDoor, now), "vehctl_trunk");
                    break;
                case Fn.Hood:
                    it.Label = "HOOD";
                    Door(it, DoorOpen(car, HoodDoor, now), "vehctl_hood");
                    break;
                case Fn.Doors:
                {
                    it.Label = "DOORS";
                    int own = Own;
                    bool mine = own >= 0 && _doorOk[own];
                    Door(it, mine && DoorOpen(car, own, now), "vehctl_door");
                    if (!mine) it.StateWord = "";
                    it.Disabled = !mine;
                    it.Verb2 = "ALL DOORS";
                    break;
                }
                case Fn.Windows:
                {
                    it.Label = "WINDOWS";
                    int own = Own;
                    bool mine = own >= 0 && _doorOk[own];
                    bool down = mine && car.WindowDown[own];
                    it.StateWord = !mine ? "" : down ? "OPEN" : "CLOSED";
                    it.Verb = down ? "ROLL UP" : "ROLL DOWN";
                    it.Icon = down ? "vehctl_window_up" : "vehctl_window_down";
                    it.Disabled = !mine;
                    it.Verb2 = "ALL WINDOWS";
                    break;
                }
                case Fn.Seat:
                    it.Label = "SEAT";
                    it.StateWord = SeatName(_seat);
                    it.Verb = "NEXT SEAT";
                    it.Icon = "vehctl_seat";
                    it.Disabled = NextFreeSeat() < -1;
                    it.Verb2 = "CHOOSE SEAT";
                    break;
                case Fn.LeftIndicator:
                    it.Label = "LEFT INDICATOR";
                    OnOff(it, car.Left, "vehctl_indicator_left", OnGreen, false);
                    break;
                case Fn.RightIndicator:
                    it.Label = "RIGHT INDICATOR";
                    OnOff(it, car.Right, "vehctl_indicator_right", OnGreen, false);
                    break;
                case Fn.InteriorLight:
                    it.Label = "INTERIOR LIGHT";
                    OnOff(it, car.Interior, "vehctl_interior_light", AutoYellow, true);
                    break;
            }
        }

        private static void OnOff(RadioHud.Item it, bool on, string icon, Color onColor, bool toggle)
        {
            it.StateWord = on ? "ON" : "OFF";
            it.Verb = toggle ? "TOGGLE" : on ? "TURN OFF" : "TURN ON";
            it.Icon = icon;
            if (on) it.IconColor = onColor;
        }

        private static void Door(RadioHud.Item it, bool open, string icon)
        {
            it.StateWord = open ? "OPEN" : "CLOSED";
            it.Verb = "TOGGLE";
            it.Icon = icon;
        }

        private static string DoorName(int i)
        {
            switch (i)
            {
                case 0: return "FRONT LEFT";
                case 1: return "FRONT RIGHT";
                case 2: return "REAR LEFT";
                case 3: return "REAR RIGHT";
                case HoodDoor: return "HOOD";
                default: return "TRUNK";
            }
        }

        private static string SeatName(int s)
        {
            switch (s)
            {
                case -1: return "DRIVER";
                case 0: return "PASSENGER";
                case 1: return "REAR LEFT";
                case 2: return "REAR RIGHT";
                case -2: return "";
                default: return "SEAT " + (s + 2);
            }
        }

        // ---- moving along the row ------------------------------------------------------

        public void Step(int dir)
        {
            ListOpen = false;
            int n = Tiles.Count;
            if (n == 0) return;
            Index = ((Index + dir) % n + n) % n;
            _focus = (Fn)Tiles[Index].Tag;
        }

        // ---- Cross ---------------------------------------------------------------------

        /// <summary>Cross on the tile in the frame. True when something was done.</summary>
        public bool Act(long now)
        {
            RadioHud.Item it = Current;
            if (it == null || it.Disabled || _veh == 0 || now - _actAt < ActCooldownMs) return false;
            if (!_cars.TryGetValue(_veh, out Car car)) return false;
            _actAt = now;
            int veh = _veh;
            switch ((Fn)it.Tag)
            {
                case Fn.Headlights:
                    car.Lights = (car.Lights + 1) % 4;   // automatic, off, low beam, high beam
                    ApplyLights(veh, car.Lights);
                    car.LightsAt = now;
                    break;
                case Fn.Hazards:
                {
                    bool on = !car.Hazards;
                    car.Hazards = on;
                    car.Left = car.Right = false;
                    Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS, veh, 0, on);
                    Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS, veh, 1, on);
                    break;
                }
                case Fn.Underglow:
                {
                    bool on = car.NeonOff;
                    for (int i = 0; i < 4; i++)
                        if ((car.NeonMask & (1 << i)) != 0) Function.Call(Hash.SET_VEHICLE_NEON_ENABLED, veh, i, on);
                    car.NeonOff = !on;
                    break;
                }
                case Fn.Engine:
                {
                    bool on = !EngineOn(car, now);
                    Function.Call(Hash.SET_VEHICLE_ENGINE_ON, veh, on, false, true);
                    car.EngineWant = on;
                    car.EngineAt = now;
                    break;
                }
                case Fn.Trunk: ToggleDoor(car, TrunkDoor, now); break;
                case Fn.Hood: ToggleDoor(car, HoodDoor, now); break;
                case Fn.Doors: ToggleDoor(car, Own, now); break;
                case Fn.Windows: ToggleWindow(car, Own); break;
                case Fn.Seat:
                {
                    int s = NextFreeSeat();
                    if (s < -1) return false;
                    MoveTo(s);
                    break;
                }
                case Fn.LeftIndicator: Indicator(car, true); break;
                case Fn.RightIndicator: Indicator(car, false); break;
                case Fn.InteriorLight:
                    car.Interior = !car.Interior;
                    Function.Call(Hash.SET_VEHICLE_INTERIORLIGHT, veh, car.Interior);
                    break;
            }
            Refresh(_veh, _ped, now);
            return true;
        }

        // GTA VI's four headlight settings, on single player's light settings: 0 the game's
        // own (automatic), 1 forced off, 2 forced on, with or without the full beam.
        private static void ApplyLights(int veh, int mode)
        {
            Function.Call(Hash.SET_VEHICLE_LIGHTS, veh, mode == 0 ? 0 : mode == 1 ? 1 : 2);
            Function.Call(Hash.SET_VEHICLE_FULLBEAM, veh, mode == 3);
        }

        // One indicator on turns the other one and the hazards off.
        private void Indicator(Car car, bool left)
        {
            bool on = !(left ? car.Left : car.Right);
            if (car.Hazards || (on && (left ? car.Right : car.Left)))
            {
                Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS, _veh, 0, false);
                Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS, _veh, 1, false);
                car.Hazards = car.Left = car.Right = false;
            }
            Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS, _veh, left ? 1 : 0, on);   // 1 left, 0 right
            if (left) car.Left = on; else car.Right = on;
        }

        private void ToggleDoor(Car car, int door, long now)
        {
            if (door < 0 || door >= _doorOk.Length || !_doorOk[door]) return;
            bool open = DoorOpen(car, door, now);
            if (open) Function.Call(Hash.SET_VEHICLE_DOOR_SHUT, _veh, door, false);
            else Function.Call(Hash.SET_VEHICLE_DOOR_OPEN, _veh, door, false, false);
            car.DoorWant[door] = !open;
            car.DoorAt[door] = now;
        }

        private void ToggleWindow(Car car, int window)
        {
            if (window < 0 || window > 3 || !_doorOk[window]) return;
            if (car.WindowDown[window]) Function.Call(Hash.ROLL_UP_WINDOW, _veh, window);
            else Function.Call(Hash.ROLL_DOWN_WINDOW, _veh, window);
            car.WindowDown[window] = !car.WindowDown[window];
        }

        // Straight into the seat, as v-vehControl does. Out of the driver's seat, flag 184 keeps
        // the player from shuffling back across (it comes off again when they leave the car).
        private void MoveTo(int seat)
        {
            if (seat == _seat || !SeatFree(seat)) return;
            if (seat == -1)
            {
                Function.Call(Hash.SET_PED_CONFIG_FLAG, _ped, PreventAutoShuffle, false);
                if (_noShufflePed == _ped) _noShufflePed = 0;
            }
            else
            {
                Function.Call(Hash.SET_PED_CONFIG_FLAG, _ped, PreventAutoShuffle, true);
                _noShufflePed = _ped;
            }
            bool keep = Config.Get("Radio", "KeepSeatStation", true);
            string station = keep ? Function.Call<string>(Hash.GET_PLAYER_RADIO_STATION_NAME) : null;
            Function.Call(Hash.SET_PED_INTO_VEHICLE, _ped, _veh, seat);
            if (keep && Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, _ped, false) == _veh)
            {
                if (string.IsNullOrEmpty(station)) station = "OFF";
                if (Function.Call<string>(Hash.GET_PLAYER_RADIO_STATION_NAME) != station)
                    Function.Call(Hash.SET_VEH_RADIO_STATION, _veh, station);
            }
        }

        // ---- the list ------------------------------------------------------------------

        public bool CurrentHasList => Current != null && HasList((Fn)Current.Tag);

        public void OpenList(long now)
        {
            if (!CurrentHasList || _veh == 0 || !_cars.TryGetValue(_veh, out Car car)) return;
            _listFn = (Fn)Current.Tag;
            ListOpen = true;
            BuildRows(car, now);
            // start on the player's own door, window or seat
            int own = _listFn == Fn.Seat ? _seat : Own;
            int at = Rows.FindIndex(r => r.Index == own);
            RowIndex = at >= 0 ? at : 0;
        }

        public void CloseList() => ListOpen = false;

        public void ListStep(int dir)
        {
            int n = Rows.Count;
            if (n == 0) return;
            RowIndex = ((RowIndex + dir) % n + n) % n;
        }

        /// <summary>What Cross does to the row in focus.</summary>
        public string ListVerb
        {
            get
            {
                RadioHud.Row r = RowIndex >= 0 && RowIndex < Rows.Count ? Rows[RowIndex] : null;
                if (r == null) return "";
                if (_listFn == Fn.Seat) return "SIT HERE";
                if (_listFn == Fn.Windows) return r.State == "OPEN" ? "ROLL UP" : "ROLL DOWN";
                return "TOGGLE";
            }
        }

        public bool ListRowDisabled => RowIndex < 0 || RowIndex >= Rows.Count || Rows[RowIndex].Disabled;

        public bool ListAct(long now)
        {
            if (!ListOpen || ListRowDisabled || _veh == 0 || now - _actAt < ActCooldownMs) return false;
            if (!_cars.TryGetValue(_veh, out Car car)) return false;
            _actAt = now;
            int i = Rows[RowIndex].Index;
            if (_listFn == Fn.Doors) ToggleDoor(car, i, now);
            else if (_listFn == Fn.Windows) ToggleWindow(car, i);
            else MoveTo(i);
            Refresh(_veh, _ped, now);
            return true;
        }

        private void BuildRows(Car car, long now)
        {
            var rows = new List<RadioHud.Row>();
            if (_listFn == Fn.Seat)
            {
                for (int s = -1; s <= _seats - 2; s++)
                {
                    bool me = s == _seat, free = !me && SeatFree(s);
                    rows.Add(new RadioHud.Row { Index = s, Label = SeatName(s), State = me ? "CURRENT" : free ? "FREE" : "OCCUPIED", Disabled = !free });
                }
            }
            else
            {
                for (int i = 0; i < 4; i++)
                {
                    if (!_doorOk[i]) continue;
                    bool open = _listFn == Fn.Doors ? DoorOpen(car, i, now) : car.WindowDown[i];
                    rows.Add(new RadioHud.Row { Index = i, Label = DoorName(i), State = open ? "OPEN" : "CLOSED", Disabled = !Driver && i != Own });
                }
            }
            Rows = rows;
            if (RowIndex >= rows.Count) RowIndex = Math.Max(0, rows.Count - 1);
        }
    }
}
