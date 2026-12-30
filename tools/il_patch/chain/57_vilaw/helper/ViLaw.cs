

using System;
using System.Collections.Generic;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;
using R = GTA6Hud.Ref;

public static class ViLaw
{
    public static bool _viLawDone;

    // ---- police ----

    public static void GTA6Hud__SpawnWaitingPolice(H hud, Ped player)
    {
        Vector3 position = player.Position;
        OutputArgument node = new OutputArgument();
        OutputArgument heading = new OutputArgument();
        if (!Function.Call<bool>(Hash.GET_NTH_CLOSEST_VEHICLE_NODE_WITH_HEADING, position.X, position.Y, position.Z, 3, node, heading, new OutputArgument(), 1, 3f, 0f))
            return;
        Vector3 at = node.GetResult<Vector3>();
        if (Vector3.Distance(at, position) > 60f) return;
        Model car = new Model("police3");
        Model cop = new Model("s_m_y_cop_01");
        car.Request(2000);
        cop.Request(2000);
        Vehicle vehicle = World.CreateVehicle(car, at, heading.GetResult<float>());
        if (vehicle == null) return;
        vehicle.IsSirenActive = true;
        for (int i = 0; i < 2; i++)
        {
            Vector3 p = vehicle.GetOffsetPosition(new Vector3(i == 0 ? -1.6f : 1.6f, 0.5f, 0f));
            Ped ped = World.CreatePed(cop, p);
            if (ped == null) continue;
            ped.Weapons.Give(WeaponHash.Pistol, 120, true, true);
            Function.Call(Hash.SET_PED_AS_COP, ped, true);
            // no TASK_COMBAT_PED: GTA's police AI takes a wanted player on by itself and lets go at 0 stars
            ped.MarkAsNoLongerNeeded();
        }
        vehicle.MarkAsNoLongerNeeded();
        car.MarkAsNoLongerNeeded();
        cop.MarkAsNoLongerNeeded();
        Game.Player.Wanted.SetWantedLevel(Math.Max(Game.Player.Wanted.WantedLevel, 3), false);
        Game.Player.Wanted.ApplyWantedLevelChangeNow(false);
        H.ViSubtitle("The police were waiting for you", 3000);
    }

    public static void GTA6Hud__UpdateStandoff(H hud, Ped player, H.RobJob j)
    {
        if (j.Police.Count == 0) return;
        bool inside = j.Site != null && hud.InsideSite(player, j.Site);
        bool hit = false;
        for (int i = 0; i < j.Police.Count; i++)
        {
            Ped o = j.Police[i];
            if (o != null && o.Exists() && (o.IsDead || Function.Call<bool>(Hash.HAS_ENTITY_BEEN_DAMAGED_BY_ENTITY, o, player, true)))
            {
                hit = true;
                break;
            }
        }
        if (inside && !hit && Game.GameTime < j.BreachAt) return;
        VlFree(j.Police);
        j.Police.Clear();
        H.SetWanted(j.Stars);
        hud.RobLog("standoff over");
    }

