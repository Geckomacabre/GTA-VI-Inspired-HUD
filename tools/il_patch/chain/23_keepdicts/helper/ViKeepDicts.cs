

using System;
using System.IO;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViKeepDicts
{
    static bool _viKeepDictsDone;   // the patcher's marker
    static int _viNext;
    static bool _viSeenUi, _viSeenPause;
    static int _viCarryLogAt;
    static bool _viCarrying;

    public static void GTA6Hud__UpdateScreenBlur(H hud)
    {
        _viKeepDictsDone = true;
        int now = Environment.TickCount;
        if (now - _viNext >= 0)
        {
            _viNext = now + 1500;
            _viSeenUi = ViKeep("vihud_ui", _viSeenUi);
            _viSeenPause = ViKeep("vipause", _viSeenPause);
        }
        ViCore__UpdateScreenBlur(hud);
    }

    public static void ViCore__UpdateScreenBlur(H hud) { }

    // true once the dictionary has been seen loaded; asks for it again if it was and has gone
    static bool ViKeep(string dict, bool seen)
    {
        if (Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, dict)) return true;
        if (seen) Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, dict, false);
        return seen;
    }

    public static void GTA6Hud__UpdateCarryAnims(H hud, Ped player)
    {
        ViCore__UpdateCarryAnims(hud, player);
        try
        {
            Ped body = hud._bodyActor;
            if (body == null || !body.Exists()) { _viCarrying = false; return; }
            int now = Environment.TickCount;
            bool upside = body.UpVector.Z < -0.3f;
            bool ragdoll = body.IsRagdoll;
            if (!_viCarrying)
            {
                _viCarrying = true;
                ViCarryLog("carry starts: body ragdoll " + ragdoll + ", up.Z " + body.UpVector.Z.ToString("0.00") + ", attached " + body.IsAttachedTo(player));
                _viCarryLogAt = now + 3000;
            }
            else if ((upside || ragdoll) && now - _viCarryLogAt >= 0)
            {
                _viCarryLogAt = now + 3000;
                ViCarryLog("carry: body ragdoll " + ragdoll + ", up.Z " + body.UpVector.Z.ToString("0.00") + ", gait " + hud._carryGait);
            }
        }
        catch (Exception) { }
    }

    public static void ViCore__UpdateCarryAnims(H hud, Ped player) { }

    static void ViCarryLog(string s)
    {
        try { File.AppendAllText(Path.Combine(Path.GetDirectoryName(typeof(H).Assembly.Location), "GTA6Hud.carry.log"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + Environment.NewLine); }
        catch (Exception) { }
    }
}
