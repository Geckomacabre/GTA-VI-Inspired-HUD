


















using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;
using Frame = GTA6Hud.PauseLayout.Frame;

public static class ViPauseVi
{
    static bool _viPauseViDone;             // the patcher's "already patched" marker
    static int _viSysSel;                   // System menu row
    static bool _viFromSystem;              // the tabbed menu was opened from the System menu (back returns there)
    static int _viHelpTab, _viHelpRow;
    static List<string[]> _viHelp;          // { tab, section, title, body } per topic, from Hud\PauseMenu\help.txt
    static List<string> _viHelpTabs;
    static bool _viTabWas, _viShiftTabWas, _viZWas, _viXWas;

    const string VpDict = "vix_pausevi";
    const float VpBladeW = 544f, VpRowX = 32f, VpRowW = 480f, VpSysTop = 216f, VpSysRowH = 64f, VpSysPitch = 72f, VpCap = 18.3f;
    const float VpBandH = 84f, VpListRowH = 64f, VpListPitch = 69f, VpBody = 15.2f;
    const int VpPageOnline = 12, VpPageHelp = 10;

    static Color VpWhite { get { return Color.FromArgb(255, 255, 255, 255); } }
    static Color VpInk { get { return Color.FromArgb(255, 34, 33, 46); } }
    static Color VpPink { get { return Color.FromArgb(255, 251, 206, 242); } }
    static Color VpAccent { get { return Color.FromArgb(255, 236, 128, 178); } }
    static Color VpBand { get { return Color.FromArgb(255, 35, 31, 46); } }

    // ---------------------------------------------------------------- the System menu's rows
    static string VpSysLabel(int i)
    {
        switch (i) { case 0: return "Map"; case 1: return "Game"; case 2: return "Online"; case 3: return "Help"; case 4: return "Rockstar Editor"; default: return "Settings"; }
    }

    static string VpSysIcon(int i)
    {
        switch (i) { case 0: return "map"; case 1: return "game"; case 2: return "online"; case 3: return "help"; case 4: return "camera"; default: return "settings"; }
    }

    static int VpSysPage(int i)
    {
        switch (i) { case 0: return 0; case 1: return 4; case 2: return VpPageOnline; case 3: return VpPageHelp; case 4: return 3; default: return 5; }
    }

    static int VpSysRowOf(int page)
    {
        switch (page) { case 4: return 1; case VpPageOnline: case 6: return 2; case VpPageHelp: return 3; case 3: return 4; case 5: return 5; default: return 0; }
    }

    static bool VpBlade(int page) { return page == 3 || page == 4 || page == VpPageOnline || page == 6; }
    static bool VpTabbed(int page) { return page == 2 || page == 0 || page == 1 || page == 9; }
    static int VpTabPage(int i) { switch (i) { case 0: return 2; case 1: return 0; case 2: return 1; default: return 9; } }
    static int VpTabOf(int page) { switch (page) { case 2: return 0; case 0: return 1; case 1: return 2; default: return 3; } }
    static string VpTabLabel(int i) { switch (i) { case 0: return "JASON & LUCIA"; case 1: return "MAP"; case 2: return "BRIEF"; default: return "PROGRESS"; } }

    // ---------------------------------------------------------------- opening: Esc = System menu, P = map
    public static void ViCore__OpenPauseMenu(H hud, Ped player, bool quick) { }

    public static void GTA6Hud__OpenPauseMenu(H hud, Ped player, bool quick)
    {
        ViCore__OpenPauseMenu(hud, player, quick);
        if (hud._pmState == 0) return;
        if (hud._pmTcm)
        {
            Function.Call(Hash.CLEAR_EXTRA_TCMODIFIER);
            hud._pmTcm = false;
        }
        if (quick) return;
        _viFromSystem = false;
        _viSysSel = 0;
        if (!H.UsingPad() && Game.IsKeyPressed(Keys.P) && !Game.IsKeyPressed(Keys.Escape))
        {
            hud._pmPrevPage = -1;
            hud._pmPage = 0;
            hud._pmRow = 0;
            hud._pmScroll = 0;
            hud.OpenPauseMap();
        }
    }

    // ---------------------------------------------------------------- back
    public static void GTA6Hud__BackToHome(H hud)
    {
        int page = hud._pmPage;
        int to = -1;
        if (page == 6) to = VpPageOnline;
        else if (VpTabbed(page) && !_viFromSystem)
        {
            H.PmSound("BACK");
            hud.ClosePauseMenu(true);
            return;
        }
        H.PmSound("BACK");
        if (to == -1) _viSysSel = VpTabbed(page) ? 0 : VpSysRowOf(page);
        hud._pmPrevPage = page;
        hud._pmPage = to;
        hud._pmPageAt = Environment.TickCount;
        hud._pmRow = 0;
        hud._pmScroll = 0;
    }

    static void VpGo(H hud, int page)
    {
        hud.OpenPage(page);                  // GTA6Hud's: sound, row / scroll reset, map / challenges set-up
    }

    // ---------------------------------------------------------------- input
    public static void GTA6Hud__PauseMenuInput(H hud, Ped player)
    {
        H.PmInput i = hud.ReadPauseInput();
        Frame f = hud.PmFrame();
        if (i.Start)
        {
            hud.ClosePauseMenu(true);
            return;
        }
        int page = hud._pmPage;
        bool pad = H.UsingPad();
        if (page == -1 || page == VpPageOnline)
        {
            VpSystemInput(hud, i, pad);
            return;
        }
        if (VpTabbed(page))
        {
            int tab = VpTabOf(page);
            int want = -1;
            bool inCat = page == 9 && hud._chUi != null && hud._chUi.InCat;
            if (!inCat && i.LB) want = (tab + 3) % 4;
            if (!inCat && i.RB) want = (tab + 1) % 4;
            if (!pad && i.Click && i.My < VpBandH)
            {
                int hit = VpTabHit(hud, i.Mx);
                if (hit >= 0) want = hit;
                i.Click = false;
            }
            if (want >= 0 && want != tab)
            {
                VpGo(hud, VpTabPage(want));
                return;
            }
            H.PmInput j = i;
            if (page == 0)
            {
                j.LB = VpLegendPrev(pad);
                j.RB = VpLegendNext(pad);
                hud.PauseMapInput(j, f);
                return;
            }
            if (page == 9)
            {
                j.LB = VpTriggerPressed(pad, false);
                j.RB = VpTriggerPressed(pad, true);
                hud.ChallengesInput(j, f);
                return;
            }
            if (i.Back || i.RightClick) { hud.BackToHome(); return; }
            if (page == 1)
            {
                if (i.Down || i.ScrollDown) hud._pmScroll++;
                if (i.Up || i.ScrollUp) hud._pmScroll = Math.Max(0, hud._pmScroll - 1);
            }
            return;
        }
        if (page == VpPageHelp)
        {
            VpHelpInput(hud, i, pad);
            return;
        }
        hud.PageInput(i, f);                 // 3, 4, 5, 6: GTA6Hud's own list input (RowRect gives it our rows)
    }

