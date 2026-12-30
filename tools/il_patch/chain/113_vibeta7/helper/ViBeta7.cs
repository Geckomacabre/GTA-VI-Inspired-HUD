

using System;
using System.Collections.Generic;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViBeta7
{
    public static bool _viBeta7Done;
    public static int _vb7CfgAt;
    public static bool _vb7CfgRead, _vb7OneGun, _vb7Help, _vb7Keep;
    public static uint _vb7Last;
    public static int _vb7Model, _vb7At;

    static void Vb7Cfg()
    {
        int now = H.VtTick();
        if (_vb7CfgRead && now - _vb7CfgAt < 2000 && now - _vb7CfgAt >= 0) return;
        _vb7CfgRead = true;
        _vb7CfgAt = now;
        _vb7OneGun = _vb7Help = _vb7Keep = true;
        try
        {
            H hud = H._viTgHud;
            if (hud == null || hud.Settings == null) return;
            _vb7OneGun = hud.Settings.GetValue("World", "OneGunPerBody", true);
            _vb7Help = hud.Settings.GetValue("Interactions", "HelpBeforeThrow", true);
            _vb7Keep = hud.Settings.GetValue("Wheel", "KeepChosen", true);
        }
        catch { }
    }

    // ---------------------------------------------------------------- one gun per body

    public static bool ViCore__SpawnWeaponPickup(H hud, WeaponHash hash, int ammo, Vector3 pos) { return false; }
    public static bool GTA6Hud__SpawnWeaponPickup(H hud, WeaponHash hash, int ammo, Vector3 pos)
    {
        bool made = ViCore__SpawnWeaponPickup(hud, hash, ammo, pos);
        if (!made) return false;
        try { Vb7Disarm(pos); }
        catch { }
        return true;
    }

    // the dead ped the pickup came from: the callers put it 0.3 / 0.35 m over the body (the model's load may take some
    // frames meanwhile, so the body can have slid a little)
    static void Vb7Disarm(Vector3 pos)
    {
        Vb7Cfg();
        if (!_vb7OneGun) return;
        Ped[] near = World.GetNearbyPeds(pos, 2f);
        Ped body = null;
        float best = 1.2f;
        for (int i = 0; i < near.Length; i++)
        {
            Ped p = near[i];
            if (p == null || !p.Exists() || !p.IsDead || p.IsPlayer || !p.IsHuman) continue;
            float d = Vector3.Distance(p.Position, pos);
            if (d >= best) continue;
            best = d;
            body = p;
        }
        if (body == null) return;
        int held = Function.Call<int>(Hash.GET_CURRENT_PED_WEAPON_ENTITY_INDEX, body.Handle, 0);
        Function.Call(Hash.REMOVE_ALL_PED_WEAPONS, body.Handle, true);
        // a dead ped's weapon object may outlive the weapon
        if (held != 0 && Function.Call<bool>(Hash.DOES_ENTITY_EXIST, held)) Function.Call(Hash.SET_ENTITY_VISIBLE, held, false, false);
    }

    // ---------------------------------------------------------------- THROW stands aside for a help text

    public static bool ViCore__UpdateMeleeThrowInputCore(H hud, Ped player) { return false; }
    public static bool GTA6Hud__UpdateMeleeThrowInputCore(H hud, Ped player)
    {
        if (!hud._throwPending)
        {
            Vb7Cfg();
            if (_vb7Help && Function.Call<bool>(Hash.IS_HELP_MESSAGE_BEING_DISPLAYED)) return false;
        }
        return ViCore__UpdateMeleeThrowInputCore(hud, player);
    }

    // ---------------------------------------------------------------- the wheel keeps the chosen gun

    public static void ViCore__SuppressFightStance(H hud, Ped player) { }
    public static void GTA6Hud__SuppressFightStance(H hud, Ped player)
    {
        try { Vb7Held(player); }
        catch { }
        ViCore__SuppressFightStance(hud, player);
    }

    // the last gun held by this character (read four times a second)
    static void Vb7Held(Ped player)
    {
        int now = H.VtTick();
        if (now - _vb7At < 250 && now - _vb7At >= 0) return;
        _vb7At = now;
        if (player == null || !player.Exists() || player.IsDead) return;
        int model = player.Model.Hash;
        if (model != _vb7Model)
        {
            _vb7Model = model;
            _vb7Last = 0;
        }
        uint w = Function.Call<uint>(Hash.GET_SELECTED_PED_WEAPON, player.Handle);
        if (w != 0 && w != (uint)WeaponHash.Unarmed) _vb7Last = w;
    }

    public static void ViCore__ViShowCurrent(Ped player, List<Weapon>[] kinds) { }
    public static void GTA6Hud__ViShowCurrent(Ped player, List<Weapon>[] kinds)
    {
        ViCore__ViShowCurrent(player, kinds);
        try
        {
            Vb7Cfg();
            if (!_vb7Keep || _vb7Last == 0 || H._viPick == null || player.Model.Hash != _vb7Model) return;
            Weapon current = player.Weapons.Current;
            if (current != null && current.Hash != WeaponHash.Unarmed) return;
            for (int k = 0; k < kinds.Length; k++)
                for (int i = 0; i < kinds[k].Count; i++)
                {
                    if ((uint)kinds[k][i].Hash != _vb7Last) continue;
                    int ring = H.ViFirstRing(k);
                    int other = H.ViPartner(ring);
                    if (H._viPick[ring] != i && (other < 0 || H._viPick[other] != i)) H._viPick[ring] = i;
                    return;
                }
        }
        catch { }
    }

    // ---------------------------------------------------------------- the characters' own cars

    public static bool ViCore__ViCfIsOurs(H hud, Vehicle car) { return false; }
    public static bool GTA6Hud__ViCfIsOurs(H hud, Vehicle car)
    {
        if (ViCore__ViCfIsOurs(hud, car)) return true;
        try
        {
            if (car == null || !car.Exists()) return false;
            string plate = car.Mods.LicensePlate;
            if (plate == null) return false;
            plate = plate.Trim().ToUpperInvariant();
            return plate == "5MDS003" || plate == "FC1988" || plate == "FC88" || plate == "BETTY 32";
        }
        catch { return false; }
    }
}
