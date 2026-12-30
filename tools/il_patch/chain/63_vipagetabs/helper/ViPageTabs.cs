// GTA6Hud chain step 63 (2026-12-03, on 5a2accaa = step 62): the VI pause menu's Settings page gets ViExtras' HUD
// OPTIONS pages as tabs: { ON SCREEN, HUD, MENUS, MAP, PHONE, GAMEPLAY, KEYS, BRANDING, PACKS }.
//  - ViExtras.HudOptionsApi (v1, ViExtras 6576f6aa) by reflection, resolved once a session. Missing or throwing: the one
//    ON SCREEN tab as in step 60 (no Q / E badges), one line in PauseMenu\pause.log.
//  - Tabs: pad frontend LB / RB; keyboard PageKeys() ([HudOptions] PagePrev / PageNext, default Q / E, modifiers
//    held); a click on a badge or a tab. Both ways round. Each tab keeps its own row and scroll.
//  - ON SCREEN (tab 0) is GTA6Hud's own list, drawn and handled as before.
//  - ViExtras tabs: label, tag ("(restart)" / "(install)") small and grey, value on the right (ON / OFF as the
//    toggle switch, else text in Tone's colour, " >" on rows that change); the selected row's Note in the right pane.
//    Enter / A / a click / right calls Activate: 0 re-read, 1 capture a key, 2 error sound.
//  - Key capture: "PRESS A KEY"; the next key down with Shift / Ctrl / Alt held goes to SetKey as Keys.ToString()
//    ("N, Shift"); Esc or pad B cancels; 10 s timeout. The page keys can't be Esc, Enter or Backspace (error sound).
//    While capturing, the pause menu's own input is not run (Esc / P can't close it).
//  - Cache: rows and the visible values re-read when Revision changes, the tab changes or 500 ms pass; the selected
//    row's Note when the row changes or on that re-read.
//  - A "G6:" row (a GTA6Hud.ini switch) is hidden on the ViExtras tabs when ON SCREEN has a row with the same label.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using GTA;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;

public static class ViPageTabs
{
    public static bool _viPageTabsDone;
    public static int _vtState;            // 0 not resolved yet, 1 ready, -1 off for this session
    public static MethodInfo _vtRevM, _vtNamesM, _vtRowsM, _vtValueM, _vtNoteM, _vtActivateM, _vtSetKeyM, _vtKeysM;
    public static string[] _vtTabs;
    public static int _vtTab;
    public static int[] _vtSel, _vtScroll;
    public static string[][] _vtRows;
    public static string[] _vtVals;
    public static int _vtRowsFor;           // tab + 1 the rows are for (0: none)
    public static int _vtRevSeen, _vtAt;
    public static string _vtNoteText;
    public static int _vtNoteFor;           // row + 1 the note is for (0: none)
    public static bool _vtInSettings;
    public static float[] _vtX0, _vtX1;
    public static float _vtQx, _vtEx;
    public static bool _vtHitOk;
    public static Keys _vtPrevKey, _vtNextKey;
    public static bool _vtPrevWas, _vtNextWas;
    public static int _vtKeysAt;
    public static bool _vtKeysRead;
    public static bool _vtCapture;
    public static string _vtCapKey;
    public static int _vtCapAt;
    public static bool[] _vtKeyWas;

    // ---- the bridge

    static void VtLog(H hud, string line)
    {
        try { if (hud != null) hud.PauseLog("settings tabs: " + line); } catch { }
    }

    static void VtFail(H hud, string why)
    {
        if (_vtState == -1) return;
        _vtState = -1;
        _vtTab = 0;
        _vtCapture = false;
        VtLog(hud, "off for this session, ON SCREEN only (" + why + ")");
    }

    static MethodInfo VtMethod(Type t, string name, Type[] args)
    {
        return t.GetMethod(name, BindingFlags.Public | BindingFlags.Static, null, args, null);
    }