    static void VpSystemInput(H hud, H.PmInput i, bool pad)
    {
        int page = hud._pmPage;
        if (page == VpPageOnline)
        {
            if (i.Back || i.RightClick) { hud.BackToHome(); return; }
            int hover = -1;
            if (!pad)
                for (int r = 0; r < 3; r++)
                    if (new RectangleF(VpBladeW + VpRowX, VpSysTop + r * VpSysPitch, VpRowW, VpSysRowH).Contains(i.Mx, i.My)) hover = r;
            if (i.Moved && hover >= 0 && hover != hud._pmRow) { hud._pmRow = hover; H.PmSound("NAV_UP_DOWN"); }
            if (i.Up) { hud._pmRow = (hud._pmRow + 2) % 3; H.PmSound("NAV_UP_DOWN"); }
            if (i.Down) { hud._pmRow = (hud._pmRow + 1) % 3; H.PmSound("NAV_UP_DOWN"); }
            if (i.Accept || (i.Click && hover >= 0))
            {
                if (i.Click) hud._pmRow = hover;
                if (hud._pmRow == 2) { VpGo(hud, 6); return; }
                List<GTA6Hud.GTA6Hud.PmRow> rows = hud.BuildRows(hud._pmRow == 0 ? 8 : 7);
                if (rows.Count > 0 && rows[0].Run != null) { H.PmSound("SELECT"); rows[0].Run(); }
            }
            return;
        }
        if (i.Back || i.RightClick) { hud.ClosePauseMenu(true); return; }
        int hov = -1;
        if (!pad)
            for (int r = 0; r < 6; r++)
                if (new RectangleF(VpRowX, VpSysTop + r * VpSysPitch, VpRowW, VpSysRowH).Contains(i.Mx, i.My)) hov = r;
        if (i.Moved && hov >= 0 && hov != _viSysSel) { _viSysSel = hov; H.PmSound("NAV_UP_DOWN"); }
        if (i.Up) { _viSysSel = (_viSysSel + 5) % 6; H.PmSound("NAV_UP_DOWN"); }
        if (i.Down) { _viSysSel = (_viSysSel + 1) % 6; H.PmSound("NAV_UP_DOWN"); }
        if (i.Alt) { _viSysSel = 4; VpOpen(hud, 4); return; }       // GTA VI: Square = Photo Studio; ours the Editor
        if (i.Accept || (i.Click && hov >= 0))
        {
            if (i.Click) _viSysSel = hov;
            VpOpen(hud, _viSysSel);
        }
    }

    static void VpOpen(H hud, int row)
    {
        int page = VpSysPage(row);
        if (page == 0) _viFromSystem = true;
        if (page == VpPageHelp) { VpLoadHelp(hud); _viHelpRow = 0; }
        VpGo(hud, page);
    }

    static int VpTabHit(H hud, float mx)
    {
        float x = VpTabsLeft(hud);
        for (int t = 0; t < 4; t++)
        {
            float w = hud.PmMeasure(VpTabLabel(t), 19f, 100);
            if (mx >= x - 20f && mx <= x + w + 20f) return t;
            x += w + 40f;
        }
        return -1;
    }

    static bool VpKeyEdge(Keys k, ref bool was)
    {
        bool down = Game.IsKeyPressed(k);
        bool hit = down && !was;
        was = down;
        return hit;
    }

    // the map legend: d-pad up / down on a controller (L1 / R1 are the tabs now); Tab / Shift + Tab on a keyboard
    static bool VpLegendPrev(bool pad)
    {
        if (pad) return H.JustPressedDisabled(GTA.Control.FrontendUp);
        bool shift = Game.IsKeyPressed(Keys.ShiftKey);
        bool t = VpKeyEdge(Keys.Tab, ref _viShiftTabWas);
        return t && shift;
    }

    static bool VpLegendNext(bool pad)
    {
        if (pad) return H.JustPressedDisabled(GTA.Control.FrontendDown);
        bool shift = Game.IsKeyPressed(Keys.ShiftKey);
        bool t = VpKeyEdge(Keys.Tab, ref _viTabWas);
        return t && !shift;
    }

    // Progress's own CHALLENGES / COLLECTABLES tabs: L2 / R2 (Z / X)
    static bool VpTriggerPressed(bool pad, bool right)
    {
        if (pad) return H.JustPressedDisabled(right ? GTA.Control.FrontendRt : GTA.Control.FrontendLt);
        return right ? VpKeyEdge(Keys.X, ref _viXWas) : VpKeyEdge(Keys.Z, ref _viZWas);
    }

    // ---------------------------------------------------------------- rows for GTA6Hud's PageInput (mouse hits)
    public static RectangleF GTA6Hud__RowRect(H hud, Frame f, int visibleIndex)
    {
        int page = hud._pmPage;
        if (VpBlade(page)) return new RectangleF(VpBladeW + VpRowX, VpSysTop + visibleIndex * VpSysPitch, VpRowW, VpSysRowH);
        if (page == 5) return new RectangleF(32f, VpSettingsRowY(hud, visibleIndex), 944f, 58f);
        return new RectangleF(32f, 174f + visibleIndex * VpListPitch, 480f, VpListRowH);
    }

    static float VpSettingsRowY(H hud, int visibleIndex)
    {
        // rows sit under "ON SCREEN"; GAME SETTINGS (the last row) under its own "GAME" heading
        return 246f + visibleIndex * 62f;
    }

    // ---------------------------------------------------------------- drawing
    public static void GTA6Hud__DrawPauseMenu(H hud, bool ready, float outAlpha)
    {
        float W = GTA6Hud.Lay.CanvasWidth;
        float t = Environment.TickCount - hud._pmStateAt;
        bool closing = hud._pmState == 3;
        float e = closing ? 1f : H.Ease(t / 300f);
        float m = closing ? outAlpha : 1f;
        Frame f = hud.PmFrame();
        int page = hud._pmPage;
        bool system = page == -1 || VpBlade(page);
        hud.PmStretch("I:white", 0f, 0f, W, 1080f, Color.FromArgb((int)((system ? 135f : 150f) * e * m), 10, 9, 20));
        if (!ready) return;
        VpRequest();
        if (page == 0)
        {
            hud.DrawPauseMap(f, m);
            hud.DrawToast(f, m);
            return;
        }
        float pe = closing ? 1f : 0.4f + 0.6f * H.Ease((Environment.TickCount - hud._pmPageAt) / 220f);
        float a = e * m;
        if (system)
        {
            VpDrawSystem(hud, W, a, pe);
        }
        else
        {
            if (page == 2) VpNeonCharacters(hud, W, a);
            else VpNeon(hud, W, a);
            if (VpTabbed(page)) VpDrawTabbed(hud, f, W, a * pe);
            else if (page == 5) VpDrawSettings(hud, W, a * pe);
            else if (page == VpPageHelp) VpDrawHelp(hud, W, a * pe);
        }
        hud.DrawToast(f, m);
    }

