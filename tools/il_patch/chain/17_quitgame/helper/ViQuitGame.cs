

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using GTA;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;

public static class ViQuitGame
{
    static bool _viQuitGameDone;   // the patcher's marker
    static bool _viQuitOpen;       // the question is up
    static int _viQuitSel;         // 0 Quit, 1 Cancel
    static Action _viQuitRun;      // the row's Run: ViQuitAsk

    const string QuitLabel = "QUIT GAME";
    const string QuitDesc = "Quit to the desktop. Unsaved progress will be lost.";
    const float BoxW = 560f, BoxH = 330f, RowH = 64f, RowPitch = 72f;

    // ---------------------------------------------------------------- the row
    public static List<H.PmRow> ViCore__BuildRows(H hud, int page) { return null; }

    public static List<H.PmRow> GTA6Hud__BuildRows(H hud, int page)
    {
        _viQuitGameDone = true;
        List<H.PmRow> rows = ViCore__BuildRows(hud, page);
        if (page == 4 && rows != null)
        {
            H.PmRow q = new H.PmRow();
            q.Label = QuitLabel;
            q.Desc = QuitDesc;
            q.Enabled = true;
            q.Run = ViQuitRun();
            rows.Add(q);
        }
        return rows;
    }

    static Action ViQuitRun()
    {
        if (_viQuitRun == null)
        {
            MethodInfo mi = typeof(H).GetMethod("ViQuitAsk", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            if (mi != null) _viQuitRun = (Action)Delegate.CreateDelegate(typeof(Action), mi);
        }
        return _viQuitRun;
    }

    static void ViQuitAsk()
    {
        _viQuitOpen = true;
        _viQuitSel = 0;
    }

    // ---------------------------------------------------------------- the question's input
    public static void ViCore__PauseMenuInput(H hud, Ped player) { }

    public static void GTA6Hud__PauseMenuInput(H hud, Ped player)
    {
        if (_viQuitOpen && (hud._pmPage != 4 || hud._pmState == 3)) _viQuitOpen = false;   // the menu moved on or is closing
        if (!_viQuitOpen)
        {
            ViCore__PauseMenuInput(hud, player);
            return;
        }
        H.PmInput i = hud.ReadPauseInput();
        if (i.Back || i.RightClick || i.Start)
        {
            _viQuitOpen = false;
            H.PmSound("BACK");
            return;
        }
        int hover = -1;
        if (!H.UsingPad())
            for (int r = 0; r < 2; r++)
                if (ViQuitRowRect(r).Contains(i.Mx, i.My)) hover = r;
        if (i.Moved && hover >= 0 && hover != _viQuitSel) { _viQuitSel = hover; H.PmSound("NAV_UP_DOWN"); }
        if (i.Up || i.Down || i.Left || i.Right) { _viQuitSel = 1 - _viQuitSel; H.PmSound("NAV_UP_DOWN"); }
        if (i.Accept || (i.Click && hover >= 0))
        {
            if (i.Click) _viQuitSel = hover;
            if (_viQuitSel == 1)
            {
                _viQuitOpen = false;
                H.PmSound("BACK");
                return;
            }
            H.PmSound("SELECT");
            _viQuitOpen = false;
            Function.Call(Hash.QUIT_GAME);   // the game's own quit to the desktop
        }
    }

    // ---------------------------------------------------------------- the question
    public static void ViCore__DrawPauseMenu(H hud, bool ready, float outAlpha) { }

    public static void GTA6Hud__DrawPauseMenu(H hud, bool ready, float outAlpha)
    {
        ViCore__DrawPauseMenu(hud, ready, outAlpha);
        if (!_viQuitOpen || !ready || hud._pmPage != 4) return;
        float a = hud._pmState == 3 ? outAlpha : 1f;
        float W = GTA6Hud.Lay.CanvasWidth;
        // the menu behind dims, as the system menu dims the game
        hud.PmStretch("I:white", 0f, 0f, W, 1080f, Color.FromArgb((int)(170f * a), 10, 9, 20));
        float x = W * 0.5f - BoxW * 0.5f, y = 1080f * 0.5f - BoxH * 0.5f;
        hud.PmStretch("I:white", x, y, BoxW, BoxH, Color.FromArgb((int)(236f * a), 34, 34, 50));
        hud.PmStretch("I:white", x, y, BoxW, 1.5f, Color.FromArgb((int)(90f * a), 255, 255, 255));
        hud.PmText("QUIT GAME?", x + 32f, y + 32f, 26f, H.VpAl(Color.White, a), Alignment.Left, 100, false);
        H.VpText(hud, QuitDesc, x + 32f, y + 82f, 15f, H.VpAl(Color.White, a * 0.85f), Alignment.Left, 101);
        for (int r = 0; r < 2; r++)
        {
            RectangleF rr = ViQuitRowRect(r);
            bool on = r == _viQuitSel;
            if (on) H.VpSelBar(hud, rr.X, rr.Y, rr.Width, rr.Height, a, 0.66f);
            Color c = on ? H.VpAl(Color.FromArgb(255, 34, 33, 46), a) : H.VpAl(Color.White, a);
            H.VpText(hud, r == 0 ? "Quit" : "Cancel", rr.X + 16f, rr.Y + (RowH - 18.3f) * 0.5f, 18.3f, c, Alignment.Left, 101);
        }
        // its own prompts, right to left as the menu's: Select (Cross / A, Enter), Cancel (Circle / B, Esc)
        float right = W - 36f;
        hud.PmStretch("I:white", W * 0.5f, 1000f, W * 0.5f, 80f, Color.FromArgb((int)(230f * a), 10, 9, 20));
        right = H.VpPrompt(hud, right, "CANCEL", "circle", "ESC", a);
        H.VpPrompt(hud, right, "SELECT", "cross", "ENTER", a);
    }

    static RectangleF ViQuitRowRect(int r)
    {
        float W = GTA6Hud.Lay.CanvasWidth;
        float x = W * 0.5f - BoxW * 0.5f + 32f, y = 1080f * 0.5f - BoxH * 0.5f + 150f + r * RowPitch;
        return new RectangleF(x, y, BoxW - 64f, RowH);
    }
}
