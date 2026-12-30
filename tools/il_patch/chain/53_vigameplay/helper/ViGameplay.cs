// GTA6Hud chain step 53 (2026-12-03, on 4ef9b780 = step 52): the gameplay switches ("off" = GTA V's own behaviour, and
// what the feature left behind is undone once) and the "mix" fixes (systems whose Enabled=False left part running).
// Keys ([Gameplay] unless stated, all default True = as before):
//   PoliceLoadouts   cops near you get pistols and keep their guns on death (PoliceLoadouts.Update; off: Release())
//   BlockTalkButton  GTA V's talk button (control 46) blocked on foot (SuppressVanillaTalk)
//   LockedCarBreakIn the CLONE KEY / SLIM JIM / SMASH choice at locked cars, and the guard that stops GTA V's own way in
//   Robbery          gun hold-ups: muggings, store clerks, tills
//   CarjackStruggle  carjack victims may struggle and fight back
//   BodyLoot         looting bodies
//   CrashShake       the extra camera jolt on car impacts and bike falls
//   [Fence] SiteBlips the fence sites' map blips (the fence itself: [Fence] Enabled)
//   [Lucia] AutoEnable Lucia switched on when her model is installed (False: [Lucia] Enabled decides)
// Mix fixes, no new key: [Weather] Enabled off puts GTA V's weather, clouds and wind back and no longer clears the
// timecycle; [Interactions] AmbientMelee off stops the armed-ped tracker; [Search] Enabled off stops the star bleed;
// [WeaponsOnBack] Enabled off stops the one-hand aim and the off-hand long gun; [FuelStation] Enabled off stops the burn;
// [Cripple] Enabled off releases crippled peds; GTA V's special-ability bar is back whenever the VI bars are off.
using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;
using R = GTA6Hud.Ref;

public static class ViGameplay
{
    public static bool _viGameplayDone;
    public static bool _viGpPoliceOff, _viGpTalkOff, _viGpBreakInOff, _viGpRobOff, _viGpCarjackOff, _viGpLootOff, _viGpShakeOff,
        _viGpSiteBlipsOff, _viGpLuciaManual;
    // "undone once" flags: set when the off state's cleanup ran, cleared when the feature runs again
    public static bool _viGpPoliceDone, _viGpBreakInDone, _viGpRobDone, _viGpCarjackDone, _viGpWeatherRan, _viGpMeleeDone,
        _viGpSearchDone, _viGpOneHandDone, _viGpCrippleDone;

    static bool On(ScriptSettings s, string sec, string key) => H.ViK(s, sec, key, true);

    public static void ViCore__ViRefLoad(ScriptSettings s) { }
    public static void GTA6Hud__ViRefLoad(ScriptSettings s)
    {
        ViCore__ViRefLoad(s);
        _viGpPoliceOff = !On(s, "Gameplay", "PoliceLoadouts");
        _viGpTalkOff = !On(s, "Gameplay", "BlockTalkButton");
        _viGpBreakInOff = !On(s, "Gameplay", "LockedCarBreakIn");
        _viGpRobOff = !On(s, "Gameplay", "Robbery");
        _viGpCarjackOff = !On(s, "Gameplay", "CarjackStruggle");
        _viGpLootOff = !On(s, "Gameplay", "BodyLoot");
        _viGpShakeOff = !On(s, "Gameplay", "CrashShake");
        _viGpSiteBlipsOff = !On(s, "Fence", "SiteBlips");
        _viGpLuciaManual = !On(s, "Lucia", "AutoEnable");
    }

    // ---- call redirects (the patcher points one call at each) ----

    // TickCore: _policeLoadouts.Update(...)
    public static void ViGpPolice(GTA6Hud.PoliceLoadouts self, Ped player, float dt, Func<WeaponHash, int, Vector3, bool> drop)
    {
        if (!_viGpPoliceOff) { _viGpPoliceDone = false; self.Update(player, dt, drop); return; }
        if (!_viGpPoliceDone) { _viGpPoliceDone = true; self.Release(); }
    }

    // TickCore: _fuel.Update(...): the burn only with the fuel stations on
    public static void ViGpFuel(GTA6Hud.Fuel self, Ped player, float dt)
    {
        if (R.FuelStationEnabled) self.Update(player, dt);
    }

