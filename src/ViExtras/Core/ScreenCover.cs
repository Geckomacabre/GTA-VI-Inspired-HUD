using System;
using System.Reflection;
using GTA;
using GTA.Native;

namespace ViExtras
{

    public static class ScreenCover
    {
        private static int _frame = -1;
        private static string _why;
        private static int _internet, _camera;
        private static bool _hashed;

        /// <summary>
        /// Something covers the screen this frame, or the phone is held up big (PhoneStage). The phone isn't in Why():
        /// ViMinimap asks that, and the minimap stays up with the phone, as in GTA VI.
        /// </summary>
        public static bool Covered => PhoneStage.Up || Why() != null;

        public static string Why()
        {
            int frame = Game.FrameCount;
            if (frame == _frame) return _why;
            _frame = frame;
            try { _why = Now(); }
            catch { _why = null; }
            return _why;
        }

        private static string Now()
        {
            if (HudBridge.Paused) return "a pause menu";
            if (HudBridge.Busy) return "a cutscene, character switch or black screen";
            if (Function.Call<bool>(Hash.GET_IS_LOADING_SCREEN_ACTIVE)) return "a loading screen";
            if (Function.Call<bool>(Hash.IS_WARNING_MESSAGE_ACTIVE)) return "a warning message";
            // a mission loads its cutscene with IS_CUTSCENE_ACTIVE up while you still play: only with the control gone
            if (Function.Call<bool>(Hash.IS_CUTSCENE_ACTIVE) && !Function.Call<bool>(Hash.IS_PLAYER_CONTROL_ON, Game.Player.Handle))
                return "a cutscene";
            if (HudBridge.HudMenuOpen) return "a GTA6Hud shop, camera or menu";
            if (CrashCam.IsPlaying) return "the crash cam";
            if (Binoculars.IsActive) return "the binoculars";
            if (HudBridge.Gta6HudPanelsHeld) return "a cutaway";
            // the phone's full-screen apps: their scripts run only while they're open
            if (!_hashed)
            {
                _hashed = true;
                _internet = Game.GenerateHash("appinternet");
                _camera = Game.GenerateHash("appcamera");
            }
            if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, _internet) > 0) return "the phone's internet browser";
            if (Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, _camera) > 0) return "the phone's camera";
            if (Function.Call<bool>(Hash.IS_HUD_HIDDEN)) return "the game hides its HUD";
            // only the gameplay and cinematic cameras have a HUD, and the scripted ones that stand in for the gameplay one
            if (!Function.Call<bool>(Hash.IS_GAMEPLAY_CAM_RENDERING) && !Function.Call<bool>(Hash.IS_CINEMATIC_CAM_RENDERING))
            {
                int cam = Function.Call<int>(Hash.GET_RENDERING_CAM);
                if (cam == -1 || !PlayCamera(cam)) return "a scripted camera";
            }
            return null;
        }

        private static FieldInfo _shoulderCam, _focusCam;
        private static bool _camsLooked;

        /// <summary>
        /// A scripted camera that is still the player's view: CameraWeight's dip (driving over a bump), GTA6Hud's
        /// over-the-other-shoulder camera (DriveShoulderCam, _shoulderCam) or its look at someone on foot (_focusCamera).
        /// </summary>
        private static bool PlayCamera(int cam)
        {
            if (WeightedCam.Owns(new Camera(cam))) return true;
            object hud = HudBridge.Gta6Hud();
            if (hud == null) return false;
            if (!_camsLooked)
            {
                _camsLooked = true;
                const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                _shoulderCam = hud.GetType().GetField("_shoulderCam", Own);
                _focusCam = hud.GetType().GetField("_focusCamera", Own);
            }
            return Is(_shoulderCam, hud, cam) || Is(_focusCam, hud, cam);
        }

        private static bool Is(FieldInfo f, object hud, int cam)
        {
            try { return f != null && f.GetValue(hud) is Camera c && c.Handle == cam; }
            catch { return false; }
        }
    }
}
