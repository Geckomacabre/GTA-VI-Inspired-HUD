

using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViCover
{
    public static bool _viCoverDone;      // the patcher's marker
    public static int _viCoverFrame;      // frame + 1 (0 = never: no field initializers)
    public static bool _viCoverOn;
    public static int _viCoverInternet, _viCoverCamera;

    // once a frame: the phone's browser or camera, a warning, the loading screen
    public static bool ViCovered()
    {
        int f = Game.FrameCount + 1;
        if (f == _viCoverFrame) return _viCoverOn;
        _viCoverFrame = f;
        _viCoverDone = true;
        if (_viCoverInternet == 0)
        {
            _viCoverInternet = Game.GenerateHash("appinternet");
            _viCoverCamera = Game.GenerateHash("appcamera");
        }
        _viCoverOn = Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, _viCoverInternet) > 0
            || Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, _viCoverCamera) > 0
            || Function.Call<bool>(Hash.IS_WARNING_MESSAGE_ACTIVE)
            || Function.Call<bool>(Hash.GET_IS_LOADING_SCREEN_ACTIVE);
        return _viCoverOn;
    }

    public static void ViCore__DrawTopLeftBarsCore(H hud, Ped player) { }
    public static void GTA6Hud__DrawTopLeftBarsCore(H hud, Ped player) { if (!ViCovered()) ViCore__DrawTopLeftBarsCore(hud, player); }

    public static void ViCore__DrawTopRightCluster(H hud, Ped player) { }
    public static void GTA6Hud__DrawTopRightCluster(H hud, Ped player) { if (!ViCovered()) ViCore__DrawTopRightCluster(hud, player); }

    public static void ViCore__DrawVehicleCardCore(H hud, Ped player) { }
    public static void GTA6Hud__DrawVehicleCardCore(H hud, Ped player) { if (!ViCovered()) ViCore__DrawVehicleCardCore(hud, player); }

    public static void ViCore__DrawLocationPlate(H hud, Ped player) { }
    public static void GTA6Hud__DrawLocationPlate(H hud, Ped player) { if (!ViCovered()) ViCore__DrawLocationPlate(hud, player); }

    public static void ViCore__DrawPoliceArrows(H hud, Ped player) { }
    public static void GTA6Hud__DrawPoliceArrows(H hud, Ped player) { if (!ViCovered()) ViCore__DrawPoliceArrows(hud, player); }

    public static void ViCore__DrawPassiveInteractionDots(H hud, Ped player) { }
    public static void GTA6Hud__DrawPassiveInteractionDots(H hud, Ped player) { if (!ViCovered()) ViCore__DrawPassiveInteractionDots(hud, player); }

    public static void ViCore__DrawFootWaypointCore(H hud, Ped player) { }
    public static void GTA6Hud__DrawFootWaypointCore(H hud, Ped player) { if (!ViCovered()) ViCore__DrawFootWaypointCore(hud, player); }

    public static void ViCore__DrawLowVitalsGlow(H hud, Ped player) { }
    public static void GTA6Hud__DrawLowVitalsGlow(H hud, Ped player) { if (!ViCovered()) ViCore__DrawLowVitalsGlow(hud, player); }

    public static void ViCore__DrawCrimeReported(H hud) { }
    public static void GTA6Hud__DrawCrimeReported(H hud) { if (!ViCovered()) ViCore__DrawCrimeReported(hud); }

    public static void ViCore__DrawOverpowerNotice(H hud) { }
    public static void GTA6Hud__DrawOverpowerNotice(H hud) { if (!ViCovered()) ViCore__DrawOverpowerNotice(hud); }

    public static void ViCore__DrawInventoryNotices(H hud) { }
    public static void GTA6Hud__DrawInventoryNotices(H hud) { if (!ViCovered()) ViCore__DrawInventoryNotices(hud); }

    public static void ViCore__DrawObjective(H hud) { }
    public static void GTA6Hud__DrawObjective(H hud) { if (!ViCovered()) ViCore__DrawObjective(hud); }

    public static void ViCore__DrawPoliceSearchTip(H hud) { }
    public static void GTA6Hud__DrawPoliceSearchTip(H hud) { if (!ViCovered()) ViCore__DrawPoliceSearchTip(hud); }
}
