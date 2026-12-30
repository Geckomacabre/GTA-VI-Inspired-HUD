// Stub of ViMinimap's MiniMap class: the minimap hides whenever something covers the screen (3.0, on 04f70f9e).
//
// The minimap (its own window over the game, or ViMinimap.asi's drawing in the game) showed over the phone's internet
// browser, and other full-screen views: HideReason only knew the pause menu, cutscenes, the character switch, loading
// and fades (and those 12 frames late). Now OnTick asks ViExtras' ScreenCover.Why first, every tick before it
// publishes the frame: the same answer, worked out once a frame, that the compass strip and the rest of ViExtras' HUD
// use, so they can't disagree. Covered, the map hides at once, GPS route or not (HideReason's "VIHud menu" answer, the
// one a route doesn't keep the map up through); the log says what covers it. Without ViExtras (looked for again every
// 5 s) it asks the game itself: the phone's browser and camera, and the game hiding its HUD.
//
// Added: ViHideReason (OnTick's call to HideReason now goes here), ViCoverWhy, ViRunning, _viCoverFn, _viCoverLookAt,
// _viCoverLast, _viCoverLogs, _viInternet, _viCamera. Plain code only: no lambdas, LINQ, string switches, field
// initializers or static constructor.
using System;
using System.Reflection;
using GTA;
using GTA.Native;

public class MiniMap : Script
{
    // ---- existing in ViMinimap.dll ----
    private string HideReason(Ped player) { return null; }
    internal static void Log(string msg) { }

    // ---- NEW ----
    private static Func<string> _viCoverFn;
    private static int _viCoverLookAt;
    private static string _viCoverLast;
    private static int _viCoverLogs;
    private static int _viInternet, _viCamera;

    private string ViHideReason(Ped player)
    {
        string why = ViCoverWhy();
        if (why != null)
        {
            if (why != _viCoverLast && _viCoverLogs < 80)
            {
                _viCoverLogs++;
                Log("hidden: the screen is covered (" + why + ")");
            }
            _viCoverLast = why;
            return "VIHud menu";
        }
        _viCoverLast = null;
        return HideReason(player);
    }

    // ViExtras.ScreenCover.Why, bound once; the game's own answer without it
    internal static string ViCoverWhy()
    {
        if (_viCoverFn == null && Environment.TickCount - _viCoverLookAt >= 0)
        {
            _viCoverLookAt = Environment.TickCount + 5000;
            try
            {
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length && _viCoverFn == null; i++)
                {
                    if (all[i].GetName().Name != "ViExtras") continue;
                    Type t = all[i].GetType("ViExtras.ScreenCover", false);
                    MethodInfo m = t != null ? t.GetMethod("Why", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null) : null;
                    if (m != null && m.ReturnType == typeof(string))
                    {
                        _viCoverFn = (Func<string>)Delegate.CreateDelegate(typeof(Func<string>), m);
                        Log("hides with ViExtras' ScreenCover");
                    }
                }
            }
            catch (Exception e) { Log("ScreenCover: " + e.Message); }
        }
        if (_viCoverFn != null)
        {
            try { return _viCoverFn(); }
            catch (Exception e) { _viCoverFn = null; Log("ScreenCover: " + e.Message); }
        }
        if (_viInternet == 0)
        {
            _viInternet = Game.GenerateHash("appinternet");
            _viCamera = Game.GenerateHash("appcamera");
        }
        if (ViRunning(_viInternet)) return "the phone's internet browser";
        if (ViRunning(_viCamera)) return "the phone's camera";
        if (Function.Call<bool>(Hash.IS_HUD_HIDDEN)) return "the game hides its HUD";
        return null;
    }

    internal static bool ViRunning(int hash)
    {
        return Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, hash) > 0;
    }
}