    static void VpRequest()
    {
        if (!Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, VpDict))
            Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, VpDict, false);
    }

    static bool VpArt(string name, float x, float y, float w, float h, Color c)
    {
        if (!Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, VpDict)) return false;
        float W = GTA6Hud.Lay.CanvasWidth;
        Function.Call(Hash.DRAW_SPRITE, VpDict, name, (x + w * 0.5f) / W, (y + h * 0.5f) / 1080f, w / W, h / 1080f, 0f, (int)c.R, (int)c.G, (int)c.B, (int)c.A, false);
        return true;
    }

    static Color VpAl(Color c, float a) { return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(c.A * a))), c.R, c.G, c.B); }

    static void VpBlob(H hud, float cx, float cy, float r, float sy, Color c, int alpha, float a, int steps)
    {
        for (int k = 0; k < steps; k++)
        {
            float rr = r * (0.35f + 0.065f * k);
            hud.PmStretch("I:disc", cx - rr, cy - rr * sy, rr * 2f, rr * 2f * sy, Color.FromArgb((int)(alpha * a), c.R, c.G, c.B));
        }
    }

    // the System menu's backdrop: the paused game (GTA6Hud's pause blur) with a soft pink / blue wash
    static void VpWash(H hud, float W, float a)
    {
        float k = W / 1920f;
        VpBlob(hud, 1180f * k, 700f, 470f, 0.62f, Color.FromArgb(196, 64, 214), 14, a, 10);
        VpBlob(hud, 930f * k, 640f, 360f, 0.62f, Color.FromArgb(70, 90, 240), 14, a, 10);
        VpBlob(hud, 1520f * k, 560f, 380f, 0.62f, Color.FromArgb(236, 92, 190), 11, a, 10);
    }

    // DUSTY_NEON_RIGHT_TOP_GRADIENT: plum, with the bright magenta corner top right
    static void VpNeon(H hud, float W, float a)
    {
        hud.PmStretch("I:white", 0f, 0f, W, 1080f, Color.FromArgb((int)(255 * a), 56, 24, 68));
        VpBlob(hud, W - 20f, 60f, 1500f, 1f, Color.FromArgb(140, 70, 134), 22, a, 12);
        VpBlob(hud, W - 220f, 1080f, 900f, 1f, Color.FromArgb(92, 48, 100), 16, a, 12);
        VpBlob(hud, 200f, 120f, 900f, 1f, Color.FromArgb(86, 44, 96), 14, a, 12);
    }

    static void VpText(H hud, string s, float x, float capTop, float cap, Color c, Alignment al, int font)
    {
        hud.PmText(s, x, capTop, cap, c, al, font, false);
    }

    // a selected row: white, then GTA6Hud's I:grad (white -> grey) to the end
    static void VpSelBar(H hud, float x, float y, float w, float h, float a, float cut)
    {
        hud.PmStretch("I:white", x, y, w, h, VpAl(VpWhite, a));
        // measured: white to about 70 %, then down to (149, 147, 159) at the end; 14 layers of a faint blue-grey
        const int n = 14;
        float fw = w * (1f - cut);
        for (int k = 0; k < n; k++)
        {
            float lw = fw * (n - k) / n;
            hud.PmStretch("I:white", x + w - lw, y, lw, h, Color.FromArgb((int)(9f * a), 60, 56, 92));
        }
    }

    static void VpDivider(H hud, float x, float y, float w, float a)
    {
        VpFadeLine(hud, x, y, w, 1.5f, 46f * a);
    }

    static void VpHeaderLine(H hud, float x, float y, float w, float a)
    {
        VpFadeLine(hud, x, y, w, 1.5f, 90f * a);
    }

    // white line fading out to the right: n rects all starting at x, each shorter, each 1/n of the alpha
    static void VpFadeLine(H hud, float x, float y, float w, float h, float alpha)
    {
        const int n = 8;
        int step = Math.Max(1, (int)(alpha / n));
        for (int k = 0; k < n; k++)
            hud.PmStretch("I:white", x, y, w * (n - k) / n, h, Color.FromArgb(step, 255, 255, 255));
    }

    // bottom-right legend: label (staatliches caps) then the glyph, right to left (GTA VI's measured spacing)
    static float VpPrompt(H hud, float right, string label, string pad, string key, float a)
    {
        float cy = 1039.2f;
        bool usePad = H.UsingPad();
        string k = usePad ? "I:glyph_" + pad : "I:key_vi_" + key;
        if (!hud.PmIcon(k, right - 13.25f, cy, 26.5f * 128f / 80f, VpAl(VpWhite, a)))
            VpText(hud, usePad ? pad.ToUpperInvariant() : key, right, cy - 7f, 14f, VpAl(VpWhite, a), Alignment.Right, 100);
        right -= 26.5f + 15f;
        hud.PmText(label, right, cy - VpCap * 0.5f, VpCap, VpAl(VpWhite, a), Alignment.Right, 100, true);
        return right - hud.PmMeasure(label, VpCap, 100) - 21f;
    }

    static void VpDrawSystem(H hud, float W, float a, float pe)
    {
        int page = hud._pmPage;
        hud.PmStretch("I:white", 0f, 0f, VpBladeW, 1080f, Color.FromArgb((int)(236 * a), 40, 41, 58));
        if (!VpArt("pm_v_mark", 32f, 28f, 128f, 128f, VpAl(VpPink, a)))
            hud.PmTex("logo", 40f, 40f, 100f, 100f, VpAl(VpWhite, a));
        bool sub = page != -1;
        for (int r = 0; r < 6; r++)
        {
            float y = VpSysTop + r * VpSysPitch;
            bool on = r == _viSysSel;
            if (on) VpSelBar(hud, VpRowX, y, VpRowW, VpSysRowH, sub ? a * 0.85f : a, 0.66f);
            Color c = on ? VpAl(VpInk, a) : VpAl(VpWhite, a);
            VpArt("pm_ico_" + VpSysIcon(r) + (on ? "_f" : ""), VpRowX + 16f, y + 16f, 32f, 32f, c);
            VpText(hud, VpSysLabel(r), VpRowX + 56f, y + (VpSysRowH - VpCap) * 0.5f, VpCap, c, Alignment.Left, 101);
        }
        float right = W - 36f;
        if (sub)
        {
            VpDrawBlade(hud, a * pe);
            right = VpPrompt(hud, right, "BACK", "circle", "ESC", a);
            if (page != 6 || hud._pmFriendList.Count > 0) right = VpPrompt(hud, right, page == 6 ? "SCROLL" : "SELECT", "cross", "ENTER", a);
        }
        else
        {
            right = VpPrompt(hud, right, "RESUME", "circle", "ESC", a);
            right = VpPrompt(hud, right, "SELECT", "cross", "ENTER", a);
            VpPrompt(hud, right, "ROCKSTAR EDITOR", "square", "DEL", a);
        }
    }

    static void VpDrawBlade(H hud, float a)
    {
        int page = hud._pmPage;
        float x = VpBladeW;
        hud.PmStretch("I:white", x, 0f, VpBladeW, 1080f, Color.FromArgb((int)(236 * a), 34, 34, 50));
        hud.PmStretch("I:white", x, 0f, 1.5f, 1080f, Color.FromArgb((int)(30 * a), 255, 255, 255));
        string title = page == 3 ? "ROCKSTAR EDITOR" : page == 4 ? "GAME" : page == 6 ? "FRIENDS" : "ONLINE";
        hud.PmText(title, x + VpRowX, 118f, 26f, VpAl(VpWhite, a), Alignment.Left, 100, false);
        if (page == VpPageOnline)
        {
            for (int r = 0; r < 3; r++)
                VpBladeRow(hud, r, r == 0 ? "GTA Online" : r == 1 ? "Social Club" : "Friends", null, r == hud._pmRow, true, a);
            string desc = hud._pmRow == 0 ? "Leaves story mode. Your session type is chosen on the next screen."
                        : hud._pmRow == 1 ? "Opens the Rockstar Social Club overlay." : "Your Social Club friends, and who's online.";
            VpBladeFoot(hud, desc, hud._pmRow == 1 ? (hud._pmScName ?? "Not signed in") : null, a);
            return;
        }
        if (page == 6)
        {
            if (hud._pmFriendList.Count == 0)
            {
                VpText(hud, Function.Call<bool>(Hash.NETWORK_IS_SIGNED_IN) ? "No friends to show." : "Sign in to Social Club to see your friends.",
                     x + VpRowX + 16f, VpSysTop + 22f, 16f, VpAl(VpWhite, a), Alignment.Left, 101);
                return;
            }
            int vis = Math.Min(10, hud._pmFriendList.Count - hud._pmScroll);
            for (int r = 0; r < vis; r++)
            {
                int idx = hud._pmScroll + r;
                (string name, bool online) fr = hud._pmFriendList[idx];
                VpBladeRow(hud, r, fr.name, fr.online ? "Online" : "Offline", idx == hud._pmRow, true, a);
            }
            return;
        }
        List<GTA6Hud.GTA6Hud.PmRow> rows = hud.BuildRows(page);
        int n = Math.Min(10, rows.Count - hud._pmScroll);
        for (int r = 0; r < n; r++)
        {
            int idx = hud._pmScroll + r;
            VpBladeRow(hud, r, VpTr(rows[idx].Label), rows[idx].Value, idx == hud._pmRow, rows[idx].Enabled, a);
        }
        if (hud._pmRow >= 0 && hud._pmRow < rows.Count)
        {
            string extra = null;
            if (page == 3) extra = Function.Call<bool>(Hash.IS_REPLAY_RECORDING) ? "Recording" : "Not recording";
            VpBladeFoot(hud, rows[hud._pmRow].Desc, extra, a);
        }
    }

    static void VpBladeRow(H hud, int r, string label, string value, bool on, bool enabled, float a)
    {
        float x = VpBladeW + VpRowX, y = VpSysTop + r * VpSysPitch;
        if (on) VpSelBar(hud, x, y, VpRowW, VpSysRowH, a, 0.66f);
        Color c = on ? VpAl(VpInk, a) : VpAl(VpWhite, enabled ? a : a * 0.45f);
        VpText(hud, label, x + 16f, y + (VpSysRowH - VpCap) * 0.5f, VpCap, c, Alignment.Left, 101);
        if (value != null) VpText(hud, value, x + VpRowW - 16f, y + (VpSysRowH - VpCap) * 0.5f, VpCap, on ? c : VpAl(VpWhite, a * 0.6f), Alignment.Right, 101);
    }

    static void VpBladeFoot(H hud, string desc, string extra, float a)
    {
        float x = VpBladeW + VpRowX + 16f;
        float y = 1080f - 56f - 120f;
        VpHeaderLine(hud, x - 16f, y - 20f, VpRowW, a);
        VpWrap(hud, desc ?? "", x, y, VpRowW - 32f, 15f, 30f, VpAl(VpWhite, a * 0.85f), 3);
        if (extra != null) VpText(hud, extra, x, y + 76f, 15f, VpAl(VpWhite, a * 0.6f), Alignment.Left, 101);
    }

    // ---------------------------------------------------------------- the tabbed menu (JASON & LUCIA / MAP / BRIEF / PROGRESS)
    static float VpTabsLeft(H hud)
    {
        float total = 32f + 45f + 45f + 32f;
        for (int t = 0; t < 4; t++) total += hud.PmMeasure(VpTabLabel(t), 19f, 100) + (t > 0 ? 40f : 0f);
        return GTA6Hud.Lay.CanvasWidth * 0.5f - total * 0.5f + 32f + 45f;
    }

    static void VpTabBar(H hud, int active, float a)
    {
        float W = GTA6Hud.Lay.CanvasWidth;
        hud.PmStretch("I:white", 0f, 0f, W, VpBandH, VpAl(VpBand, a));
        float cy = 42f, cap = 19f;
        if (hud._pmDay != null || hud._pmTime != null)
            hud.PmText(((hud._pmDay ?? "") + "  " + (hud._pmTime ?? "")).Trim(), 32f, cy - 8.5f, 17f, VpAl(VpWhite, a * 0.85f), Alignment.Left, 100, false);
        float x = VpTabsLeft(hud);
        hud.PmIcon(H.UsingPad() ? "I:glyph_l1" : "I:key_vi_Q", x - 45f - 16f, cy, 30f * 128f / 80f, VpAl(VpWhite, a));
        for (int t = 0; t < 4; t++)
        {
            float w = hud.PmMeasure(VpTabLabel(t), cap, 100);
            Color c = t == active ? VpAl(VpAccent, a) : VpAl(VpWhite, a);
            VpText(hud, VpTabLabel(t), x, cy - cap * 0.5f, cap, c, Alignment.Left, 100);
            if (t == active)
            {
                const int n = 6;
                for (int k = 0; k < n; k++)
                {
                    float ww = w * (n - k) / n;
                    hud.PmStretch("I:white", x + (w - ww) * 0.5f, cy + cap * 0.5f + 6f, ww, 1.5f, Color.FromArgb((int)(255f * a / n), VpAccent.R, VpAccent.G, VpAccent.B));
                }
            }
            x += w + 40f;
        }
        hud.PmIcon(H.UsingPad() ? "I:glyph_r1" : "I:key_vi_E", x - 40f + 45f + 16f, cy, 30f * 128f / 80f, VpAl(VpWhite, a));
    }

    static void VpDrawTabbed(H hud, Frame f, float W, float a)
    {
        int page = hud._pmPage;
        VpTabBar(hud, VpTabOf(page), a);
        float right = W - 36f;
        string exit = _viFromSystem ? "BACK" : "EXIT";
        if (page == 2) { VpDrawStats(hud, W, a); VpPrompt(hud, right, exit, "circle", "ESC", a); }
        else if (page == 1)
        {
            VpDrawBrief(hud, W, a);
            right = VpPrompt(hud, right, exit, "circle", "ESC", a);
            VpPrompt(hud, right, "SCROLL", "rstick", "UP", a);
        }
        else
        {
            if (hud._chUi != null && hud._chUi.InCat)
                hud.PmText(GTA6Hud.ChallengeUi.Title(hud._chModel, hud._chUi), 32f, 120f, 22f, VpAl(VpWhite, a), Alignment.Left, 100, false);
            hud.DrawChallengesPage(f, a, 0f);
            bool inCat = hud._chUi != null && hud._chUi.InCat;
            right = VpPrompt(hud, right, inCat ? "BACK" : exit, "circle", "ESC", a);
            if (!inCat)
            {
                right = VpPrompt(hud, right, "SELECT", "cross", "ENTER", a);
                VpPrompt(hud, right, "CHALLENGES / COLLECTABLES", "r2", "X", a);
            }
        }
    }

    static void VpDrawStats(H hud, float W, float a)
    {
        // GTA VI: the pair in 3D in the middle, a sheet each side, the names under them. Ours: the paused world shows
        // through the middle (your character, tinted), skills on the left, the record on the right, the name below.
        float sw = 560f;
        hud.PmText("SKILLS", 40f, 120f, 22f, VpAl(VpWhite, a), Alignment.Left, 100, false);
        VpHeaderLine(hud, 40f, 156f, sw, a);
        float y = 176f;
        for (int s = 0; s < H.PmSkillNames.Length && s < hud._pmSkills.Length; s++)
        {
            VpStatRow(hud, 40f, sw, y, H.PmSkillNames[s], hud._pmSkills[s] + "%", hud._pmSkills[s] / 100f, a);
            y += 56.5f;
        }
        float rx = W - 40f - sw;
        hud.PmText("RECORD", rx, 120f, 22f, VpAl(VpWhite, a), Alignment.Left, 100, false);
        VpHeaderLine(hud, rx, 156f, sw, a);
        y = 176f;
        for (int g = 0; g < hud._pmGeneral.Count && y < 1080f - 160f; g++)
        {
            VpStatRow(hud, rx, sw, y, hud._pmGeneral[g].label, hud._pmGeneral[g].value, -1f, a);
            y += 56.5f;
        }
        string name = hud._pmChar ?? "";
        if (name.Length > 0)
            hud.PmText(name.Split(' ')[0], W * 0.5f, 1080f - 28f - 62f - 30f - 52f, 52f, VpAl(VpWhite, a), Alignment.Center, 100, true);
        // bottom chip: BuckMe, cash, game progress
        string bank = GTA6Hud.Ref.BuckMeEnabled ? "$" + hud._wallet.DisplayBank.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) : null;
        string cash = "$" + hud._pmCash.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        string prog = "GAME PROGRESS " + hud._pmProgress.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%";
        float cap = 16f;
        float w = (bank != null ? 38f + hud.PmMeasure(bank, cap, 100) + 40f : 0f) + 38f + hud.PmMeasure(cash, cap, 100) + 40f + hud.PmMeasure(prog, cap, 100);
        float x = W * 0.5f - w * 0.5f;
        float top = 1080f - 28f - 62f;
        hud.PmStretch("I:white", x - 24f, top, w + 48f, 62f, VpAl(VpBand, a));
        if (bank != null)
        {
            hud.PmTex("hud_money_buckme", x, top + 16f, 30f, 30f, VpAl(VpWhite, a));
            x += 38f;
            x += hud.PmText(bank, x, top + 23f, cap, VpAl(VpWhite, a), Alignment.Left, 100, false) + 40f;
        }
        hud.PmTex("hud_money_wallet", x, top + 16f, 30f, 30f, VpAl(VpWhite, a));
        x += 38f;
        x += hud.PmText(cash, x, top + 23f, cap, VpAl(VpWhite, a), Alignment.Left, 100, false) + 40f;
        hud.PmText(prog, x, top + 23f, cap, VpAl(VpWhite, a), Alignment.Left, 100, false);
    }

    // the JASON & LUCIA tab's backdrop: GTA VI's plum, opaque under the sheets, letting the paused world through in the middle
    static void VpNeonCharacters(H hud, float W, float a)
    {
        Color plum = Color.FromArgb(56, 24, 68);
        hud.PmStretch("I:white", 0f, 0f, W, 1080f, Color.FromArgb((int)(150 * a), plum.R, plum.G, plum.B));
        const int n = 10;
        float side = W * 0.42f;
        for (int k = 0; k < n; k++)
        {
            float lw = side * (n - k) / n;
            Color c = Color.FromArgb((int)(11 * a), plum.R, plum.G, plum.B);
            hud.PmStretch("I:white", 0f, 0f, lw, 1080f, c);
            hud.PmStretch("I:white", W - lw, 0f, lw, 1080f, c);
        }
        VpBlob(hud, W - 20f, 60f, 1500f, 1f, Color.FromArgb(140, 70, 134), 16, a, 12);
    }

    static void VpStatRow(H hud, float x, float w, float y, string k, string v, float frac, float a)
    {
        hud.PmText(k, x, y, 15.5f, VpAl(VpWhite, a * 0.9f), Alignment.Left, 100, false);
        hud.PmText(v, x + w, y, 15.5f, VpAl(VpWhite, a * 0.9f), Alignment.Right, 100, false);
        if (frac >= 0f)
        {
            float bx = x + w - 80f - 180f;
            hud.PmStretch("I:white", bx, y + 5f, 180f, 5f, Color.FromArgb((int)(70 * a), 255, 255, 255));
            hud.PmStretch("I:white", bx, y + 5f, 180f * Math.Max(0f, Math.Min(1f, frac)), 5f, VpAl(VpAccent, a));
        }
        VpDivider(hud, x, y + 34f, w, a);
    }

    static void VpDrawBrief(H hud, float W, float a)
    {
        VpSelBar(hud, 32f, 174f, 480f, VpListRowH, a, 0.6f);
        VpText(hud, "All", 48f, 174f + (VpListRowH - VpCap) * 0.5f, VpCap, VpAl(VpInk, a), Alignment.Left, 101);
        float x0 = W * 0.48f, y0 = 174f;
        VpHeaderLine(hud, x0, y0, W - 64f - x0, a);
        hud.PmText(hud._briefTitle != null ? hud._briefTitle.ToUpperInvariant() : "FREE ROAM", x0, y0 + 26f, 22f, VpAl(VpWhite, a), Alignment.Left, 100, false);
        float y = y0 + 80f;
        if (hud._briefLines.Count == 0)
        {
            VpText(hud, hud._briefTitle != null ? "No objective yet." : "No mission in progress.", x0, y, VpBody, VpAl(VpWhite, a), Alignment.Left, 101);
            VpText(hud, "The objectives a mission gives you are listed here.", x0, y + 40f, VpBody, VpAl(VpWhite, a * 0.6f), Alignment.Left, 101);
            return;
        }
        hud._pmScroll = Math.Max(0, Math.Min(hud._pmScroll, hud._briefLines.Count - 1));
        for (int i = hud._pmScroll; i < hud._briefLines.Count && y < 1080f - 140f; i++)
        {
            float al = i == hud._pmScroll ? 1f : 0.85f;
            float cw = hud.PmText("Objective:", x0, y, VpBody, Color.FromArgb((int)(255 * a * al), 230, 190, 96), Alignment.Left, 101, false);
            int lines = hud.DrawGtaText(hud._briefLines[i], x0 + cw + 8f, y, VpBody, 34f, W - 80f - x0 - cw, 3, (int)(255f * a * al), false);
            y += Math.Max(1, lines) * 34f + 42f;
        }
    }

    // ---------------------------------------------------------------- Settings
    static void VpPillTabs(H hud, string[] tabs, int active, float a)
    {
        float x = 32f, y = 77f, cap = 15.5f;
        hud.PmIcon(H.UsingPad() ? "I:glyph_l1" : "I:key_vi_Q", x + 14f, y + 16f, 26f * 128f / 80f, VpAl(VpWhite, a));
        x += 44f;
        for (int t = 0; t < tabs.Length; t++)
        {
            float w = hud.PmMeasure(tabs[t], cap, 100);
            if (t == active) hud.PmStretch("I:white", x - 2f, y, w + 28f, 32f, VpAl(VpWhite, a));
            else if (t > 0 && t != active + 1) hud.PmStretch("I:white", x - 2f, y + 4f, 1.2f, 24f, Color.FromArgb((int)(70 * a), 255, 255, 255));
            VpText(hud, tabs[t], x + 12f, y + 16f - cap * 0.5f, cap, t == active ? VpAl(VpInk, a) : Color.FromArgb((int)(255 * a), 240, 232, 244), Alignment.Left, 100);
            x += w + 28f;
        }
        hud.PmIcon(H.UsingPad() ? "I:glyph_r1" : "I:key_vi_E", x + 16f, y + 16f, 26f * 128f / 80f, VpAl(VpWhite, a));
    }

    static void VpHeader(H hud, string s, float x, float y, float a)
    {
        hud.PmText(s, x, y, 22f, VpAl(VpWhite, a), Alignment.Left, 100, false);
    }

    static void VpCounter(H hud, float x, float y, int n, int m, float a)
    {
        float w = hud.PmText(n.ToString(), x, y, 14f, VpAl(VpWhite, a * 0.8f), Alignment.Left, 101, false);
        hud.PmText("/  " + m, x + w + 8f, y, 14f, VpAl(VpWhite, a * 0.45f), Alignment.Left, 101, false);
    }

    static void VpDrawSettings(H hud, float W, float a)
    {
        string[] tabs = new string[1];
        tabs[0] = "HUD OPTIONS";
        VpPillTabs(hud, tabs, 0, a);
        List<GTA6Hud.GTA6Hud.PmRow> rows = hud.BuildRows(5);
        float lx = 32f, lw = 944f;
        VpHeader(hud, "ON SCREEN", lx, 194f, a);
        int n = Math.Min(hud.VisibleRows, rows.Count - hud._pmScroll);
        for (int r = 0; r < n; r++)
        {
            int idx = hud._pmScroll + r;
            float y = VpSettingsRowY(hud, r);
            bool on = idx == hud._pmRow;
            const float rh = 58f;
            if (on) VpSelBar(hud, lx, y, lw, rh, a, 0.6f);
            else VpDivider(hud, lx, y + rh + 2f, lw * 0.82f, a);
            Color c = on ? VpAl(VpInk, a) : Color.FromArgb((int)(255 * a), 246, 240, 248);
            VpText(hud, VpTr(rows[idx].Label), lx + 16f, y + (rh - VpCap) * 0.5f, VpCap, c, Alignment.Left, 101);
            string v = rows[idx].Value;
            if (v != null)
            {
                bool isOn = string.Equals(v, "ON", StringComparison.OrdinalIgnoreCase);
                bool isOff = string.Equals(v, "OFF", StringComparison.OrdinalIgnoreCase);
                if (isOn || isOff)
                {
                    VpText(hud, isOn ? "On" : "Off", lx + lw - 100f, y + (rh - VpCap) * 0.5f, VpCap, c, Alignment.Right, 101);
                    VpToggle(hud, lx + lw - 80f, y + 17f, isOn, on, a);
                }
                else VpText(hud, "<  " + VpTr(v) + "  >", lx + lw - 24f, y + (rh - VpCap) * 0.5f, VpCap, c, Alignment.Right, 101);
            }
        }
        VpCounter(hud, 32f, 902f, hud._pmRow + 1, rows.Count, a);
        hud.PmStretch("I:white", 1004f, 172f, 2f, 0f, Color.FromArgb((int)(60 * a), 255, 255, 255));
        if (hud._pmRow >= 0 && hud._pmRow < rows.Count)
        {
            float rx = Math.Max(1186f, W * 0.6f);
            string label = rows[hud._pmRow].Label;
            hud.PmText(label, rx, 194f, 22f, VpAl(VpWhite, a), Alignment.Left, 100, false);
            VpHeaderLine(hud, rx, 230f, Math.Min(600f, W - 64f - rx), a);
            VpWrap(hud, VpDescribe(label, rows[hud._pmRow].Desc), rx, 262f, Math.Min(620f, W - 80f - rx), VpBody, 39f, VpAl(VpWhite, a * 0.88f), 8);
        }
        float right = W - 36f;
        right = VpPrompt(hud, right, "BACK", "circle", "ESC", a);
        VpPrompt(hud, right, "CHANGE", "cross", "ENTER", a);
    }

    static void VpToggle(H hud, float x, float y, bool on, bool dark, float a)
    {
        float w = 52f, h = 24f;
        if (on)
        {
            hud.PmStretch("I:disc", x, y, h, h, VpAl(VpAccent, a));
            hud.PmStretch("I:disc", x + w - h, y, h, h, VpAl(VpAccent, a));
            hud.PmStretch("I:white", x + h * 0.5f, y, w - h, h, VpAl(VpAccent, a));
            hud.PmStretch("I:disc", x + w - h + 4f, y + 4f, h - 8f, h - 8f, VpAl(VpWhite, a));
            return;
        }
        Color c = dark ? Color.FromArgb((int)(255 * a), 40, 36, 52) : Color.FromArgb((int)(200 * a), 255, 255, 255);
        Color bg = dark ? Color.FromArgb((int)(255 * a), 238, 236, 240) : Color.FromArgb((int)(255 * a), 70, 34, 82);
        hud.PmStretch("I:disc", x, y, h, h, c);
        hud.PmStretch("I:disc", x + w - h, y, h, h, c);
        hud.PmStretch("I:white", x + h * 0.5f, y, w - h, h, c);
        hud.PmStretch("I:disc", x + 2f, y + 2f, h - 4f, h - 4f, bg);
        hud.PmStretch("I:disc", x + w - h + 2f, y + 2f, h - 4f, h - 4f, bg);
        hud.PmStretch("I:white", x + h * 0.5f, y + 2f, w - h, h - 4f, bg);
        hud.PmStretch("I:disc", x + 5f, y + 5f, h - 10f, h - 10f, c);
    }

    static string VpDescribe(string label, string fallback)
    {
        switch ((label ?? "").ToUpperInvariant())
        {
            case "MINIMAP": return "Shows the minimap at the bottom left.";
            case "STATUS BARS": return "Shows your health, stamina and special ability bars at the top left.";
            case "INTERACT MARKERS": return "Shows the markers on things you can use in the world.";
            case "NOTIFICATIONS": return "Shows notifications and texts on screen.";
            case "VEHICLE CARD": return "Shows the vehicle's name card and its engine and fuel icons.";
            case "CHASE MUSIC": return "Plays chase music while the police are after you.";
            case "KILL CAMERA": return "Slows down and follows the last enemy you take out.";
            case "CRASH CAMERA": return "Shows a cinematic camera when you crash hard.";
            case "MAP DAY/NIGHT": return "Changes the minimap's colours with the time of day.";
            case "MAP IN VEHICLE ONLY": return "Shows the minimap only while you're in a vehicle or wanted.";
            case "SEARCH CIRCLE": return "Shows the police search area on the minimap while you're wanted.";
            case "GUNS ON BACK": return "Shows your long guns on your character's back.";
            case "DRAW ANIMATIONS": return "Plays an animation when you draw a weapon.";
            case "COMPASS": return "Shows the compass strip at the top of the screen, with your heading, nearby places and your destination.";
            case "GAME SETTINGS": return "Graphics, display, audio and controls: GTA's own settings.";
        }
        return fallback ?? "";
    }

    // "MAP DAY/NIGHT" -> "Map Day/Night"; keeps short all-caps words like HUD or GPS
    static string VpTr(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        string tr = H.ViTr(s);
        if (!string.Equals(tr, s, StringComparison.Ordinal)) return tr;
        return VpTitle(s);
    }

    static string VpTitle(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        char[] c = s.ToCharArray();
        bool start = true;
        int wordStart = 0;
        for (int i = 0; i <= c.Length; i++)
        {
            bool end = i == c.Length || c[i] == ' ' || c[i] == '/' || c[i] == '-';
            if (end)
            {
                string w = new string(c, wordStart, i - wordStart);
                if (w == "HUD" || w == "GPS" || w == "GTA" || w == "ATM" || w == "VI" || w == "UI") { }
                else
                    for (int k = wordStart + 1; k < i; k++) c[k] = char.ToLowerInvariant(c[k]);
                wordStart = i + 1;
                start = true;
                continue;
            }
            if (start) start = false;
        }
        return new string(c);
    }

    // word wrap in artdeco; **word** bold (artdeco_b). Returns lines drawn.
    static int VpWrap(H hud, string text, float x, float y, float w, float cap, float pitch, Color c, int maxLines)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        string[] words = text.Split(' ');
        float sp = hud.PmMeasure("a a", cap, 101) - hud.PmMeasure("aa", cap, 101);
        float px = x;
        int line = 0;
        bool bold = false;
        for (int i = 0; i < words.Length; i++)
        {
            string wd = words[i];
            if (wd.Length == 0) continue;
            bool b = bold;
            if (wd.StartsWith("**")) { wd = wd.Substring(2); b = true; bold = true; }
            int close = wd.IndexOf("**", StringComparison.Ordinal);
            if (close >= 0) { wd = wd.Remove(close, 2); bold = false; }
            int font = b ? 102 : 101;
            float ww = hud.PmMeasure(wd, cap, font);
            if (px > x && px + ww > x + w)
            {
                line++;
                px = x;
                if (line >= maxLines) return line;
            }
            hud.PmText(wd, px, y + line * pitch, cap, c, Alignment.Left, font, false);
            px += ww + sp;
        }
        return line + 1;
    }

    // ---------------------------------------------------------------- Help (Hud\PauseMenu\help.txt)
    static void VpLoadHelp(H hud)
    {
        _viHelp = new List<string[]>();
        _viHelpTabs = new List<string>();
        try
        {
            string path = Path.Combine(hud.HudDir, "PauseMenu", "help.txt");
            if (!File.Exists(path)) return;
            string tab = "HELP", section = "", title = null;
            System.Text.StringBuilder body = new System.Text.StringBuilder();
            string[] lines = File.ReadAllLines(path, System.Text.Encoding.UTF8);
            for (int i = 0; i <= lines.Length; i++)
            {
                string l = i < lines.Length ? lines[i].TrimEnd() : "@END";
                bool topic = l.StartsWith("*") && !l.StartsWith("**");
                bool next = l.StartsWith("@") || l.StartsWith("#SECTION") || topic;
                if (next && title != null)
                {
                    string[] t = new string[4];
                    t[0] = tab; t[1] = section; t[2] = title; t[3] = body.ToString().Trim();
                    _viHelp.Add(t);
                    title = null;
                    body.Length = 0;
                }
                if (l.StartsWith("@TAB "))
                {
                    tab = l.Substring(5).Trim();
                    _viHelpTabs.Add(tab);
                    section = "";
                }
                else if (l.StartsWith("#SECTION ")) section = l.Substring(9).Trim();
                else if (l.StartsWith("#") || l.StartsWith("@")) { }
                else if (topic) title = l.Substring(1).Trim();
                else if (title != null) body.Append(l.Length == 0 ? "\n" : l + " ");
            }
        }
        catch { }
        if (_viHelpTab >= _viHelpTabs.Count) _viHelpTab = 0;
    }

    static int VpHelpCount()
    {
        if (_viHelp == null || _viHelpTabs == null || _viHelpTabs.Count == 0) return 0;
        int n = 0;
        string tab = _viHelpTabs[_viHelpTab];
        for (int i = 0; i < _viHelp.Count; i++) if (_viHelp[i][0] == tab) n++;
        return n;
    }

    static string[] VpHelpTopic(int k)
    {
        string tab = _viHelpTabs[_viHelpTab];
        for (int i = 0; i < _viHelp.Count; i++)
            if (_viHelp[i][0] == tab) { if (k == 0) return _viHelp[i]; k--; }
        return null;
    }

    static float VpHelpRowY(int k)
    {
        // a section heading before the first topic of each section
        float y = 194f;
        string sec = null;
        for (int i = 0; i <= k; i++)
        {
            string[] t = VpHelpTopic(i);
            if (t == null) break;
            if (t[1] != sec) { y += (sec == null ? 0f : 34f) + 52f; sec = t[1]; }
            if (i < k) y += VpListPitch;
        }
        return y;
    }

    static void VpHelpInput(H hud, H.PmInput i, bool pad)
    {
        if (i.Back || i.RightClick) { hud.BackToHome(); return; }
        if (_viHelpTabs == null) VpLoadHelp(hud);
        int tabs = _viHelpTabs.Count;
        if (tabs == 0) return;
        if (i.LB || i.RB)
        {
            _viHelpTab = (_viHelpTab + (i.RB ? 1 : tabs - 1)) % tabs;
            _viHelpRow = 0;
            H.PmSound("NAV_LEFT_RIGHT");
            hud._pmPageAt = Environment.TickCount;
            return;
        }
        int n = VpHelpCount();
        if (n == 0) return;
        if (!pad)
            for (int k = 0; k < n; k++)
                if (new RectangleF(32f, VpHelpRowY(k), 704f, VpListRowH).Contains(i.Mx, i.My) && (i.Moved || i.Click) && k != _viHelpRow)
                {
                    _viHelpRow = k;
                    H.PmSound("NAV_UP_DOWN");
                }
        if (i.Up) { _viHelpRow = (_viHelpRow + n - 1) % n; H.PmSound("NAV_UP_DOWN"); }
        if (i.Down) { _viHelpRow = (_viHelpRow + 1) % n; H.PmSound("NAV_UP_DOWN"); }
    }

    static void VpDrawHelp(H hud, float W, float a)
    {
        if (_viHelpTabs == null) VpLoadHelp(hud);
        if (_viHelpTabs.Count == 0)
        {
            VpText(hud, "Help needs scripts\\Hud\\PauseMenu\\help.txt.", 32f, 200f, 18f, VpAl(VpWhite, a), Alignment.Left, 101);
            VpPrompt(hud, W - 36f, "BACK", "circle", "ESC", a);
            return;
        }
        string[] tabs = new string[_viHelpTabs.Count];
        for (int q = 0; q < tabs.Length; q++) tabs[q] = _viHelpTabs[q];
        VpPillTabs(hud, tabs, _viHelpTab, a);
        int n = VpHelpCount();
        string sec = null;
        for (int k = 0; k < n; k++)
        {
            string[] t = VpHelpTopic(k);
            float y = VpHelpRowY(k);
            if (y > 1080f - 200f) break;
            if (t[1] != sec)
            {
                sec = t[1];
                if (sec.Length > 0) VpHeader(hud, sec, 32f, y - 52f, a);
            }
            bool on = k == _viHelpRow;
            if (on) VpSelBar(hud, 32f, y, 704f, VpListRowH, a, 0.6f);
            else VpDivider(hud, 32f, y + VpListRowH + 2f, 704f * 0.82f, a);
            VpText(hud, t[2], 48f, y + (VpListRowH - VpCap) * 0.5f, VpCap, on ? VpAl(VpInk, a) : Color.FromArgb((int)(255 * a), 246, 240, 248), Alignment.Left, 101);
        }
        VpCounter(hud, 32f, 878f, _viHelpRow + 1, n, a);
        hud.PmStretch("I:white", 742f, 172f, 2f, 255f, Color.FromArgb((int)(60 * a), 255, 255, 255));
        string[] cur = n > 0 ? VpHelpTopic(Math.Min(_viHelpRow, n - 1)) : null;
        if (cur != null)
        {
            float rx = Math.Max(1186f, W * 0.6f);
            hud.PmText(cur[2].ToUpperInvariant(), rx, 194f, 22f, VpAl(VpWhite, a), Alignment.Left, 100, false);
            VpHeaderLine(hud, rx, 230f, 600f, a);
            float y = 262f;
            string[] paras = cur[3].Split('\n');
            for (int p = 0; p < paras.Length; p++)
            {
                string s = paras[p].Trim();
                if (s.Length == 0) continue;
                int lines = VpWrap(hud, s, rx, y, 640f, VpBody, 39f, Color.FromArgb((int)(225 * a), 255, 255, 255), 12);
                y += lines * 39f + 26f;
            }
        }
        VpPrompt(hud, W - 36f, "BACK", "circle", "ESC", a);
    }

    // ---------------------------------------------------------------- the MAP tab: GTA6Hud's map, GTA VI's frame
    public static void GTA6Hud__DrawPauseMap(H hud, Frame f, float master)
    {
        float canvasWidth = GTA6Hud.Lay.CanvasWidth;
        float num = H.Ease((float)(Environment.TickCount - hud._pmPageAt) / 280f) * master;
        if (Environment.TickCount - hud._mapBlipsAt > 400 || hud._mapBlipsAt == 0)
        {
            hud._mapBlipsAt = Environment.TickCount;
            hud.RefreshMapBlips();
            hud.BuildLegend();
        }
        hud.ViMapRect(0f, 0f, canvasWidth, 1080f, H.A(H.MapSea, num));   // mapnight_patch: the night sea
        float num2 = 512f * hud._mapZoom;
        if (H.ViPicOn())
        {
            H.ViPicTiles(hud, num);
        }
        else
        {
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 2; j++)
                {
                    float num3 = hud.MapScreenX((float)j * 512f);
                    float num4 = hud.MapScreenY((float)i * 512f);
                    if (!(num3 > canvasWidth) && !(num4 > 1080f) && !(num3 + num2 < 0f) && !(num4 + num2 < 0f))
                    {
                        hud.ViMapTex("m_" + i + "_" + j, num3, num4, num2 + 0.5f, num2 + 0.5f, H.A(Color.White, num), 0f);   // mapnight_patch: night tiles
                        if (hud._mapZoom > 1.15f)
                            hud.ViMapTex("d_" + i + "_" + j, num3, num4, num2 + 0.5f, num2 + 0.5f, H.A(Color.White, num * Math.Min(1f, (hud._mapZoom - 1.15f) / 0.6f)), 0f);
                    }
                }
            }
        }
        float num5 = Math.Max(22f, Math.Min(34f, 18f + hud._mapZoom * 3f));
        int num6 = 0;
        for (int q = 0; q < hud._mapBlips.Count; q++)
        {
            H.MapBlip mapBlip = hud._mapBlips[q];
            float num7 = hud.MapScreenX(H.WorldToMapX(mapBlip.X));
            float num8 = hud.MapScreenY(H.WorldToMapY(mapBlip.Y));
            if (!(num7 < 0f - num5) && !(num8 < 0f - num5) && !(num7 > canvasWidth + num5) && !(num8 > 1080f + num5))
            {
                if (++num6 > 300) break;
                if (mapBlip.Sprite == 1)
                {
                    hud.PmIcon("I:disc", num7, num8, num5 * 0.62f, H.A(Color.Black, num * 0.8f));
                    hud.PmIcon("I:disc", num7, num8, num5 * 0.5f, H.A(mapBlip.Tint, num));
                }
                else
                {
                    hud.PmIcon("B:" + mapBlip.Sprite, num7, num8, num5, H.A(Color.White, num));
                }
            }
        }
        float x, y;
        if (hud.WaypointWorld(out x, out y))
            hud.PmIcon("I:waypoint", hud.MapScreenX(H.WorldToMapX(x)), hud.MapScreenY(H.WorldToMapY(y)) - 18f, 40f, H.A(Color.White, num * (0.2f + 0.8f * (float)(0.5 + 0.5 * Math.Cos((double)Environment.TickCount * (Math.PI / 450.0))))));
        if (hud._legendTarget)
        {
            float num9 = 1f + 0.08f * (float)Math.Sin((double)Environment.TickCount / 180.0);
            hud.PmIcon("I:target_ring", hud.MapScreenX(H.WorldToMapX(hud._legendTX)), hud.MapScreenY(H.WorldToMapY(hud._legendTY)), (num5 + 18f) * num9, H.A(Color.White, num));
        }
        Ped character = Game.Player.Character;
        Vector3 position = character.Position;
        hud.PmIcon("I:navigation_light", hud.MapScreenX(H.WorldToMapX(position.X)), hud.MapScreenY(H.WorldToMapY(position.Y)), 38f, H.A(Color.White, num), 360f - character.Heading);
        bool flag = H.UsingPad();
        if (flag) hud.PmIcon("I:target_ring", canvasWidth * 0.5f, 540f, 44f, H.A(Color.White, num * 0.9f));

        // GTA VI's frame: the tab band, the area under the cursor bottom left, money top right, the legend stacked
        VpTabBar(hud, 1, num);
        float num10 = flag ? canvasWidth * 0.5f : hud._pmMouseX;
        float num11 = flag ? 540f : hud._pmMouseY;
        if (num10 >= 0f)
        {
            string text = H.PmLabelText(Function.Call<string>(Hash.GET_NAME_OF_ZONE, H.MapToWorldX(hud.ScreenToMapX(num10)), H.MapToWorldY(hud.ScreenToMapY(num11)), 40f));
            if (!string.IsNullOrEmpty(text))
            {
                float tw = hud.PmMeasure(text, 17f, 101);
                hud.PmStretch("I:white", 32f, 1080f - 28f - 44f, tw + 32f, 44f, Color.FromArgb((int)(200 * num), 24, 22, 36));
                VpText(hud, text, 48f, 1080f - 28f - 22f - 8.5f, 17f, H.A(Color.White, num), Alignment.Left, 101);
            }
        }
        VpMapMoney(hud, canvasWidth - 32f, 128f, num);
        bool near = false;
        float x2, y3;
        if (hud.WaypointWorld(out x2, out y3))
        {
            float num14 = hud.MapScreenX(H.WorldToMapX(x2)) - num10;
            float num15 = hud.MapScreenY(H.WorldToMapY(y3)) - num11;
            near = num14 * num14 + num15 * num15 < 1156f;
        }
        float ly = 1039.2f;
        float r0 = canvasWidth - 36f;
        ly = VpStackPrompt(hud, r0, ly, _viFromSystem ? "BACK" : "EXIT", "circle", "ESC", num);
        ly = VpStackPrompt(hud, r0, ly, near ? "REMOVE DESTINATION" : "SET DESTINATION", "cross", flag ? "ENTER" : "LMB", num);
        ly = VpStackPrompt(hud, r0, ly, "ZOOM", "r2", "MMB", num);
        ly = VpStackPrompt(hud, r0, ly, "RECENTER", "triangle", "C", num);
        if (hud._legend.Count > 0) VpStackPrompt(hud, r0, ly, hud._legendSel >= 0 ? "NEXT PLACE" : "INDEX", hud._legendSel >= 0 ? "square" : "dpad", hud._legendSel >= 0 ? "DEL" : "TAB", num);
        hud.DrawLegend(f, num);
    }

    static float VpStackPrompt(H hud, float right, float cy, string label, string pad, string key, float a)
    {
        bool usePad = H.UsingPad();
        string k = usePad ? "I:glyph_" + pad : "I:key_vi_" + key;
        if (!hud.PmIcon(k, right - 13f, cy, 26f * 128f / 80f, VpAl(VpWhite, a)))
            VpText(hud, usePad ? pad.ToUpperInvariant() : key, right, cy - 7f, 14f, VpAl(VpWhite, a), Alignment.Right, 100);
        hud.PmText(label, right - 26f - 14f, cy - 8.5f, 17f, VpAl(VpWhite, a), Alignment.Right, 100, true);
        return cy - 52f;
    }

    static void VpMapMoney(H hud, float right, float top, float a)
    {
        float y = top;
        if (GTA6Hud.Ref.BuckMeEnabled)
        {
            hud.PmTex("hud_money_buckme", right - 30f, y, 30f, 30f, VpAl(VpWhite, a));
            hud.PmText("$" + hud._wallet.DisplayBank.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), right - 40f, y + 4f, 21f, VpAl(VpWhite, a), Alignment.Right, 100, true);
            y += 34f;
        }
        hud.PmTex("hud_money_wallet", right - 30f, y, 30f, 30f, VpAl(VpWhite, a));
        hud.PmText("$" + hud._wallet.DisplayCash.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), right - 40f, y + 4f, 21f, VpAl(VpWhite, a), Alignment.Right, 100, true);
    }

    // ---------------------------------------------------------------- the map's legend as GTA VI's index, on the left
    const float VpLegX = 32f, VpLegTop = 104f, VpLegW = 384f, VpLegRow = 44f;

    public static RectangleF GTA6Hud__LegendRowRect(H hud, Frame f, int i)
    {
        return new RectangleF(VpLegX, VpLegTop + 52f + i * VpLegRow, VpLegW, VpLegRow - 4f);
    }

    public static bool GTA6Hud__LegendInput(H hud, H.PmInput i, Frame f)
    {
        if (hud._legend.Count == 0) return false;
        if (i.LB) { hud.LegendJump(hud._legendSel <= 0 ? hud._legend.Count - 1 : hud._legendSel - 1, false); return true; }
        if (i.RB) { hud.LegendJump(hud._legendSel >= 0 && hud._legendSel < hud._legend.Count - 1 ? hud._legendSel + 1 : 0, false); return true; }
        if (i.Alt && hud._legendSel >= 0) { hud.LegendJump(hud._legendSel, true); return true; }
        if (!H.UsingPad())
        {
            int num = Math.Min(15, hud._legend.Count - hud._legendScroll);
            if (new RectangleF(VpLegX, VpLegTop, VpLegW, 52f + num * VpLegRow).Contains(i.Mx, i.My))
            {
                if (i.ScrollUp) { hud._legendScroll = Math.Max(0, hud._legendScroll - 1); return true; }
                if (i.ScrollDown) { hud._legendScroll = Math.Min(Math.Max(0, hud._legend.Count - 15), hud._legendScroll + 1); return true; }
                if (i.Click)
                {
                    for (int j = 0; j < num; j++)
                    {
                        if (GTA6Hud__LegendRowRect(hud, f, j).Contains(i.Mx, i.My))
                        {
                            int sel = hud._legendScroll + j;
                            hud.LegendJump(sel, sel == hud._legendSel);
                            return true;
                        }
                    }
                    return true;
                }
            }
        }
        return false;
    }

    public static void GTA6Hud__DrawLegend(H hud, Frame f, float a)
    {
        if (hud._legend.Count == 0) return;
        hud._legendScroll = Math.Max(0, Math.Min(Math.Max(0, hud._legend.Count - 15), hud._legendScroll));
        int n = Math.Min(15, hud._legend.Count - hud._legendScroll);
        float h = 52f + n * VpLegRow + 8f;
        // BLADE_PANEL_BACKGROUND_GRADIENT: dark, fading to the right
        hud.PmStretch("I:white", VpLegX, VpLegTop, VpLegW, h, Color.FromArgb((int)(228f * a), 22, 20, 34));
        int total = 0;
        for (int q = 0; q < hud._legend.Count; q++) total += hud._legend[q].count;
        hud.PmText("INDEX", VpLegX + 16f, VpLegTop + 15f, 20f, VpAl(VpWhite, a), Alignment.Left, 100, false);
        hud.PmText(total.ToString(), VpLegX + VpLegW - 16f, VpLegTop + 15f, 20f, VpAl(VpWhite, a * 0.6f), Alignment.Right, 100, false);
        for (int i = 0; i < n; i++)
        {
            int idx = hud._legendScroll + i;
            RectangleF r = GTA6Hud__LegendRowRect(hud, f, i);
            bool on = idx == hud._legendSel;
            bool hover = !H.UsingPad() && r.Contains(hud._pmMouseX, hud._pmMouseY);
            if (on) VpSelBar(hud, r.X, r.Y, r.Width, r.Height, a, 0.6f);
            else if (hover) hud.PmStretch("I:white", r.X, r.Y, r.Width, r.Height, Color.FromArgb((int)(40f * a), 255, 255, 255));
            float cy = r.Y + r.Height * 0.5f;
            hud.PmIcon("B:" + hud._legend[idx].sprite, r.X + 24f, cy, 28f, VpAl(VpWhite, a));
            Color c = on ? VpAl(VpInk, a) : VpAl(VpWhite, a);
            VpText(hud, VpTr(hud._legend[idx].name), r.X + 50f, cy - 8f, 16f, c, Alignment.Left, 101);
            VpText(hud, hud._legend[idx].count.ToString(), r.Right - 16f, cy - 8f, 16f, on ? c : VpAl(VpWhite, a * 0.6f), Alignment.Right, 101);
        }
        if (hud._legendScroll + n < hud._legend.Count)
            hud.PmText("MORE", VpLegX + VpLegW * 0.5f, VpLegTop + h - 8f, 13f, VpAl(VpWhite, a * 0.6f), Alignment.Center, 100, false);
        if (hud._legendSel >= 0 && hud._legendTarget)
        {
            string zone = H.PmLabelText(Function.Call<string>(Hash.GET_NAME_OF_ZONE, hud._legendTX, hud._legendTY, 40f));
            float mi = Vector3.Distance2D(Game.Player.Character.Position, new Vector3(hud._legendTX, hud._legendTY, 0f)) / 1609.34f;
            float y = VpLegTop + h + 12f;
            hud.PmStretch("I:white", VpLegX, y, VpLegW, 46f, Color.FromArgb((int)(228f * a), 22, 20, 34));
            VpText(hud, zone + "  " + mi.ToString("0.0") + " mi", VpLegX + 16f, y + 15f, 16f, VpAl(VpWhite, a), Alignment.Left, 101);
        }
    }
}