    // cops held by a job: events unblocked, the aim / scripted task cleared, back to GTA
    static void VlFree(List<Ped> cops)
    {
        for (int i = 0; i < cops.Count; i++)
        {
            Ped p = cops[i];
            if (p == null || !p.Exists() || p.IsDead) continue;
            Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, p, false);
            Function.Call(Hash.CLEAR_PED_TASKS, p);
            p.MarkAsNoLongerNeeded();
        }
    }

    public static void ViCore__EndJob(H hud, bool success, string why) { }
    public static void GTA6Hud__EndJob(H hud, bool success, string why)
    {
        H.RobJob job = hud._job;
        ViCore__EndJob(hud, success, why);
        if (job == null || !job.Ended) return;
        try
        {
            VlFree(job.Police);
            job.Police.Clear();
        }
        catch { }
    }

    public static void ViCore__ReleaseJob(H hud) { }
    public static void GTA6Hud__ReleaseJob(H hud)
    {
        H.RobJob job = hud._job;
        if (job != null)
        {
            try { VlFree(job.Police); } catch { }
        }
        ViCore__ReleaseJob(hud);
    }

    // PoliceDetention.Update as before, but the taser is never fired at 0 stars: resisting in range raises a star
    public static void PoliceDetention__Update(GTA6Hud.PoliceDetention d, Ped player, GTA6Hud.PoliceMemory memory, float dt, Func<Ped, bool> ownsOfficer)
    {
        if (Game.IsMissionActive || player.IsDead || !R.PoliceMemoryEnabled || !memory.HasAnything || Game.Player.Wanted.WantedLevel > 0 || Game.Player.IgnoredByPolice)
        {
            d.Release();
            return;
        }
        if (d.Active && player.IsShooting)
        {
            d.Escalate();
            return;
        }
        if (d.Active)
        {
            d._unseen = memory.Spotted ? 0f : d._unseen + dt;
            d._resisting = player.Velocity.Length() > 3f ? d._resisting + dt : Math.Max(0f, d._resisting - dt);
            if (d._resisting > 12f)
            {
                d.Escalate();
                return;
            }
            if (d._unseen > 10f)
            {
                d.Release();
                return;
            }
        }
        d._scan -= dt;
        if (d._scan > 0f) return;
        d._scan = 1f;
        if (memory.Spotted && memory.Recognises(player))
        {
            Ped[] near = World.GetNearbyPeds(player.Position, 35f);
            for (int i = 0; i < near.Length; i++)
            {
                if (d._officers.Count >= 4) break;
                Ped ped = near[i];
                if (ped == null || !ped.Exists() || ped.IsDead || Function.Call<int>(Hash.GET_PED_TYPE, ped) != 6) continue;
                if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, ped) && !ownsOfficer(ped)) continue;
                if (d.Contains(ped) || !Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY, ped, player, 17)) continue;
                GTA6Hud.PoliceDetention.Officer o = new GTA6Hud.PoliceDetention.Officer();
                o.Ped = ped;
                o.Original = ped.Weapons.Current.Hash;
                o.HadTaser = ped.Weapons.HasWeapon(WeaponHash.StunGun);
                o.UsesTaser = d._officers.Count % 2 == 0;
                d._officers.Add(o);
                ped.Task.ClearAll();
                if (o.UsesTaser) ped.Weapons.Give(WeaponHash.StunGun, 10, true, true);
                else ped.Weapons.Select(WeaponHash.Unarmed);
                Function.Call(Hash.SET_PED_CAN_SWITCH_WEAPON, ped, false);
            }
        }
        for (int i = 0; i < d._officers.Count; i++)
        {
            GTA6Hud.PoliceDetention.Officer o = d._officers[i];
            Ped ped = o.Ped;
            if (!ped.Exists() || ped.IsDead) continue;
            float dist = Vector3.Distance(player.Position, ped.Position);
            if (ped.IsInVehicle())
            {
                Function.Call(Hash.TASK_LEAVE_VEHICLE, ped, ped.CurrentVehicle, 0);
                continue;
            }
            ped.Weapons.Select(o.UsesTaser ? WeaponHash.StunGun : WeaponHash.Unarmed);
            if (o.UsesTaser && d._resisting > 2f && dist < 10f && Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY, ped, player, 17))
            {
                // was TASK_SHOOT_AT_ENTITY with the stun gun at 0 stars: a star first, then GTA's police take over
                d.Escalate();
                return;
            }
            if (dist > 3f) Function.Call(Hash.TASK_GO_TO_ENTITY, ped, player, 1500, 2.5f, 1.5f, 0f, 0);
            else if (o.UsesTaser) Function.Call(Hash.TASK_AIM_GUN_AT_ENTITY, ped, player, 1500, false);
            else Function.Call(Hash.TASK_TURN_PED_TO_FACE_ENTITY, ped, player, 1000);
        }
    }

    // PoliceBrain.Restore as before, plus Tune undone (always-fight and alertness)
    public static void PoliceBrain__Restore(GTA6Hud.PoliceBrain b, GTA6Hud.PoliceBrain.Cop cop)
    {
        Ped ped = cop.Ped;
        if (ped == null || !ped.Exists() || ped.IsDead) return;
        b.Rearm(cop);
        GTA6Hud.PoliceBrain.Lock(ped, false);
        Function.Call(Hash.SET_PED_SHOOT_RATE, ped, 100);
        Function.Call(Hash.SET_PED_CAN_SWITCH_WEAPON, ped, true);
        if (cop.Role != GTA6Hud.PoliceBrain.Role.None || cop.InRole <= 0f)
            Function.Call(Hash.CLEAR_PED_TASKS, ped);
        if (cop.Tuned)
        {
            cop.Tuned = false;
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 46, false);
            Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 5, false);
            Function.Call(Hash.SET_PED_ALERTNESS, ped, 0);
        }
    }

    // ---- clothes shop ----

    // the shop prompts' Game.DisableControlThisFrame(Context), plus GTA's frontend group: context (51) opens
    // clothes_shop_sp's browse, accept (201) picks in its menu
    public static void ViShopCtx(Control c)
    {
        Game.DisableControlThisFrame(c);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 2, 51, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 2, 201, true);
    }

    public static bool ViCore__UpdateWardrobeCore(H hud, Ped player) { return false; }
    public static bool GTA6Hud__UpdateWardrobeCore(H hud, Ped player)
    {
        bool open = ViCore__UpdateWardrobeCore(hud, player);
        // open, or fading in / out (phases 1 and 3 return before the core's own DISABLE_ALL_CONTROL_ACTIONS(0))
        if (open || hud._wPhase != 0)
        {
            Function.Call(Hash.DISABLE_ALL_CONTROL_ACTIONS, 0);
            Function.Call(Hash.DISABLE_ALL_CONTROL_ACTIONS, 2);
        }
        return open;
    }
}