    // TickCore: SET_ALLOW_ABILITY_BAR / SET_ABILITY_BAR_VISIBILITY(false) every tick: GTA V's bar back with the VI bars off
    public static void ViGpAbility(Hash h, InputArgument a)
    {
        H hud = H._viTgHud;
        Function.Call(h, hud != null && !hud._barsOn);
    }

    // UpdateKillCamera: the two JOLT_SHAKE calls
    public static void ViGpShake(Hash h, InputArgument a, InputArgument b)
    {
        if (!_viGpShakeOff) Function.Call(h, a, b);
    }

    // UpdateMeleeWorld: the 120 m scan for armed peds (the tracker)
    public static Ped[] ViGpMeleePeds(Vector3 pos, float radius, Model[] models)
    {
        if (R.AmbientMeleeEnabled) { _viGpMeleeDone = false; return World.GetNearbyPeds(pos, radius, models); }
        if (!_viGpMeleeDone && H._viTgHud != null) { _viGpMeleeDone = true; H._viTgHud.ReleaseMeleeCarriers(); }
        return new Ped[0];
    }

    // UpdateFence: ViPlBlipsOn()
    public static void ViGpSiteBlips()
    {
        if (_viGpSiteBlipsOff) H.ViPlBlipsOff();
        else H.ViPlBlipsOn();
    }

    // ---- wrapped methods ----

    public static void ViCore__SuppressVanillaTalk(H hud, Ped player) { }
    public static void GTA6Hud__SuppressVanillaTalk(H hud, Ped player)
    {
        if (!_viGpTalkOff) ViCore__SuppressVanillaTalk(hud, player);
    }

    public static bool ViCore__UpdateVehicleEntry(H hud, Ped player) { return false; }
    public static bool GTA6Hud__UpdateVehicleEntry(H hud, Ped player)
    {
        if (!_viGpBreakInOff) { _viGpBreakInDone = false; return ViCore__UpdateVehicleEntry(hud, player); }
        if (!_viGpBreakInDone)
        {
            _viGpBreakInDone = true;
            try { hud.CancelVehicleEntry(); } catch { }
            try { H.ViSlimClose(); } catch { }
            try { H.ViCloneClose(player); } catch { }
            try { hud.SetDoorHold(player, null, false); } catch { }
            hud._smashVehicle = null;
        }
        return false;
    }

    public static void ViCore__PlayLockedDoorTry(H hud, Ped player) { }
    public static void GTA6Hud__PlayLockedDoorTry(H hud, Ped player)
    {
        if (!_viGpBreakInOff) ViCore__PlayLockedDoorTry(hud, player);
    }

    static void RobOff(H hud)
    {
        if (_viGpRobDone) return;
        _viGpRobDone = true;
        try { hud.StopRobbery(); } catch { }
        try { hud.StopHoldUp(false); } catch { }
        try { hud.StopTillRobbery(); } catch { }
        try { hud.ClearTillCash(true); } catch { }
    }

    public static bool ViCore__UpdateRobbery(H hud, Ped player) { return false; }
    public static bool GTA6Hud__UpdateRobbery(H hud, Ped player)
    {
        if (_viGpRobOff) { RobOff(hud); return false; }
        _viGpRobDone = false;
        return ViCore__UpdateRobbery(hud, player);
    }

    public static bool ViCore__UpdateStoreHoldUp(H hud, Ped player) { return false; }
    public static bool GTA6Hud__UpdateStoreHoldUp(H hud, Ped player)
    {
        if (_viGpRobOff) { RobOff(hud); return false; }
        return ViCore__UpdateStoreHoldUp(hud, player);
    }

    public static bool ViCore__UpdateTillRobbery(H hud, Ped player) { return false; }
    public static bool GTA6Hud__UpdateTillRobbery(H hud, Ped player)
    {
        if (_viGpRobOff) { RobOff(hud); return false; }
        return ViCore__UpdateTillRobbery(hud, player);
    }

    public static bool ViCore__UpdateCarjackStruggle(H hud, Ped player) { return false; }
    public static bool GTA6Hud__UpdateCarjackStruggle(H hud, Ped player)
    {
        if (!_viGpCarjackOff) { _viGpCarjackDone = false; return ViCore__UpdateCarjackStruggle(hud, player); }
        if (!_viGpCarjackDone) { _viGpCarjackDone = true; try { hud.StopStruggle(player, false); } catch { } }
        return false;
    }

