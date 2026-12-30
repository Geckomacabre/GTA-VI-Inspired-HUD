

using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;
using R = GTA6Hud.Ref;

public static class ViIdent
{
    public static bool _viIdentDone;
    public static bool _viIdentified;
    public static float _viIdFill;
    public static float _viIdSecs;
    public static object _viIdFrom;
    public static int _viIdScanAt;
    public static int _viIdSeeing;

    static void VidSync(H hud)
    {
        ScriptSettings s = hud.Settings;
        if (s == null || ReferenceEquals(s, _viIdFrom)) return;
        _viIdFrom = s;
        float v = 5f;
        try { v = s.GetValue<float>("Wanted", "IdentifySeconds", 5f); } catch { }
        if (float.IsNaN(v) || v < 0f) v = 0f;
        if (v > 15f) v = 15f;
        _viIdSecs = v;
    }

    // cops with line of sight to the player (at most 3 counted), as PoliceCanSee picks them
    static int VidSeeing(Ped player)
    {
        int seen = 0, looked = 0;
        Ped[] near = World.GetNearbyPeds(player, 120f);
        for (int i = 0; i < near.Length; i++)
        {
            Ped p = near[i];
            if (p == null || !p.Exists() || p.IsDead) continue;
            int type = Function.Call<int>(Hash.GET_PED_TYPE, p);
            if (type != 6 && type != 27 && type != 29) continue;
            if (Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY, p, player, 17) && ++seen >= 3) break;
            if (++looked >= 20) break;
        }
        return seen;
    }

    public static void ViCore__UpdateStarState(H hud, Ped player) { }
    public static void GTA6Hud__UpdateStarState(H hud, Ped player)
    {
        try { VidMeter(hud, player); } catch { }
        ViCore__UpdateStarState(hud, player);
        if (!_viIdentified && H._viStarLook == 0 && hud._starState == H.StarState.White)
            hud._starState = H.StarState.Hollow;
    }

    static void VidMeter(H hud, Ped player)
    {
        VidSync(hud);
        if (Game.Player.Wanted.WantedLevel <= 0 || player == null || player.IsDead)
        {
            _viIdentified = false;
            _viIdFill = 0f;
            _viIdSeeing = 0;
            _viIdScanAt = 0;
            return;
        }
        int now = Game.GameTime;
        if (_viIdScanAt == 0 || now >= _viIdScanAt || _viIdScanAt - now > 1000)
        {
            _viIdScanAt = now + 300;
            _viIdSeeing = VidSeeing(player);
        }
        if (_viIdentified) return;
        GTA6Hud.PoliceMemory m = hud._police;
        if (m != null && R.PoliceMemoryEnabled && R.PoliceRememberFace && m.KnowsFace && !GTA6Hud.PoliceMemory.FaceHidden(player))
        {
            _viIdentified = true;
            _viIdFill = 1f;
            return;
        }
        if (_viIdSecs <= 0f)
        {
            if (_viIdSeeing > 0) { _viIdentified = true; _viIdFill = 1f; }
            return;
        }
        float dt = Game.LastFrameTime;
        if (dt < 0f) dt = 0f;
        if (dt > 0.25f) dt = 0.25f;
        if (_viIdSeeing > 0) _viIdFill += dt * (1f + 0.5f * (_viIdSeeing - 1)) / _viIdSecs;
        else _viIdFill -= dt * 0.5f / _viIdSecs;
        if (_viIdFill < 0f) _viIdFill = 0f;
        if (_viIdFill >= 1f)
        {
            _viIdFill = 1f;
            _viIdentified = true;
        }
    }

    // PoliceMemory.Update as before, but the face and the outfit are learnt only once identified
    public static void PoliceMemory__Update(GTA6Hud.PoliceMemory m, Ped player, Wanted wanted, float dt)
    {
        if (!R.PoliceMemoryEnabled)
        {
            m.Clear();
            return;
        }
        if (m._rewantedCooldown > 0f) m._rewantedCooldown -= dt;
        m.Spotted = GTA6Hud.PoliceMemory.AnyCopCanSee(player);
        Weapon current = player.Weapons.Current;
        if (m.Spotted && wanted.WantedLevel > 0 && current != null && current.Hash != WeaponHash.Unarmed)
        {
            m._weapons[m.WeaponKey(current.Hash)] = World.CurrentDate.AddDays(2.0);
            if (Environment.TickCount - m._saveAt >= 0)
            {
                m.SaveWeapons();
                m._saveAt = Environment.TickCount + 5000;
            }
        }
        int level = wanted.WantedLevel;
        if (level > m._peakWanted) m._peakWanted = level;
        m.LearnExtras(player, level);
        m.UpdateFighting(player, level, dt);
        if ((level > 0 || m.Recognises(player)) && (m.Spotted || (level > 0 && !GTA6Hud.WantedSafe.LostSight(wanted))))
        {
            bool known = _viIdentified || level <= 0;
            if (known && R.PoliceRememberFace && !GTA6Hud.PoliceMemory.FaceHidden(player)) m.KnowsFace = true;
            if (known && R.PoliceRememberOutfit) m.KnownOutfit = GTA6Hud.PoliceMemory.OutfitSignature(player);
            if (R.PoliceRememberVehicle && player.IsInVehicle())
            {
                Vehicle v = player.CurrentVehicle;
                if (v != null && v.Exists()) m.KnownPlate = v.Mods.LicensePlate;
            }
            m.ArmDeadline();
        }
        if (m._hasDeadline && m.HasAnything && World.CurrentDate >= m._forgetAt) m.Clear();
        if (level <= 0 && m.Spotted && m._rewantedCooldown <= 0f && m.Recognises(player))
            m._rewantedCooldown = R.PoliceRewantedCooldown;
    }
}
