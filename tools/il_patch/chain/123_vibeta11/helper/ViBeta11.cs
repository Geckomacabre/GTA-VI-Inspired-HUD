

using System;
using System.Collections.Generic;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViBeta11
{
    static bool _viBeta11Done;
    static bool _vb11Read;
    static int _vb11At;
    static bool _vbwWindow;
    static bool _vbwDriver;
    static int _vjwSecs;
    static bool _vtvOn;
    static bool _vomOn;
    static bool _vstOn;

    static void Vb11Cfg(H hud)
    {
        int now = H.VtTick();
        if (_vb11Read && now - _vb11At < 2000 && now - _vb11At >= 0) return;
        _viBeta11Done = true;
        _vb11At = now;
        _vbwWindow = true;
        _vbwDriver = true;
        _vjwSecs = 80;
        _vtvOn = true;
        _vomOn = true;
        _vstOn = true;
        if (hud == null) return;
        _vb11Read = true;
        try
        {
            ScriptSettings s = hud.Settings;
            _vbwWindow = s.GetValue("BreakIn", "OpenWindowUnlocks", true);
            _vbwDriver = s.GetValue("BreakIn", "DriverDoorOnly", true);
            _vjwSecs = s.GetValue("Heists", "JewelPoliceSeconds", 80);
            _vtvOn = s.GetValue("Traffic", "VarietyLeavesYourCars", true);
            _vomOn = s.GetValue("Masks", "OneAtATime", true);
            _vstOn = s.GetValue("Robbery", "ShopStaffNotice", true);
        }
        catch { }
        if (_vjwSecs < 10) _vjwSecs = 10;
        if (_vjwSecs > 900) _vjwSecs = 900;
    }

    // ---------------------------------------------------------------- 1. a window that is out

    // 0 the driver's front door, 1 the passenger's, -1 neither there: the nearer one, as NearestDoorPositionCore
    static int VbwSide(Vehicle car, Vector3 from)
    {
        int side = -1;
        float best = float.MaxValue;
        for (int i = 0; i < 2; i++)
        {
            EntityBone b = car.Bones[H.DoorBones[i]];
            if (b == null || !b.IsValid) continue;
            float d = Vector3.DistanceSquared(from, b.Position);
            if (d < best)
            {
                best = d;
                side = i;
            }
        }
        return side;
    }

    static bool VbwWindowOut(H self, Ped player, Vehicle car)
    {
        if (player == null || !player.Exists() || car == null || !car.Exists()) return false;
        if (!car.Model.IsCar || self.IsLotVehicle(car)) return false;
        VehicleLockStatus l = car.LockStatus;
        if (l != VehicleLockStatus.CannotEnter && l != VehicleLockStatus.PlayerCannotEnter
            && l != VehicleLockStatus.CanBeBrokenInto && l != VehicleLockStatus.CanBeBrokenIntoPersist) return false;
        int side = VbwSide(car, player.Position);
        if (side < 0) return false;
        EntityBone w = car.Bones[H.WindowBones[side]];
        if (w == null || !w.IsValid) return false;
        return !Function.Call<bool>(Hash.IS_VEHICLE_WINDOW_INTACT, car.Handle, side);   // window 0 front left, 1 front right
    }

    // AlreadyOpenedCore as it was
    public static bool ViCore__AlreadyOpenedCore(H self, Ped player, Vehicle car) { return false; }

    public static bool GTA6Hud__AlreadyOpenedCore(H self, Ped player, Vehicle car)
    {
        if (ViCore__AlreadyOpenedCore(self, player, car)) return true;
        try
        {
            Vb11Cfg(self);
            return _vbwWindow && VbwWindowOut(self, player, car);
        }
        catch { return false; }
    }

    // ---------------------------------------------------------------- 2. the driver's door only

    static bool _vbwPass;        // true only inside UpdateVehicleEntryCore's own body, at the passenger's door
    static bool _vbwPassWas;
    static int _vbwPassAt;

    static bool VbwPassengerDoor(H self, Ped player)
    {
        Vb11Cfg(self);
        if (!_vbwDriver || player == null || !player.Exists()) return false;
        if (self._entryVehicle != null || self._smashVehicle != null || H.ViCloneBusy()) return false;
        int now = H.VtTick();
        if (now - _vbwPassAt < 100 && now - _vbwPassAt >= 0) return _vbwPassWas;
        _vbwPassAt = now;
        _vbwPassWas = false;
        Vector3 door;
        Vehicle car = H.VehicleByDoor(player, 2.2f, out door);
        if (car == null || !car.Exists()) return false;
        EntityBone d = car.Bones[H.DoorBones[0]];
        EntityBone p = car.Bones[H.DoorBones[1]];
        if (d == null || !d.IsValid || p == null || !p.IsValid) return false;
        Vector3 at = player.Position;
        _vbwPassWas = Vector3.DistanceSquared(at, p.Position) < Vector3.DistanceSquared(at, d.Position);
        return _vbwPassWas;
    }

    // UpdateVehicleEntryCore as it was
    public static bool ViCore__UpdateVehicleEntryCore(H self, Ped player) { return false; }

    public static bool GTA6Hud__UpdateVehicleEntryCore(H self, Ped player)
    {
        bool pass = false;
        try { pass = VbwPassengerDoor(self, player); }
        catch { pass = false; }
        if (!pass) return ViCore__UpdateVehicleEntryCore(self, player);
        _vbwPass = true;
        try { return ViCore__UpdateVehicleEntryCore(self, player); }
        finally { _vbwPass = false; }
    }

    public static bool ViCore__ViCloneHasSlimJim(H hud) { return false; }

    public static bool GTA6Hud__ViCloneHasSlimJim(H hud)
    {
        if (_vbwPass) return false;
        return ViCore__ViCloneHasSlimJim(hud);
    }

    public static bool ViCore__ViCloneStart(H hud, Ped player, Vehicle car) { return false; }

    public static bool GTA6Hud__ViCloneStart(H hud, Ped player, Vehicle car)
    {
        if (_vbwPass) return false;
        return ViCore__ViCloneStart(hud, player, car);
    }

    public static void ViCore__DrawEntryChoiceCoreCore(H self, Vehicle car, float offset, string text, string iconFile, string glyph, string key, bool enabled) { }

    public static void GTA6Hud__DrawEntryChoiceCoreCore(H self, Vehicle car, float offset, string text, string iconFile, string glyph, string key, bool enabled)
    {
        if (_vbwPass && (iconFile == "clone_key.png" || iconFile == "slim_jim.png")) return;
        ViCore__DrawEntryChoiceCoreCore(self, car, offset, text, iconFile, glyph, key, enabled);
    }

    // ---------------------------------------------------------------- 3. the jewel store's police timer

    public static void ViCore__RaiseAlarm(H self, H.RobJob j, bool loud, string why) { }

    public static void GTA6Hud__RaiseAlarm(H self, H.RobJob j, bool loud, string why)
    {
        bool mine = false;
        int before = 0;
        try
        {
            Vb11Cfg(self);
            mine = j != null && j.Kind == "jewel" && _vjwSecs != 55 && !(j.AlarmOff && !loud);
            if (mine) before = j.DispatchAt;
        }
        catch { mine = false; }
        ViCore__RaiseAlarm(self, j, loud, why);
        if (!mine) return;
        try
        {
            int secs = _vjwSecs;
            if (loud) secs = (int)((float)secs * 0.7f);
            int at = Game.GameTime + secs * 1000;
            j.DispatchAt = (before == 0 || at < before) ? at : before;
        }
        catch { }
    }

    // ---------------------------------------------------------------- 4. traffic variety and your own cars

    static List<int> _vtvSat;      // cars the player sat in since the game loaded
    static int _vtvZero;
    static int _vtvOne;
    static int _vtvTwo;

    static void VtvNoteSeat(Ped player)
    {
        Vehicle cur = player.CurrentVehicle;
        if (cur == null || !cur.Exists()) return;
        int h = cur.Handle;
        if (_vtvSat == null) _vtvSat = new List<int>();
        if (_vtvSat.Contains(h)) return;
        if (_vtvSat.Count >= 64)
        {
            for (int i = _vtvSat.Count - 1; i >= 0; i--)
            {
                if (!Function.Call<bool>(Hash.DOES_ENTITY_EXIST, _vtvSat[i])) _vtvSat.RemoveAt(i);
            }
            if (_vtvSat.Count >= 64) _vtvSat.RemoveAt(0);
        }
        _vtvSat.Add(h);
    }

    static bool VtvModded(int car)
    {
        for (int i = 0; i < 50; i++)
        {
            if (Function.Call<int>(Hash.GET_VEHICLE_MOD, car, i) != -1) return true;
        }
        if (Function.Call<bool>(Hash.IS_TOGGLE_MOD_ON, car, 18) || Function.Call<bool>(Hash.IS_TOGGLE_MOD_ON, car, 20) || Function.Call<bool>(Hash.IS_TOGGLE_MOD_ON, car, 22)) return true;
        if (Function.Call<bool>(Hash.GET_IS_VEHICLE_PRIMARY_COLOUR_CUSTOM, car) || Function.Call<bool>(Hash.GET_IS_VEHICLE_SECONDARY_COLOUR_CUSTOM, car)) return true;
        for (int i = 0; i < 4; i++)
        {
            if (Function.Call<bool>(Hash.GET_VEHICLE_NEON_ENABLED, car, i)) return true;
        }
        return false;
    }

    // the player, a story character, Lucia / Jason, someone in the player's group, a companion, a ped a script owns
    static bool VtvFriend(int ped, Ped player)
    {
        if (ped == 0 || !Function.Call<bool>(Hash.DOES_ENTITY_EXIST, ped)) return false;
        if (ped == player.Handle) return true;
        Ped p = Entity.FromHandle(ped) as Ped;
        if (p == null || !p.Exists()) return false;
        if (_vtvZero == 0)
        {
            _vtvZero = Game.GenerateHash("player_zero");
            _vtvOne = Game.GenerateHash("player_one");
            _vtvTwo = Game.GenerateHash("player_two");
        }
        int model = p.Model.Hash;
        if (model == _vtvZero || model == _vtvOne || model == _vtvTwo) return true;
        if (H.ViIsLuciaOrJason(p)) return true;
        if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, ped)) return true;
        if (Function.Call<bool>(Hash.IS_PED_GROUP_MEMBER, ped, Function.Call<int>(Hash.GET_PLAYER_GROUP, Game.Player.Handle))) return true;
        return Function.Call<int>(Hash.GET_RELATIONSHIP_BETWEEN_PEDS, ped, player.Handle) == 0;
    }

    static bool VtvPeople(int car, Ped player)
    {
        int seats = Function.Call<int>(Hash.GET_VEHICLE_MAX_NUMBER_OF_PASSENGERS, car);
        if (seats > 15) seats = 15;
        for (int s = -1; s < seats; s++)
        {
            if (VtvFriend(Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, car, s), player)) return true;
        }
        return VtvFriend(Function.Call<int>(Hash.GET_LAST_PED_IN_VEHICLE_SEAT, car, -1), player);
    }

    static bool VtvLeave(H self, Vehicle v, Ped player)
    {
        if (v == null || !v.Exists() || player == null || !player.Exists()) return false;
        Vb11Cfg(self);
        if (!_vtvOn) return false;
        VtvNoteSeat(player);
        int h = v.Handle;
        if (self._dressed.Contains(h)) return false;   // met before: DressVehicle does nothing more with it
        if (_vtvSat != null && _vtvSat.Contains(h)) return true;
        Vehicle last = player.LastVehicle;
        if (last != null && last.Exists() && last.Handle == h) return true;
        if (Function.Call<int>(Hash.GET_PLAYERS_LAST_VEHICLE) == h) return true;
        if (ViCore__AlreadyOpenedCore(self, player, v) || H.ViCfIsOurs(self, v) || self.IsLotVehicle(v)) return true;
        if (Function.Call<int>(Hash.GET_BLIP_FROM_ENTITY, h) != 0) return true;
        if (VtvModded(h)) return true;
        return VtvPeople(h, player);
    }

    // DressVehicle as it was
    public static void ViCore__DressVehicle(H self, Vehicle v, Ped player) { }

    public static void GTA6Hud__DressVehicle(H self, Vehicle v, Ped player)
    {
        bool leave = false;
        try { leave = VtvLeave(self, v, player); }
        catch { leave = false; }
        if (leave)
        {
            self._dressed.Add(v.Handle);   // as DressVehicle's own skips: never dressed later either
            return;
        }
        ViCore__DressVehicle(self, v, player);
    }

    // ---------------------------------------------------------------- 5. one mask at a time

    static int _vomAt;
    static int _vomModel;
    static int[] _vomNow;       // kind * 100 + slot of each mask worn (kind 0 component, 1 prop)
    static int[] _vomWas;
    static int _vomWasN;
    static int _vomFreeM;
    static int _vomFreeF;

    static int VomAdd(int[] keys, int n, int key)
    {
        for (int i = 0; i < n; i++)
        {
            if (keys[i] == key) return n;
        }
        if (n < keys.Length) keys[n++] = key;
        return n;
    }

    // the masks ViMaskFind knows, all of them
    static int VomWorn(Ped p, int[] keys)
    {
        int n = 0;
        int handle = p.Handle;
        int model = p.Model.Hash;
        if (_vomFreeM == 0)
        {
            _vomFreeM = Game.GenerateHash("mp_m_freemode_01");
            _vomFreeF = Game.GenerateHash("mp_f_freemode_01");
        }
        if (model == _vomFreeM || model == _vomFreeF)
        {
            if (Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, handle, 1) > 0) n = VomAdd(keys, n, 1);
        }
        else
        {
            if (H.ViStoryMask9(model, Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, handle, 9))) n = VomAdd(keys, n, 9);
            int prop = Function.Call<int>(Hash.GET_PED_PROP_INDEX, handle, 0);
            if (prop >= 0 && H.ViMaskProp(model, prop)) n = VomAdd(keys, n, 100);
        }
        List<int> extra = H._viExtraMasks;
        if (extra != null)
        {
            for (int i = 0; i + 4 < extra.Count; i += 5)
            {
                if (extra[i] != model) continue;
                int kind = extra[i + 1];
                int slot = extra[i + 2];
                int d = (kind == 0) ? Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, handle, slot) : Function.Call<int>(Hash.GET_PED_PROP_INDEX, handle, slot);
                if (d < 0 || d != extra[i + 3]) continue;
                int t = (kind == 0) ? Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, handle, slot) : Function.Call<int>(Hash.GET_PED_PROP_TEXTURE_INDEX, handle, slot);
                if (extra[i + 4] >= 0 && t != extra[i + 4]) continue;
                n = VomAdd(keys, n, ((kind == 0) ? 0 : 100) + slot);
            }
        }
        return n;
    }

    static void VomTick(H self, Ped player)
    {
        int now = H.VtTick();
        if (now - _vomAt < 250 && now - _vomAt >= 0) return;
        _vomAt = now;
        Vb11Cfg(self);
        if (!_vomOn || player == null || !player.Exists() || player.IsDead) return;
        if (Game.IsMissionActive || self.MissionNeedsVanillaShops() || self._wPhase != 0 || !Game.Player.CanControlCharacter) return;
        if (Function.Call<bool>(Hash.IS_CUTSCENE_PLAYING) || Function.Call<bool>(Hash.IS_PLAYER_SWITCH_IN_PROGRESS)) return;
        if (_vomNow == null)
        {
            _vomNow = new int[8];
            _vomWas = new int[8];
        }
        int model = player.Model.Hash;
        if (model != _vomModel)
        {
            _vomModel = model;
            _vomWasN = 0;
        }
        int n = VomWorn(player, _vomNow);
        int keep = (n > 0) ? _vomNow[0] : -1;
        if (n > 1)
        {
            // the one that wasn't there at the last look is the one just put on
            int fresh = 0;
            int freshKey = -1;
            for (int i = 0; i < n; i++)
            {
                bool was = false;
                for (int k = 0; k < _vomWasN; k++)
                {
                    if (_vomWas[k] == _vomNow[i]) { was = true; break; }
                }
                if (!was)
                {
                    fresh++;
                    freshKey = _vomNow[i];
                }
            }
            if (fresh == 1) keep = freshKey;
            int handle = player.Handle;
            for (int i = 0; i < n; i++)
            {
                int key = _vomNow[i];
                if (key == keep) continue;
                if (key >= 100) Function.Call(Hash.CLEAR_PED_PROP, handle, key - 100);
                else Function.Call(Hash.SET_PED_COMPONENT_VARIATION, handle, key, 0, 0, 0);
                H.ViLog("masks: one at a time, off " + ((key >= 100) ? ("prop " + (key - 100)) : ("component " + key)) + ", kept " + ((keep >= 100) ? ("prop " + (keep - 100)) : ("component " + keep)));
            }
            _vomWas[0] = keep;
            _vomWasN = 1;
            return;
        }
        for (int i = 0; i < n; i++) _vomWas[i] = _vomNow[i];
        _vomWasN = n;
    }

    // EnforceWheelSlots as it was (the wheel's per-tick upkeep: the masks' look rides on it)
    public static void ViCore__EnforceWheelSlots(H self, Ped player) { }

    public static void GTA6Hud__EnforceWheelSlots(H self, Ped player)
    {
        try { VomTick(self, player); }
        catch { }
        ViCore__EnforceWheelSlots(self, player);
    }

    // ---------------------------------------------------------------- 6. shop staff see the till being emptied

    public static void ViCore__ClerkWitnessesTheft(H self, Ped player, int stars) { }

    public static void GTA6Hud__ClerkWitnessesTheft(H self, Ped player, int stars)
    {
        ViCore__ClerkWitnessesTheft(self, player, stars);
        try
        {
            Vb11Cfg(self);
            if (!_vstOn || player == null || !player.Exists()) return;
            Ped staff = H.ViNearestStaff(player, 12f);
            if (staff == null || !staff.Exists() || staff.IsDead || H.IsClerk(staff)) return;
            if (!Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY, staff, player, 17)) return;
            Game.Player.Wanted.SetWantedLevel(Math.Max(Game.Player.Wanted.WantedLevel, stars), false);
            Game.Player.Wanted.ApplyWantedLevelChangeNow(false);
            H.ViSayLine(staff, "GENERIC_SHOCKED_HIGH", "SPEECH_PARAMS_FORCE_SHOUTED");
        }
        catch { }
    }
}
