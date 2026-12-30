// Stub of ViMinimap's MiniMap class: the minimap inside the HUD frame on a screen wider than 16:9 (3.0, on 45581657).
//
// GTA6Hud, ViExtras and ViCustoms lay the HUD out in a centred 16:9 frame on an ultrawide screen (src\ViExtras\Core\
// HudFrame.cs; GTA6Hud.ini [Ultrawide] HudFrame = Auto / On / Off). The minimap is a window of its own over the game
// (Overlay.RenderMain), or drawn into the game by ViMinimap.asi at the same place (Present.Submit's x, y). Both took the
// safe-zone margin off the whole window's width, so on 21:9 the map sat at the screen's left edge while GTA6Hud's card
// over it (the same column) sits at the frame's. Now the map moves right by (W - Wf) x safe / 2 window pixels (Wf = the
// window's height x 16/9): its margin is taken off the frame, where GTA6Hud takes its own. Same formula as
// HudFrame.MinimapShift (the layout harness, tools\hudframe, checks the two against each other).
//
// Added: _viShift, _viFrameMode, _viFrameRead, ViSubmit (Present.Submit with the x moved), ViUlw (UpdateLayeredWindow
// with the window's spot moved), ViFrameMode, ViMinimapShift. Redirects in Overlay.RenderMain: Present.Submit -> ViSubmit,
// UpdateLayeredWindow -> ViUlw. Plain code only: no lambdas, LINQ, string switches, field initializers or static constructor.
using System;
using System.IO;
using System.Runtime.InteropServices;
using GTA;

public class MiniMap : Script
{
    // ---- existing in ViMinimap.dll ----
    private static string _settingsPath;
    internal static void ViLayout(float unit, out int pw, out int ph, out int m) { pw = ph = m = 0; }

    internal struct POINT { public int X; public int Y; }
    internal struct SIZE { public int CX; public int CY; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct BLENDFUNCTION { public byte BlendOp; public byte BlendFlags; public byte SourceConstantAlpha; public byte AlphaFormat; }
    internal sealed class Dib { }
    internal sealed class Present
    {
        public bool Submit(double now, Dib dib, int x, int y, int clientW, int clientH, int alpha) { return false; }
    }

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

    // ---- NEW ----
    private static int _viShift;
    private static int _viFrameMode;
    private static bool _viFrameRead;

    // GTA6Hud.ini [Ultrawide] HudFrame next to MiniMap.settings: 0 Auto, 1 On, 2 Off (read once)
    internal static int ViFrameMode()
    {
        if (_viFrameRead) return _viFrameMode;
        _viFrameRead = true;
        int mode = 0;
        try
        {
            string dir = _settingsPath != null ? Path.GetDirectoryName(_settingsPath) : null;
            string ini = dir != null ? Path.Combine(dir, "GTA6Hud.ini") : null;
            if (ini != null && File.Exists(ini))
            {
                bool inSection = false;
                string[] lines = File.ReadAllLines(ini);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.StartsWith("[")) { inSection = string.Equals(line, "[Ultrawide]", StringComparison.OrdinalIgnoreCase); continue; }
                    if (!inSection) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0 || !string.Equals(line.Substring(0, eq).Trim(), "HudFrame", StringComparison.OrdinalIgnoreCase)) continue;
                    string v = line.Substring(eq + 1).Trim();
                    if (string.Equals(v, "On", StringComparison.OrdinalIgnoreCase) || string.Equals(v, "True", StringComparison.OrdinalIgnoreCase) || v == "1") mode = 1;
                    else if (string.Equals(v, "Off", StringComparison.OrdinalIgnoreCase) || string.Equals(v, "False", StringComparison.OrdinalIgnoreCase) || v == "0") mode = 2;
                }
            }
        }
        catch
        {
        }
        _viFrameMode = mode;
        return mode;
    }

    // HudFrame.MinimapShift: window px right, (W - H x 16/9) x safe / 2 when the HUD is framed
    internal static int ViMinimapShift(int clientW, int clientH, float safe, int mode)
    {
        if (clientH <= 0 || mode == 2) return 0;
        float aspect = (float)clientW / clientH;
        float wide = 16f / 9f;
        if (!(mode == 1 ? aspect > wide * 1.0005f : aspect > wide * 1.01f)) return 0;
        if (safe < 0.5f || safe > 1f) safe = 1f;
        return (int)Math.Round((clientW - clientH * wide) * safe * 0.5f);
    }

    // Present.Submit with the map moved into the frame. The safe zone RenderMain used is read back from its x:
    // x = round(W x (1 - safe) / 2 + 4u) - m, u = H / 720.
    internal static bool ViSubmit(Present p, double now, Dib dib, int x, int y, int clientW, int clientH, int alpha)
    {
        int shift = 0;
        if (clientW > 0 && clientH > 0)
        {
            float unit = clientH / 720f;
            int pw, ph, m;
            ViLayout(unit, out pw, out ph, out m);
            float safe = 1f - 2f * (x + m - 4f * unit) / clientW;
            shift = ViMinimapShift(clientW, clientH, safe, ViFrameMode());
        }
        _viShift = shift;
        return p.Submit(now, dib, x + shift, y, clientW, clientH, alpha);
    }

    internal static bool ViUlw(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags)
    {
        pptDst.X += _viShift;
        return UpdateLayeredWindow(hwnd, hdcDst, ref pptDst, ref psize, hdcSrc, ref pptSrc, crKey, ref pblend, dwFlags);
    }
}
