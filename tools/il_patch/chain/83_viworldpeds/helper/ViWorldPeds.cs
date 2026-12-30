

using System;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViWorldPeds
{
    public static bool _viWorldPedsDone;
    public static bool _vwCfgRead;
    public static int _vwCfgAt;
    public static bool _vwOn;
    public static H _vwHud;
    public static int _vwLogs;
    public static int _vwLastSkip;

    static void VwCfg(H hud)
    {
        int now = H.VtTick();
        if (_vwCfgRead && now - _vwCfgAt < 2000 && now - _vwCfgAt >= 0) return;
        _vwCfgRead = true;
        _vwCfgAt = now;
        _vwOn = true;
        try { _vwOn = hud.Settings.GetValue("World", "SafePeds", true); } catch { }
    }

    static bool VwSafe() => _vwOn || !_vwCfgRead;

    static void VwLog(int handle, string s)
    {
        if (handle != 0 && handle == _vwLastSkip) return;
        _vwLastSkip = handle;
        if (_vwHud == null || _vwLogs >= 60) return;
        _vwLogs++;
        _vwHud.WorldLog(s);
    }

    static bool VwMission(Entity e) => e != null && Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, e);

    // ---- the settings, every tick (UpdateRoadRage runs every tick) ----
    public static void ViCore__UpdateRoadRage(H h, Ped player) { }
    public static void GTA6Hud__UpdateRoadRage(H h, Ped player)
    {
        _vwHud = h;
        VwCfg(h);
        ViCore__UpdateRoadRage(h, player);
    }

    // ---- releases: keep-task and event blocking off first ----
    public static void VwRelease(Entity e)
    {
        if (VwSafe() && e is Ped p && p.Exists() && !p.IsDead && !p.IsPlayer)
        {
            Function.Call(Hash.SET_PED_KEEP_TASK, p, false);
            Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, p, false);
        }
        e.MarkAsNoLongerNeeded();
    }

    // ---- the runner: on the navmesh ----
    public static void VwRunTo(Hash h, InputArgument a0, InputArgument a1, InputArgument a2, InputArgument a3,
        InputArgument a4, InputArgument a5, InputArgument a6, InputArgument a7)
    {
        if (VwSafe() && h == Hash.TASK_GO_STRAIGHT_TO_COORD)
        {
            // ped, x, y, z, move blend ratio, time, stop range 1 m, flags 0, no final heading
            Function.Call(Hash.TASK_FOLLOW_NAV_MESH_TO_COORD, a0, a1, a2, a3, a4, a5, 1f, 0, 40000f);
            return;
        }
        Function.Call(h, a0, a1, a2, a3, a4, a5, a6, a7);
    }

    // ---- carjacking: only a free driver ----
    public static Ped VwFreeDriver(Vehicle v)
    {
        Ped d = v.Driver;
        if (!VwSafe() || d == null || !d.Exists()) return d;
        if (VwMission(d) || VwMission(v) || d.IsPlayer || v.ClassType == VehicleClass.Emergency
            || Function.Call<int>(Hash.GET_PED_RELATIONSHIP_GROUP_HASH, d) == Game.GenerateHash("COP"))
        {
            VwLog(v.Handle, "carjacking: skipped a car another script owns (or a cop / emergency car)");
            return null;
        }
        return d;
    }

    // ---- Cripple: not another script's ped ----
    public static bool GTA6Hud__ViCrippleSkip(Ped ped)
    {
        if (ped == null) return false;
        if (!VwSafe()) return H.ViOthers(ped.Handle);
        if (!VwMission(ped)) return false;
        VwLog(ped.Handle, "cripple: skipped a ped another script owns");
        return true;
    }

    // ---- the retired patrol: no deleting bodies, peds in view, or what another script took ----
    public static void VwRetireDelete(PoolObject o)
    {
        if (VwSafe() && o is Entity e && e.Exists())
        {
            if (e is Ped p && (p.IsDead || VwMission(p) || (!p.IsInVehicle() && p.IsOnScreen)))
            {
                VwLog(p.Handle, "police: a retired patrol's " + (p.IsDead ? "body" : "officer") + " left to the game, not deleted");
                return;
            }
            if (e is Vehicle && VwMission(e))
            {
                VwLog(e.Handle, "police: a retired patrol car another script took, not deleted");
                return;
            }
        }
        o.Delete();
    }
}
