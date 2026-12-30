// GTA6Hud chain step 89 (2026-12-04, on step 88): a leak in the character switches.
//
// Cause (read from the step 88 decompile; not seen in game): LeaveInWorld, which leaves the character you switched away
// from standing in the world (GTA6Hud's Lucia switch, and ViSwitch's Jason and stand-in switches through reflection),
// makes that ped a mission entity and nothing ever gives it back to the game. Every switch can leave one more ped the
// game will never clean up, for the rest of the session.
//
// Fix: LeaveInWorld does what it did and also notes the ped. Once a second (from UpdateLuciaMode, every tick) a noted
// ped is given back to the game (events unblocked, then marked no longer needed) when:
//  - it was left at least 90 s ago (ViSwitch promises "where you left him" for a minute);
//  - and it is more than 150 m from the player, or more than 40 m away and off screen (never while you can see it
//    near you).
// Never released: the player, Lucia's own ped (_luciaPed, the one GTA6Hud reuses for her) and her host (_hostPed).
// A dead one goes by the same distance rule, without the 90 s. Peds the game has already removed are just forgotten.
// [Swap] ReleaseLeftPeds = True; False = kept for good, as before.
using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViLeftPeds
{
    public static bool _viLeftPedsDone;
    public static int[] _vlpH;
    public static int[] _vlpAt;
    public static int _vlpN;
    public static int _vlpTickAt;
    public static bool _vlpCfgRead;
    public static int _vlpCfgAt;
    public static bool _vlpOn;

    // ---------------------------------------------------------------- note every ped left in the world
    public static void ViCore__LeaveInWorld(Ped p) { }
    public static void GTA6Hud__LeaveInWorld(Ped p)
    {
        ViCore__LeaveInWorld(p);
        try
        {
            if (p != null && p.Exists()) VlpNote(p.Handle);
        }
        catch { }
    }

    static void VlpNote(int handle)
    {
        if (_vlpH == null)
        {
            _vlpH = new int[64];
            _vlpAt = new int[64];
            _vlpN = 0;
        }
        int now = H.VtTick();
        for (int i = 0; i < _vlpN; i++)
        {
            if (_vlpH[i] == handle)
            {
                _vlpAt[i] = now;
                return;
            }
        }
        if (_vlpN == _vlpH.Length)
        {
            // 64 left peds: the oldest goes back to the game now
            VlpRelease(_vlpH[0]);
            VlpRemove(0);
        }
        _vlpH[_vlpN] = handle;
        _vlpAt[_vlpN] = now;
        _vlpN++;
    }

    static void VlpRemove(int i)
    {
        for (int k = i + 1; k < _vlpN; k++)
        {
            _vlpH[k - 1] = _vlpH[k];
            _vlpAt[k - 1] = _vlpAt[k];
        }
        _vlpN--;
    }

    // ---------------------------------------------------------------- give them back once far or off screen
    public static void ViCore__UpdateLuciaMode(H h, Ped player) { }
    public static void GTA6Hud__UpdateLuciaMode(H h, Ped player)
    {
        ViCore__UpdateLuciaMode(h, player);
        try { VlpTick(h); } catch { }
    }

    static void VlpTick(H h)
    {
        if (_vlpN == 0) return;
        int now = H.VtTick();
        if (now - _vlpTickAt < 1000 && now - _vlpTickAt >= 0) return;
        _vlpTickAt = now;
        if (!_vlpCfgRead || now - _vlpCfgAt >= 5000 || now - _vlpCfgAt < 0)
        {
            _vlpCfgRead = true;
            _vlpCfgAt = now;
            _vlpOn = true;
            try { _vlpOn = h.Settings.GetValue("Swap", "ReleaseLeftPeds", true); } catch { }
        }
        if (!_vlpOn) return;
        if (Function.Call<bool>(Hash.IS_PLAYER_SWITCH_IN_PROGRESS)) return;
        Ped me = Game.Player.Character;
        if (me == null || !me.Exists()) return;
        Vector3 at = me.Position;
        int lucia = 0, host = 0;
        try { if (h._luciaPed != null && h._luciaPed.Exists()) lucia = h._luciaPed.Handle; } catch { }
        try { if (h._hostPed != null && h._hostPed.Exists()) host = h._hostPed.Handle; } catch { }
        for (int i = _vlpN - 1; i >= 0; i--)
        {
            int hd = _vlpH[i];
            if (!Function.Call<bool>(Hash.DOES_ENTITY_EXIST, hd))
            {
                VlpRemove(i);
                continue;
            }
            if (hd == me.Handle)
            {
                // you're this ped again: noted again when you switch away
                VlpRemove(i);
                continue;
            }
            if (hd == lucia || hd == host) continue;
            Ped p = Entity.FromHandle(hd) as Ped;
            if (p == null)
            {
                VlpRemove(i);
                continue;
            }
            bool dead = p.IsDead;
            int age = now - _vlpAt[i];
            if (!dead && age < 90000 && age >= 0) continue;
            float d = p.Position.DistanceTo(at);
            if (d > 150f || (d > 40f && !p.IsOnScreen))
            {
                VlpRelease(hd);
                VlpRemove(i);
            }
        }
    }

    static void VlpRelease(int hd)
    {
        try
        {
            if (!Function.Call<bool>(Hash.DOES_ENTITY_EXIST, hd)) return;
            Ped p = Entity.FromHandle(hd) as Ped;
            if (p == null) return;
            Ped me = Game.Player.Character;
            if (me != null && me.Handle == hd) return;
            H h = H._vwHud;
            if (h != null)
            {
                if (h._luciaPed != null && h._luciaPed.Handle == hd) return;
                if (h._hostPed != null && h._hostPed.Handle == hd) return;
            }
            Function.Call(Hash.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS, p, false);
            Function.Call(Hash.SET_PED_KEEP_TASK, p, false);
            p.MarkAsNoLongerNeeded();
        }
        catch { }
    }
}
