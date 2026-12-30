

using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViPoliceFix
{
    static bool _viPoliceFixDone;
    static int _vpfCfgAt;
    static bool _vpfCfgRead;
    static bool _vpfEvents;
    static bool _vpfPool;
    static bool _vpfTrunk;
    static bool _vpfTalk;
    static H.WorldEvent _vpfEvent;
    static int _vpfDown;
    static int _vpfNextAt;

    static void VpfCfg()
    {
        H hud = H._vwHud;
        int now = H.VtTick();
        if (_vpfCfgRead && now - _vpfCfgAt < 2000 && now - _vpfCfgAt >= 0) return;
        _viPoliceFixDone = true;
        _vpfCfgAt = now;
        _vpfEvents = _vpfPool = _vpfTrunk = _vpfTalk = true;
        if (hud == null) return;
        _vpfCfgRead = true;
        try
        {
            ScriptSettings s = hud.Settings;
            _vpfEvents = s.GetValue("World", "SafeEvents", true);
            _vpfPool = s.GetValue("Bodies", "OneBloodPool", true);
            _vpfTrunk = s.GetValue("Trunk", "PromptLikeHood", true);
            _vpfTalk = s.GetValue("Interact", "GameTalkPrompts", true);
        }
        catch { }
    }

    static bool VpfEvents() { VpfCfg(); return _vpfEvents; }

    // ---- the police brain: pilots and boat crews are left to the game
    static bool VpfLeaveAlone(Ped ped)
    {
        return VpfEvents() && (Function.Call<bool>(Hash.IS_PED_IN_FLYING_VEHICLE, ped) || Function.Call<bool>(Hash.IS_PED_IN_ANY_BOAT, ped));
    }

    public static bool PoliceBrain__Contains(GTA6Hud.PoliceBrain brain, Ped ped)
    {
        if (VpfLeaveAlone(ped)) return true;
        for (int i = 0; i < brain._cops.Count; i++)
            if (brain._cops[i].Ped.Handle == ped.Handle) return true;
        return false;
    }

    // ---- spawning
    static bool VpfTaken(Vector3 at, float radius)
    {
        return Function.Call<bool>(Hash.IS_ANY_VEHICLE_NEAR_POINT, at.X, at.Y, at.Z, radius);
    }

    // the road's own heading (and lane point) at a street point; heading < 0: no road there
    static float VpfRoad(ref Vector3 at)
    {
        using (OutputArgument o = new OutputArgument())
        using (OutputArgument h = new OutputArgument())
        {
            if (!Function.Call<bool>(Hash.GET_CLOSEST_VEHICLE_NODE_WITH_HEADING, at.X, at.Y, at.Z, o, h, 1, 3f, 0f)) return -1f;
            Vector3 node = o.GetResult<Vector3>();
            if (Vector3.Distance(node, at) < 10f) at = node;
            return h.GetResult<float>();
        }
    }

    public static bool PoliceHeat__SpawnPatrol(GTA6Hud.PoliceHeat heat, Ped player)
    {
        if (heat._patrolModel < 0) heat._patrolModel = heat._rng.Next(GTA6Hud.PoliceHeat.PatrolModels.Length);
        Model model = new Model(GTA6Hud.PoliceHeat.PatrolModels[heat._patrolModel]);
        Model cop = new Model("s_m_y_cop_01");
        bool carReady = GTA6Hud.PoliceHeat.Load(model);
        bool copReady = GTA6Hud.PoliceHeat.Load(cop);
        if (!carReady || !copReady) return false;
        Vector3 at = heat.FindSpawnPoint(player);
        float heading = (float)(heat._rng.NextDouble() * 360.0);
        if (at != Vector3.Zero && VpfEvents())
        {
            float road = VpfRoad(ref at);
            if (road >= 0f) heading = road;
            if (VpfTaken(at, 7f)) return false;   // looked for again in half a second
        }
        heat._patrolModel = -1;
        if (at == Vector3.Zero) return true;
        Vehicle car = World.CreateVehicle(model, at, heading);
        model.MarkAsNoLongerNeeded();
        if (car == null || !car.Exists())
        {
            cop.MarkAsNoLongerNeeded();
            return true;
        }
        GTA6Hud.PoliceHeat.Patrol patrol = new GTA6Hud.PoliceHeat.Patrol();
        patrol.Vehicle = car;
        car.IsPersistent = true;
        for (int i = 0; i < 2; i++)
        {
            Ped ped = car.CreatePedOnSeat(i == 0 ? VehicleSeat.Driver : VehicleSeat.Passenger, cop);
            if (ped == null || !ped.Exists()) continue;
            ped.IsPersistent = true;
            ped.Weapons.Give(WeaponHash.CombatPistol, 120, true, true);
            Function.Call(Hash.SET_PED_DROPS_WEAPONS_WHEN_DEAD, ped, true);
            patrol.Crew.Add(ped);
        }
        cop.MarkAsNoLongerNeeded();
        if (patrol.Crew.Count == 0)
        {
            car.Delete();
            return true;
        }
        Function.Call(Hash.TASK_VEHICLE_DRIVE_WANDER, patrol.Crew[0].Handle, car.Handle, GTA6Hud.Ref.HeatPatrolSpeed, 786603);
        heat._patrols.Add(patrol);
        return true;
    }

    public static Vehicle ViCore__SpawnCar(H hud, int model, Vector3 pos, float heading) { return null; }
    public static Vehicle GTA6Hud__SpawnCar(H hud, int model, Vector3 pos, float heading)
    {
        if (VpfEvents() && VpfTaken(pos, 4f)) return null;   // every caller takes null as "no car"
        return ViCore__SpawnCar(hud, model, pos, heading);
    }

    // ---- the street crime and the chase end
    static bool VpfPoliceEvent(H.WorldEvent e) { return e is H.ChaseEvent || e is H.StreetCrimeEvent; }

    static bool VpfCop(Ped p)
    {
        return p != null && p.Exists() && !p.IsDead && Function.Call<int>(Hash.GET_PED_TYPE, p) == 6;
    }

    public static void ViCore__UpdateWorldLife(H hud, Ped player) { }
    public static void GTA6Hud__UpdateWorldLife(H hud, Ped player)
    {
        try { if (hud._wlEvent != null && VpfEvents()) VpfArrest(hud); }
        catch { }
        ViCore__UpdateWorldLife(hud, player);
    }

    static void VpfArrest(H hud)
    {
        H.WorldEvent e = hud._wlEvent;
        if (e != _vpfEvent) { _vpfEvent = e; _vpfDown = 0; _vpfNextAt = 0; }
        int now = Game.GameTime;
        if (now < _vpfNextAt || !VpfPoliceEvent(e) || e.Peds.Count < 2) return;
        _vpfNextAt = now + 500;
        Ped perp = e.Peds[0];
        if (perp == null || !perp.Exists() || perp.IsPlayer) return;
        if (perp.IsDead)
        {
            if (e is H.StreetCrimeEvent) hud.EndWorldEvent();   // its cops went on fighting the body
            return;
        }
        Ped cop = null;
        for (int i = 1; i < e.Peds.Count; i++)
        {
            Ped p = e.Peds[i];
            if (VpfCop(p) && !p.IsInVehicle() && p.Position.DistanceTo(perp.Position) < 15f) { cop = p; break; }
        }
        if (cop == null || perp.IsInVehicle()) return;
        if (perp.IsRagdoll || Function.Call<bool>(Hash.IS_PED_BEING_STUNNED, perp, 0)) _vpfDown++;
        if (_vpfDown < 8) return;
        hud.EndWorldEvent();
        perp.Weapons.RemoveAll();
        Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, perp, true);
        Function.Call(Hash.SET_ENABLE_HANDCUFFS, perp, true);
        Function.Call(Hash.TASK_HANDS_UP, perp, 30000, cop, -1, false);
        H.VwLog(0, "event: the suspect was arrested");
    }

    public static void ViCore__EndWorldEvent(H hud) { }
    public static void GTA6Hud__EndWorldEvent(H hud)
    {
        H.WorldEvent e = hud._wlEvent;
        ViCore__EndWorldEvent(hud);
        try { if (e != null && VpfPoliceEvent(e) && VpfEvents()) VpfStandDown(e); }
        catch { }
    }

    static void VpfStandDown(H.WorldEvent e)
    {
        bool street = e is H.StreetCrimeEvent;
        int civ = Game.GenerateHash("CIVMALE");
        int driven = 0;
        for (int i = 0; i < e.Peds.Count; i++)
        {
            Ped p = e.Peds[i];
            if (p == null || !p.Exists() || p.IsDead || p.IsPlayer) continue;
            if (VpfCop(p))
            {
                if (Game.Player.Wanted.WantedLevel > 0) continue;   // after you now
                Vehicle car = p.CurrentVehicle;
                if (car != null && car.Exists())
                {
                    if (car.Driver != p) continue;
                    Function.Call(Hash.SET_VEHICLE_SIREN, car, false);
                    Function.Call(Hash.TASK_VEHICLE_DRIVE_WANDER, p, car, 15f, 786603);
                    continue;
                }
                Function.Call(Hash.CLEAR_PED_TASKS, p);
                Vehicle last = p.LastVehicle;
                if (last != null && last.Exists() && last.IsDriveable && p.Position.DistanceTo(last.Position) < 60f)
                {
                    Function.Call(Hash.SET_VEHICLE_SIREN, last, false);
                    Function.Call(Hash.TASK_ENTER_VEHICLE, p, last, 20000, driven == last.Handle ? 0 : -1, 1f, 1, 0);
                    driven = last.Handle;
                }
                continue;
            }
            if (i == 0) Function.Call(Hash.SET_PED_RELATIONSHIP_GROUP_HASH, p, civ);   // police hate the event's criminals
            if (street && !p.IsInVehicle()) Function.Call(Hash.CLEAR_PED_TASKS, p);     // the fight's order outlives the event too
        }
    }

    // ---- the ambient runner
    static bool VpfDryPlace(Vector3 near, out Vector3 at)
    {
        at = near;
        using (OutputArgument o = new OutputArgument())
        {
            // 1 pavement, 8 not water, 16 the game's own flag as before
            if (!Function.Call<bool>(Hash.GET_SAFE_COORD_FOR_PED, near.X, near.Y, near.Z, true, o, 1 | 8 | 16)) return false;
            at = o.GetResult<Vector3>();
        }
        using (OutputArgument w = new OutputArgument())
        {
            if (Function.Call<bool>(Hash.GET_WATER_HEIGHT_NO_WAVES, at.X, at.Y, at.Z + 1f, w) && w.GetResult<float>() > at.Z) return false;
        }
        return true;
    }

    public static void ViCore__StartRunner(H hud, Ped player) { }
    public static void GTA6Hud__StartRunner(H hud, Ped player)
    {
        if (!VpfEvents()) { ViCore__StartRunner(hud, player); return; }
        Ped[] near = World.GetNearbyPeds(player, 45f);
        for (int i = 0; i < near.Length; i++)
        {
            Ped ped = near[i];
            if (!hud.Free(ped, player) || ped.IsInVehicle() || ped.Position.DistanceTo(player.Position) < 6f) continue;
            float a = (float)(hud._wl.NextDouble() * Math.PI * 2.0);
            Vector3 to = ped.Position + new Vector3((float)Math.Cos(a), (float)Math.Sin(a), 0f) * (40f + (float)hud._wl.Next(40));
            Vector3 at;
            if (!VpfDryPlace(to, out at)) return;
            H.AmbientAct act = new H.AmbientAct();
            act.Kind = "runner";
            hud.Claim(act, ped);
            H.VwRunTo(Hash.TASK_GO_STRAIGHT_TO_COORD, ped, at.X, at.Y, at.Z, hud._wl.Next(3) == 0 ? 3f : 2f, -1, 0f, 0f);
            ped.KeepTaskWhenMarkedAsNoLongerNeeded = true;
            hud._amActs.Add(act);
            return;
        }
    }

    // ---- a carried body's blood pools
    static void VpfNoPool(Ped body)
    {
        VpfCfg();
        if (_vpfPool && body != null && body.Exists()) Function.Call(Hash.SET_PED_CONFIG_FLAG, body, 153, true);
    }

    public static void ViCore__BeginBodyAction(H hud, Ped body, bool carry) { }
    public static void GTA6Hud__BeginBodyAction(H hud, Ped body, bool carry)
    {
        ViCore__BeginBodyAction(hud, body, carry);
        VpfNoPool(hud._bodyTarget);
    }

    public static bool ViCore__CreateBodyActor(H hud) { return false; }
    public static bool GTA6Hud__CreateBodyActor(H hud)
    {
        bool made = ViCore__CreateBodyActor(hud);
        VpfNoPool(hud._bodyActor);
        return made;
    }

    // ---- prompts
    // UpdateTrunk's LookingAtPart goes here (patcher Redirect)
    static bool VpfTrunkLook(H hud, Ped player, Vector3 boot, float range)
    {
        if (hud.LookingAtPart(player, boot, range)) return true;
        VpfCfg();
        return _vpfTrunk && Vector3.Distance(player.Position, boot) <= 1.9f && H.Focused(boot);
    }

    public static void ViCore__SuppressVanillaTalkCore(H hud, Ped player) { }
    public static void GTA6Hud__SuppressVanillaTalkCore(H hud, Ped player)
    {
        VpfCfg();
        if (_vpfTalk && hud._help != null && hud._help.Active && !string.IsNullOrEmpty(hud._help.Text)
            && hud._help.Text.IndexOf("talk", StringComparison.OrdinalIgnoreCase) >= 0) return;
        ViCore__SuppressVanillaTalkCore(hud, player);
    }
}
