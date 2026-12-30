

using System;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViNoAmmo
{
    public static bool _viNoAmmoDone;

    static ScriptSettings _naFrom;
    static bool _naRead, _naOn;
    static uint _naLastHash;
    static int _naLastAt;

    static void NaCfg()
    {
        ScriptSettings s = null;
        try { if (H._viTgHud != null) s = H._viTgHud.Settings; } catch { }
        if (_naRead && s == _naFrom) return;
        _naRead = true;
        _naFrom = s;
        bool v = true;
        try { if (s != null) v = s.GetValue("Wheel", "NoAmmoNote", true); } catch { }
        _naOn = v;
    }

    // owned, a weapon that uses ammo (a clip), and none left
    static bool NaEmpty(Ped p, uint hash)
    {
        if (p == null || !p.Exists() || hash == 0 || hash == (uint)WeaponHash.Unarmed) return false;
        if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, p, hash, false)) return false;
        if (Function.Call<int>(Hash.GET_WEAPON_CLIP_SIZE, hash) <= 0) return false;
        return Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, p, hash) <= 0;
    }

    // ---- the gun store's EQUIP ----
    public static void ViCore__GsBuyOrEquip(H hud, Ped p, H.GsGun g) { }
    public static void GTA6Hud__GsBuyOrEquip(H hud, Ped p, H.GsGun g)
    {
        try
        {
            NaCfg();
            if (_naOn && g != null && NaEmpty(p, (uint)g.Hash))
            {
                hud.GsToastSet("No ammo: buy ammo");
                return;
            }
        }
        catch { }
        ViCore__GsBuyOrEquip(hud, p, g);
    }

    // ---- every GTA6Hud equip (the wheel's tiles, quick draw) ----
    public static void ViCore__RequestEquip(H hud, Ped player, WeaponHash target) { }
    public static void GTA6Hud__RequestEquip(H hud, Ped player, WeaponHash target)
    {
        try
        {
            NaCfg();
            if (_naOn && player != null && player == Game.Player.Character && NaEmpty(player, (uint)target))
            {
                int now = Game.GameTime;
                if ((uint)target != _naLastHash || unchecked(now - _naLastAt) > 3000 || now < _naLastAt)
                {
                    _naLastHash = (uint)target;
                    _naLastAt = now;
                    H.Notify(H.WeaponDisplayName(target) + ": no ammo");
                }
            }
        }
        catch { }
        ViCore__RequestEquip(hud, player, target);
    }
}
