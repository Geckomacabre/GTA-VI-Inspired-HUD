

using System;
using System.Collections.Generic;
using GTA;
using GTA.Native;
using GTA.UI;

namespace GTA6Hud
{
    internal static class Ref
    {
        public static bool PauseMenuEnabled;
    }

    public class GTA6Hud : Script
    {
        // ---- existing in GTA6Hud.dll ----
        private struct PmAtlas
        {
        }

        private int _pmState;
        private Dictionary<string, PmAtlas> _pmAtlas;

        private void LoadPauseAtlas() { }
        private void ShutdownPauseMenu() { }
        private void PauseLog(string line) { }
        private static bool ViHoldOff() { return false; }
        private static string ViScreen() { return null; }
        private static void ViReplayLog(GTA6Hud hud, string line) { }

        // ---- NEW ----
        private static bool _viPmNoArt;     // vipause didn't load: the VI pause menu is off and GTA's is used
        private static int _viPmAskedAt;    // asked for vipause since (plain gameplay only), 0 = not waiting
        private static int _viPmOpenAt;     // the VI menu open without vipause since, 0 = not open
        private static bool _viPmTold;      // the feed line went out (once a session)

        private bool PmTxdReady()
        {
            if ((_pmState == 1 || _pmState == 2) && ViHoldOff())
            {
                ViReplayLog(this, "the screen became GTA's (" + ViScreen() + ") with the VI pause menu open: it closed and let go of the pause");
                ShutdownPauseMenu();
            }
            if (_pmAtlas == null)
            {
                LoadPauseAtlas();
            }
            if (Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vipause"))
            {
                _viPmAskedAt = 0;
                _viPmOpenAt = 0;
                if (_viPmNoArt)
                {
                    _viPmNoArt = false;
                    Ref.PauseMenuEnabled = true;
                    PauseLog("vipause loaded after all: the VI pause menu is back");
                }
                return true;
            }
            Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, "vipause", false);
            if (_viPmNoArt)
            {
                Ref.PauseMenuEnabled = false;   // F10 reads the ini again: keep GTA's menu while vipause is missing
                return false;
            }
            int now = Environment.TickCount;
            if (now == 0)
            {
                now = 1;
            }
            bool open = _pmState == 1 || _pmState == 2;
            if (open)
            {
                if (_viPmOpenAt == 0)
                {
                    _viPmOpenAt = now;
                }
            }
            else
            {
                _viPmOpenAt = 0;
            }
            if (ViHoldOff())
            {
                _viPmAskedAt = 0;   // loading, fading or a warning: streaming may be busy, start counting again after
            }
            else if (_viPmAskedAt == 0)
            {
                _viPmAskedAt = now;
            }
            if ((open && now - _viPmOpenAt > 1500) || (_viPmAskedAt != 0 && now - _viPmAskedAt > 30000))
            {
                ViPmGiveUp(open);
            }
            return false;
        }

        private void ViPmGiveUp(bool open)
        {
            _viPmAskedAt = 0;
            _viPmOpenAt = 0;
            if (!Ref.PauseMenuEnabled)
            {
                return;   // the player has the VI pause menu off: GTA's is in use already
            }
            _viPmNoArt = true;
            Ref.PauseMenuEnabled = false;
            PauseLog("vipause (the pause menu's art, in the vihudfonts pack) didn't load, so GTA's own pause menu is used this session. Check dlcpacks:/vihudfonts/ is in dlclist.xml (with NaturalVision Enhanced, onigiri's).");
            if (open)
            {
                ShutdownPauseMenu();
                Function.Call(Hash.ACTIVATE_FRONTEND_MENU, -718747678, true, -1);   // FE_MENU_VERSION_SP_PAUSE
            }
            if (!_viPmTold)
            {
                _viPmTold = true;
                Notification.Show("GTA VI HUD: the pause menu's art (the vihudfonts pack) isn't loaded, so GTA's own pause menu is used. See the install guide's troubleshooting.");
            }
        }
    }
}
