

using System;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViSayLines
{
    static bool _viSayLinesDone;

    // the lines of one kind, in the order tried (no field initializers: the patcher can't carry a static constructor)
    static string[] ViSayKind(string context)
    {
        string[] insults = { "GENERIC_INSULT_HIGH", "GENERIC_INSULT_MED", "GENERIC_CURSE_HIGH", "GENERIC_FUCK_YOU", "GENERIC_CURSE_MED" };
        if (Array.IndexOf(insults, context) >= 0) return insults;
        string[] hellos = { "GENERIC_HI", "GENERIC_HOWS_IT_GOING", "GENERIC_HI_FEMALE", "GENERIC_HI_MALE" };
        if (Array.IndexOf(hellos, context) >= 0) return hellos;
        return null;
    }

    public static void ViSayLine(Ped ped, string context, string speechParams)
    {
        _viSayLinesDone = true;
        string say = context;
        try
        {
            if (ped != null && ped.Exists() && context != null && ViSayOn() && !ViSayHas(ped, context))
            {
                string[] kind = ViSayKind(context);
                if (kind != null)
                    foreach (string c in kind)
                        if (c != context && ViSayHas(ped, c)) { say = c; break; }
            }
        }
        catch { say = context; }
        GTA6Hud.Subtitles.Say(ped, say, speechParams);
    }

    static bool ViSayHas(Ped ped, string context) => Function.Call<bool>(Hash.DOES_CONTEXT_EXIST_FOR_THIS_PED, ped, context, false);

    static bool ViSayOn()
    {
        try
        {
            H h = H._vwHud;
            return h == null || h.Settings.GetValue("Interactions", "SayLinesTheyHave", true);
        }
        catch { return true; }
    }
}