    public static bool ViCore__BodyHasLoot(H hud, Ped ped) { return false; }
    public static bool GTA6Hud__BodyHasLoot(H hud, Ped ped)
    {
        if (_viGpLootOff) { hud._lootPed = null; return false; }
        return ViCore__BodyHasLoot(hud, ped);
    }

    // [Weather] Enabled off: no timecycle clear at all, and GTA V's weather, clouds and wind back once (only if the VI
    // weather ran this session)
    public static void ViCore__UpdateWeather(H hud) { }
    public static void GTA6Hud__UpdateWeather(H hud)
    {
        if (R.WeatherEnabled) { _viGpWeatherRan = true; ViCore__UpdateWeather(hud); return; }
        hud._gradeCleared = true;
        if (!_viGpWeatherRan) return;
        _viGpWeatherRan = false;
        Function.Call(Hash.CLEAR_WEATHER_TYPE_PERSIST);
        Function.Call(Hash.UNLOAD_ALL_CLOUD_HATS);
        Function.Call(Hash.SET_CLOUDS_ALPHA, 1f);
        Function.Call(Hash.SET_WIND_SPEED, -1f);
        Function.Call(Hash.SET_WIND_DIRECTION, -1f);
    }

    public static void ViCore__UpdateSearchArea(H hud, Ped player) { }
    public static void GTA6Hud__UpdateSearchArea(H hud, Ped player)
    {
        if (R.SearchEnabled) { _viGpSearchDone = false; ViCore__UpdateSearchArea(hud, player); return; }
        if (!_viGpSearchDone) { _viGpSearchDone = true; hud._starBleed = 0f; hud._searchFlashBlend = 0f; }
    }

    // [WeaponsOnBack] Enabled off: no one-hand aim (kept while carrying a body, which uses it) and no off-hand long gun
    public static void ViCore__UpdateOneHandAim(H hud, Ped player) { }
    public static void GTA6Hud__UpdateOneHandAim(H hud, Ped player)
    {
        if (R.WeaponsOnBackEnabled || hud.CarryingBody) { _viGpOneHandDone = false; ViCore__UpdateOneHandAim(hud, player); return; }
        if (!_viGpOneHandDone)
        {
            _viGpOneHandDone = true;
            try { hud.ReleaseOneHandAim(); } catch { }
            try { hud.ReleaseOffHandLong(); } catch { }
        }
    }

    public static bool ViCore__RequestEquipOffHand(H hud, Ped player, WeaponHash current, WeaponHash target, bool moving) { return false; }
    public static bool GTA6Hud__RequestEquipOffHand(H hud, Ped player, WeaponHash current, WeaponHash target, bool moving)
    {
        if (!R.WeaponsOnBackEnabled) return false;
        return ViCore__RequestEquipOffHand(hud, player, current, target, moving);
    }

    // [Cripple] Enabled off: crippled peds get up again (anim stopped, weapons back)
    public static void ViCore__UpdateCripple(H hud, Ped player) { }
    public static void GTA6Hud__UpdateCripple(H hud, Ped player)
    {
        if (R.CrippleEnabled) { _viGpCrippleDone = false; ViCore__UpdateCripple(hud, player); return; }
        if (_viGpCrippleDone) return;
        _viGpCrippleDone = true;
        // (a scan of the world's peds: the copier can't carry a loop over the dictionary's values)
        if (hud._crippled.Count > 0)
            foreach (Ped p in World.GetAllPeds())
            {
                try
                {
                    if (p == null || !p.Exists() || !hud._crippled.ContainsKey(p.Handle)) continue;
                    Function.Call(Hash.STOP_ANIM_TASK, p, "combat@damage@writhe", "writhe_loop", 1f);
                    Function.Call(Hash.SET_PED_CAN_SWITCH_WEAPON, p, true);
                }
                catch { }
            }
        try { hud.ReleaseCrippled(); } catch { }
    }

    // [Lucia] AutoEnable False: her model being installed no longer forces [Lucia] Enabled on
    public static void ViCore__ViLuciaAuto() { }
    public static void GTA6Hud__ViLuciaAuto()
    {
        if (!_viGpLuciaManual) { ViCore__ViLuciaAuto(); return; }
        bool was = R.LuciaEnabled;
        ViCore__ViLuciaAuto();
        R.LuciaEnabled = was;
    }
}