    static bool VtResolve(H hud)
    {
        if (_vtState != 0) return _vtState == 1;
        _vtState = -1;
        try
        {
            Type t = null;
            Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < all.Length && t == null; i++)
            {
                if (all[i].GetName().Name != "ViExtras") continue;
                t = all[i].GetType("ViExtras.HudOptionsApi", false);
            }
            if (t == null) { VtLog(hud, "no ViExtras.HudOptionsApi: ON SCREEN only"); return false; }
            PropertyInfo ver = t.GetProperty("Version", BindingFlags.Public | BindingFlags.Static);
            PropertyInfo rev = t.GetProperty("Revision", BindingFlags.Public | BindingFlags.Static);
            int v = ver == null ? 0 : (int)ver.GetValue(null, null);
            if (v < 1 || rev == null) { VtLog(hud, "HudOptionsApi version " + v + ": ON SCREEN only"); return false; }
            Type[] none = Type.EmptyTypes;
            Type[] one = new Type[] { typeof(string) };
            _vtRevM = rev.GetGetMethod();
            _vtNamesM = VtMethod(t, "PageNames", none);
            _vtRowsM = VtMethod(t, "PageRows", new Type[] { typeof(int) });
            _vtValueM = VtMethod(t, "Value", one);
            _vtNoteM = VtMethod(t, "Note", one);
            _vtActivateM = VtMethod(t, "Activate", one);
            _vtSetKeyM = VtMethod(t, "SetKey", new Type[] { typeof(string), typeof(string) });
            _vtKeysM = VtMethod(t, "PageKeys", none);
            if (_vtRevM == null || _vtNamesM == null || _vtRowsM == null || _vtValueM == null || _vtNoteM == null
                || _vtActivateM == null || _vtSetKeyM == null || _vtKeysM == null)
            {
                VtLog(hud, "HudOptionsApi is missing a member: ON SCREEN only");
                return false;
            }
            string[] names = (string[])_vtNamesM.Invoke(null, null);
            if (names == null || names.Length == 0) { VtLog(hud, "HudOptionsApi has no pages: ON SCREEN only"); return false; }
            _vtTabs = new string[names.Length + 1];
            _vtTabs[0] = "ON SCREEN";
            for (int i = 0; i < names.Length; i++) _vtTabs[i + 1] = names[i] ?? "";
            _vtSel = new int[_vtTabs.Length];
            _vtScroll = new int[_vtTabs.Length];
            _vtX0 = new float[_vtTabs.Length];
            _vtX1 = new float[_vtTabs.Length];
            _vtTab = 0;
            _vtRowsFor = 0;
            _vtState = 1;
            VtLog(hud, "HudOptionsApi v" + v + ", " + names.Length + " ViExtras pages");
            return true;
        }
        catch (Exception ex)
        {
            _vtState = -1;
            VtLog(hud, "resolve failed: " + (ex.InnerException ?? ex).Message);
            return false;
        }
    }

    static object VtCall(H hud, MethodInfo m, object[] args)
    {
        if (_vtState != 1) return null;
        try { return m.Invoke(null, args); }
        catch (Exception ex)
        {
            VtFail(hud, m.Name + ": " + (ex.InnerException ?? ex).Message);
            return null;
        }
    }

    // rows (G6 duplicates of ON SCREEN dropped) and the page keys, re-read on Revision / tab change / 500 ms
    static void VtRefresh(H hud)
    {
        if (_vtState != 1 || _vtTab <= 0) return;
        object r = VtCall(hud, _vtRevM, null);
        if (_vtState != 1) return;
        int rev = r is int ? (int)r : 0;
        int now = Environment.TickCount;
        if (_vtRowsFor == _vtTab + 1 && rev == _vtRevSeen && now - _vtAt < 500 && now - _vtAt >= 0) return;
        string[][] raw = VtCall(hud, _vtRowsM, new object[] { _vtTab - 1 }) as string[][];
        if (_vtState != 1) return;
        if (raw == null) raw = new string[0][];
        List<H.PmRow> on = null;
        try { on = hud.BuildRows(5); } catch { on = null; }
        List<string[]> keep = new List<string[]>();
        for (int i = 0; i < raw.Length; i++)
        {
            string[] row = raw[i];
            if (row == null || row.Length < 4 || row[0] == null) continue;
            if (on != null && row[0].StartsWith("G6:", StringComparison.Ordinal) && VtOnScreenHas(on, row[1])) continue;
            keep.Add(row);
        }
        // copied by hand: the step-25 copier can't import List<T>.ToArray's T[] (nor generic enumerators)
        string[][] kept = new string[keep.Count][];
        for (int k = 0; k < kept.Length; k++) kept[k] = keep[k];
        _vtRows = kept;
        _vtVals = new string[_vtRows.Length];
        _vtNoteFor = 0;
        _vtRowsFor = _vtTab + 1;
        _vtRevSeen = rev;
        _vtAt = now;
        int n = _vtRows.Length;
        if (_vtSel[_vtTab] >= n) _vtSel[_vtTab] = Math.Max(0, n - 1);
        if (_vtScroll[_vtTab] > Math.Max(0, n - 1)) _vtScroll[_vtTab] = Math.Max(0, n - 1);
    }

    static bool VtOnScreenHas(List<H.PmRow> on, string label)
    {
        if (label == null) return false;
        string l = label.Trim();
        for (int i = 0; i < on.Count; i++)
            if (on[i] != null && on[i].Label != null && string.Equals(on[i].Label.Trim(), l, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    static string VtValue(H hud, int row)
    {
        if (_vtVals == null || row < 0 || row >= _vtVals.Length) return "";
        if (_vtVals[row] == null) _vtVals[row] = (VtCall(hud, _vtValueM, new object[] { _vtRows[row][0] }) as string) ?? "";
        return _vtVals[row];
    }

    static void VtPageKeys(H hud)
    {
        int now = Environment.TickCount;
        if (_vtKeysRead && now - _vtKeysAt < 500 && now - _vtKeysAt >= 0) return;
        _vtKeysRead = true;
        _vtKeysAt = now;
        _vtPrevKey = Keys.Q;
        _vtNextKey = Keys.E;
        string[] k = VtCall(hud, _vtKeysM, null) as string[];
        if (k == null || k.Length < 2) return;
        _vtPrevKey = VtParse(k[0], Keys.Q);
        _vtNextKey = VtParse(k[1], Keys.E);
    }

    static Keys VtParse(string s, Keys def)
    {
        if (string.IsNullOrWhiteSpace(s)) return def;
        try { return (Keys)Enum.Parse(typeof(Keys), s.Trim(), true); } catch { return def; }
    }

    static bool VtDown(Keys k) { return Game.IsKeyPressed(k); }

    // a page key's edge: its key down now, not last frame, with its modifiers held
    static bool VtKeyEdge(Keys k, ref bool was)
    {
        Keys code = k & Keys.KeyCode;
        bool down = code != Keys.None && VtDown(code);
        if (down && (k & Keys.Shift) != 0 && !VtDown(Keys.ShiftKey)) down = false;
        if (down && (k & Keys.Control) != 0 && !VtDown(Keys.ControlKey)) down = false;
        if (down && (k & Keys.Alt) != 0 && !VtDown(Keys.Menu)) down = false;
        bool edge = down && !was;
        was = down;
        return edge;
    }

    // ---- drawing

    // where VpPillTabs puts the badges and the tabs (as step 60's body lays them out)
    static void VtMeasure(H hud)
    {
        float x = 32f;
        _vtQx = x + 14f;
        x += 44f;
        for (int i = 0; i < _vtTabs.Length; i++)
        {
            float w = hud.PmMeasure(_vtTabs[i], 15.5f, 100);
            _vtX0[i] = x - 2f;
            _vtX1[i] = x - 2f + w + 28f;
            x += w + 28f;
        }
        _vtEx = x + 16f;
        _vtHitOk = true;
    }

    public static void ViCore__VpPillTabs(H hud, string[] tabs, int active, float a) { }
    public static void GTA6Hud__VpPillTabs(H hud, string[] tabs, int active, float a)
    {
        if (_vtInSettings && _vtState == 1)
        {
            VtMeasure(hud);
            ViCore__VpPillTabs(hud, _vtTabs, _vtTab, a);
            return;
        }
        ViCore__VpPillTabs(hud, tabs, active, a);
    }

    public static void ViCore__VpDrawSettings(H hud, float W, float a) { }
    public static void GTA6Hud__VpDrawSettings(H hud, float W, float a)
    {
        bool ready = VtResolve(hud);
        if (ready && _vtTab > 0 && _vtTab < _vtTabs.Length)
        {
            VtRefresh(hud);
            if (_vtState == 1)
            {
                VtDrawPage(hud, W, a);
                return;
            }
        }
        if (_vtState == 1) _vtTab = 0;
        _vtInSettings = _vtState == 1;
        try { ViCore__VpDrawSettings(hud, W, a); }
        finally { _vtInSettings = false; }
    }

    static void VtDrawPage(H hud, float W, float a)
    {
        int t = _vtTab;
        VtMeasure(hud);
        ViCore__VpPillTabs(hud, _vtTabs, t, a);
        float x = 32f, w = 944f;
        H.VpHeader(hud, _vtTabs[t], x, 194f, a);
        string[][] rows = _vtRows ?? new string[0][];
        int n = rows.Length;
        int sel = _vtSel[t];
        int scroll = _vtScroll[t];
        int shown = Math.Min(hud.VisibleRows, n - scroll);
        Color grey = Color.FromArgb((int)(255f * a), 150, 146, 158);
        for (int i = 0; i < shown; i++)
        {
            int idx = scroll + i;
            string[] row = rows[idx];
            float y = H.VpSettingsRowY(hud, i);
            bool on = idx == sel;
            if (on) H.VpSelBar(hud, x, y, w, 58f, a, 0.6f);
            else H.VpDivider(hud, x, y + 58f + 2f, w * 0.82f, a);
            bool info = row[3] == "none";
            Color c = on ? H.VpAl(H.get_VpInk(), a) : Color.FromArgb((int)(255f * a * (info ? 0.6f : 1f)), 246, 240, 248);
            string label = H.VpTr(row[1]);
            H.VpText(hud, label, x + 16f, y + 19.85f, 18.3f, c, Alignment.Left, 101);
            if (!string.IsNullOrEmpty(row[2]))
            {
                float lw = hud.PmMeasure(label, 18.3f, 101);
                H.VpText(hud, row[2], x + 16f + lw + 12f, y + 22.5f, 13f, on ? Color.FromArgb((int)(255f * a), 96, 90, 104) : grey, Alignment.Left, 101);
            }
            if (_vtCapture && on && row[0] == _vtCapKey)
            {
                H.VpText(hud, "PRESS A KEY", x + w - 24f, y + 19.85f, 18.3f, H.VpAl(H.get_VpAccent(), a), Alignment.Right, 101);
                continue;
            }
            string value = VtValue(hud, idx);
            if (_vtState != 1) return;
            if (value.Length == 0) continue;
            bool isOn = value == "ON", isOff = value == "OFF";
            if (isOn || isOff)
            {
                H.VpText(hud, isOn ? "On" : "Off", x + w - 100f, y + 19.85f, 18.3f, c, Alignment.Right, 101);
                H.VpToggle(hud, x + w - 80f, y + 17f, isOn, on, a);
                continue;
            }
            int tone = ViTone(value);
            Color vc = tone == 1 ? H.VpAl(H.get_VpAccent(), a) : tone == 2 ? (on ? Color.FromArgb((int)(255f * a), 110, 104, 118) : grey) : c;
            H.VpText(hud, value + (row[3] == "change" ? "  >" : ""), x + w - 24f, y + 19.85f, 18.3f, vc, Alignment.Right, 101);
        }
        if (n == 0) H.VpText(hud, "Nothing on this page.", x + 16f, 266f, 18.3f, grey, Alignment.Left, 101);
        H.VpCounter(hud, 32f, 902f, n == 0 ? 0 : sel + 1, n, a);
        hud.PmStretch("I:white", 1004f, 172f, 2f, 0f, Color.FromArgb((int)(60f * a), 255, 255, 255));
        if (sel >= 0 && sel < n)
        {
            float px = Math.Max(1186f, W * 0.6f);
            hud.PmText(rows[sel][1], px, 194f, 22f, H.VpAl(H.get_VpWhite(), a), Alignment.Left, 100, false);
            H.VpHeaderLine(hud, px, 230f, Math.Min(600f, W - 64f - px), a);
            if (_vtNoteFor != sel + 1)
            {
                _vtNoteText = VtCall(hud, _vtNoteM, new object[] { rows[sel][0] }) as string;
                _vtNoteFor = sel + 1;
                if (_vtState != 1) return;
            }
            float ny = 262f;
            if (rows[sel][3] == "key")
            {
                H.VpWrap(hud, _vtCapture ? "Press the new key (with Shift, Ctrl or Alt if you want them). ESC cancels." : "ENTER, then press the new key.", px, ny, Math.Min(620f, W - 80f - px), 15.2f, 39f, H.VpAl(H.get_VpWhite(), a * 0.88f), 3);
                ny += 90f;
            }
            if (!string.IsNullOrEmpty(_vtNoteText))
                H.VpWrap(hud, _vtNoteText, px, ny, Math.Min(620f, W - 80f - px), 15.2f, 39f, Color.FromArgb((int)(255f * a), 255, 170, 64), 6);
        }
        float right = W - 36f;
        if (_vtCapture)
        {
            H.VpPrompt(hud, right, "CANCEL", "circle", "ESC", a);
            return;
        }
        right = H.VpPrompt(hud, right, "BACK", "circle", "ESC", a);
        if (sel >= 0 && sel < n && rows[sel][3] != "none")
            H.VpPrompt(hud, right, rows[sel][3] == "key" ? "SET KEY" : "CHANGE", "cross", "ENTER", a);
    }

    // ---- input

    public static void ViCore__PageInput(H hud, H.PmInput i, GTA6Hud.PauseLayout.Frame f) { }
    public static void GTA6Hud__PageInput(H hud, H.PmInput i, GTA6Hud.PauseLayout.Frame f)
    {
        if (hud._pmPage != 5 || !VtResolve(hud))
        {
            ViCore__PageInput(hud, i, f);
            return;
        }
        if (VtTabInput(hud, ref i)) return;
        if (_vtTab == 0 || _vtState != 1)
        {
            ViCore__PageInput(hud, i, f);
            return;
        }
        VtRowsInput(hud, i);
    }

    // Q / E (or the page keys), LB / RB, a click on a badge or a tab; true when the input was taken
    static bool VtTabInput(H hud, ref H.PmInput i)
    {
        bool pad = H.UsingPad();
        VtPageKeys(hud);
        if (_vtState != 1) return false;
        bool kPrev = VtKeyEdge(_vtPrevKey, ref _vtPrevWas);
        bool kNext = VtKeyEdge(_vtNextKey, ref _vtNextWas);
        bool prev = pad ? i.LB : kPrev;
        bool next = pad ? i.RB : kNext;
        int n = _vtTabs.Length;
        int to = -1;
        bool took = false;
        if (!pad && i.Click && _vtHitOk && i.My >= 70f && i.My <= 116f)
        {
            if (Math.Abs(i.Mx - _vtQx) <= 22f) prev = true;
            else if (Math.Abs(i.Mx - _vtEx) <= 22f) next = true;
            else
                for (int k = 0; k < n; k++)
                    if (i.Mx >= _vtX0[k] && i.Mx < _vtX1[k]) { to = k; took = true; }
        }
        if (prev) to = (_vtTab + n - 1) % n;
        else if (next) to = (_vtTab + 1) % n;
        if (to >= 0 && to != _vtTab)
        {
            _vtTab = to;
            _vtRowsFor = 0;
            hud._pmPageAt = Environment.TickCount;
            H.PmSound("NAV_LEFT_RIGHT");
            return true;
        }
        return took || prev || next;
    }

    static void VtRowsInput(H hud, H.PmInput i)
    {
        if (i.Back || i.RightClick)
        {
            hud.BackToHome();
            return;
        }
        VtRefresh(hud);
        if (_vtState != 1) return;
        int t = _vtTab;
        string[][] rows = _vtRows ?? new string[0][];
        int n = rows.Length;
        if (n == 0) return;
        int vis = hud.VisibleRows;
        int sel = _vtSel[t], scroll = _vtScroll[t];
        int hit = -1;
        if (!H.UsingPad())
            for (int j = 0; j < Math.Min(vis, n - scroll); j++)
                if (new RectangleF(32f, H.VpSettingsRowY(hud, j), 944f, 58f).Contains(i.Mx, i.My)) hit = scroll + j;
        int was = sel;
        if (i.Moved && hit >= 0) sel = hit;
        if (i.Up) sel = (sel + n - 1) % n;
        if (i.Down) sel = (sel + 1) % n;
        if (sel != was) H.PmSound("NAV_UP_DOWN");
        if (i.ScrollDown) scroll = Math.Min(Math.Max(0, n - vis), scroll + 1);
        if (i.ScrollUp) scroll = Math.Max(0, scroll - 1);
        if (sel < scroll) scroll = sel;
        if (sel >= scroll + vis) scroll = sel - vis + 1;
        _vtSel[t] = sel;
        _vtScroll[t] = scroll;
        if (sel != was) _vtNoteFor = 0;
        bool onOff = false;
        if (i.Left)
        {
            string v = VtValue(hud, sel);
            onOff = v == "ON" || v == "OFF";
        }
        bool go = i.Accept || (i.Click && hit >= 0) || (i.Right && rows[sel][3] != "key") || (i.Left && onOff);
        if (!go) return;
        if (i.Click && hit >= 0)
        {
            sel = hit;
            _vtSel[t] = sel;
            _vtNoteFor = 0;
        }
        object r = VtCall(hud, _vtActivateM, new object[] { rows[sel][0] });
        if (_vtState != 1) return;
        int res = r is int ? (int)r : 2;
        if (res == 0)
        {
            H.PmSound("SELECT");
            _vtVals[sel] = null;
            _vtNoteFor = 0;
        }
        else if (res == 1)
        {
            H.PmSound("SELECT");
            VtStartCapture(rows[sel][0]);
        }
        else H.PmSound("ERROR");
    }

    // ---- key capture

    static void VtStartCapture(string key)
    {
        _vtCapture = true;
        _vtCapKey = key;
        _vtCapAt = Environment.TickCount;
        if (_vtKeyWas == null) _vtKeyWas = new bool[256];
        for (int k = 8; k < 255; k++) _vtKeyWas[k] = VtDown((Keys)k);   // Enter, held to start it, doesn't count
    }

    static bool VtModifier(int k)
    {
        return k == 16 || k == 17 || k == 18 || (k >= 160 && k <= 165);
    }

    static void VtEndCapture(H hud, string sound)
    {
        _vtCapture = false;
        _vtCapKey = null;
        if (_vtVals != null) for (int k = 0; k < _vtVals.Length; k++) _vtVals[k] = null;
        _vtNoteFor = 0;
        if (sound != null) H.PmSound(sound);
    }

    static void VtCaptureTick(H hud)
    {
        try { hud.ReadPauseInput(); } catch { }   // keeps the menu's own key edges in step (no stale Esc after)
        if (Environment.TickCount - _vtCapAt > 10000 || Environment.TickCount - _vtCapAt < 0)
        {
            VtEndCapture(hud, "ERROR");
            return;
        }
        if (H.UsingPad() && H.JustPressedDisabled(GTA.Control.FrontendCancel))
        {
            VtEndCapture(hud, "BACK");
            return;
        }
        int found = 0;
        for (int k = 8; k < 255; k++)
        {
            bool down = VtDown((Keys)k);
            bool edge = down && !_vtKeyWas[k];
            _vtKeyWas[k] = down;
            if (edge && found == 0 && !VtModifier(k)) found = k;
        }
        if (found == 0) return;
        Keys key = (Keys)found;
        if (key == Keys.Escape)
        {
            VtEndCapture(hud, "BACK");
            return;
        }
        string target = _vtCapKey ?? "";
        bool pageKey = target.IndexOf("/HudOptions/PagePrev|", StringComparison.OrdinalIgnoreCase) >= 0
            || target.IndexOf("/HudOptions/PageNext|", StringComparison.OrdinalIgnoreCase) >= 0;
        if (pageKey && (key == Keys.Return || key == Keys.Back))
        {
            H.PmSound("ERROR");
            return;
        }
        Keys mods = Keys.None;
        if (VtDown(Keys.ShiftKey)) mods |= Keys.Shift;
        if (VtDown(Keys.ControlKey)) mods |= Keys.Control;
        if (VtDown(Keys.Menu)) mods |= Keys.Alt;
        object r = VtCall(hud, _vtSetKeyM, new object[] { target, (key | mods).ToString() });
        if (_vtState != 1) { _vtCapture = false; return; }
        bool ok = r is bool && (bool)r;
        _vtKeysRead = false;
        VtEndCapture(hud, ok ? "SELECT" : "ERROR");
    }

    public static void ViCore__PauseMenuInputCore(H hud, Ped player) { }
    public static void GTA6Hud__PauseMenuInputCore(H hud, Ped player)
    {
        if (_vtCapture)
        {
            if (hud._pmPage != 5 || _vtState != 1 || _vtTab <= 0) _vtCapture = false;
            else
            {
                VtCaptureTick(hud);
                return;
            }
        }
        ViCore__PauseMenuInputCore(hud, player);
    }

    // HudOptionsApi.Tone, computed here from the cached value (no call)
    public static int ViTone(string value)
    {
        if (string.IsNullOrEmpty(value)) return 0;
        if (value == "ON" || value == "VI") return 1;
        if (value == "OFF" || value.StartsWith("GTA V", StringComparison.Ordinal)) return 2;
        return 0;
    }
}
