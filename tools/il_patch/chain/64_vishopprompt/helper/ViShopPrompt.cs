

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using GTA;
using GTA.Math;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;
using R = GTA6Hud.Ref;
using U = GTA6Hud.UiFx;

public static class ViShopPrompt
{
    public static bool _viShopPromptDone;
    public static bool _vspRead;
    public static float _vspRange;
    public static float _vspFadeMs;
    public static List<int> _vspH;      // blip handle
    public static List<float> _vspA;    // its prompt alpha
    public static List<int> _vspSeen;   // the frame it was last kept

    static float VspNumber(ScriptSettings s, string key, float def)
    {
        string v = s.GetValue("Interact", key, def.ToString(CultureInfo.InvariantCulture));
        return v != null && float.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float r) ? r : def;
    }

    static void VspRead()
    {
        if (_vspRead) return;
        _vspRead = true;
        _vspRange = 2f;
        _vspFadeMs = 200f;
        _vspH = new List<int>();
        _vspA = new List<float>();
        _vspSeen = new List<int>();
        try
        {
            string dir = null;
            try { dir = Path.GetDirectoryName(new Uri(typeof(H).Assembly.CodeBase).LocalPath); } catch { }
            if (dir == null || !File.Exists(Path.Combine(dir, "GTA6Hud.ini"))) dir = AppDomain.CurrentDomain.BaseDirectory;
            ScriptSettings s = ScriptSettings.Load(Path.Combine(dir, "GTA6Hud.ini"));
            _vspRange = VspNumber(s, "ShopPromptRange", 2f);
            _vspFadeMs = VspNumber(s, "ShopPromptFadeMs", 200f);
        }
        catch { }
        if (_vspRange < 0f) _vspRange = 0f;
        if (_vspRange > 30f) _vspRange = 30f;
        if (_vspFadeMs < 0f) _vspFadeMs = 0f;
        if (_vspFadeMs > 2000f) _vspFadeMs = 2000f;
    }

    // nearest first, no lambda (the patcher takes no closure types)
    static void VspSort(Blip[] b, Vector3 o)
    {
        for (int i = 1; i < b.Length; i++)
        {
            Blip k = b[i];
            float dk = k == null ? float.MaxValue : Vector3.DistanceSquared(o, k.Position);
            int j = i - 1;
            while (j >= 0 && (b[j] == null ? float.MaxValue : Vector3.DistanceSquared(o, b[j].Position)) > dk) { b[j + 1] = b[j]; j--; }
            b[j + 1] = k;
        }
    }

    // within the door range: flat distance and height
    static bool VspNear(Vector3 me, Vector3 at)
    {
        if (_vspRange <= 0f) return true;
        float dx = me.X - at.X, dy = me.Y - at.Y;
        return dx * dx + dy * dy <= _vspRange * _vspRange && Math.Abs(me.Z - at.Z) <= 3f;
    }

    public static void GTA6Hud__DrawInteractMarkers(H hud, Ped player)
    {
        if (!R.InteractEnabled || !hud._markersOn) return;
        VspRead();
        bool hideHelp = false;
        Vector3 origin = player.Position;
        hud._interactScanTimer -= Game.LastFrameTime;
        if (hud._interactScanTimer <= 0f || hud._interactBlips == null)
        {
            hud._interactScanTimer = 0.25f;
            hud._interactBlips = World.GetNearbyBlips(origin, R.InteractRange, H.InteractSprites);
            if (hud._interactBlips != null && hud._interactBlips.Length > 1) VspSort(hud._interactBlips, origin);
        }
        Blip[] blips = hud._interactBlips ?? new Blip[0];
        float step = _vspFadeMs <= 0f ? 1f : Game.LastFrameTime * 1000f / _vspFadeMs;
        int frame = Game.FrameCount;
        int drawn = 0;
        foreach (Blip blip in blips)
        {
            if (blip == null || !blip.Exists()) continue;
            string name = blip.Name;
            if (string.IsNullOrEmpty(name)) continue;
            Vector3 bp = blip.Position;
            int handle = blip.Handle;
            int slot = -1;
            for (int s = 0; s < _vspH.Count; s++) if (_vspH[s] == handle) { slot = s; break; }
            float a = slot >= 0 ? _vspA[slot] : 0f;
            a = VspNear(origin, bp) ? Math.Min(1f, a + step) : Math.Max(0f, a - step);
            if (a > 0f)
            {
                if (slot < 0) { _vspH.Add(handle); _vspA.Add(a); _vspSeen.Add(frame); }
                else { _vspA[slot] = a; _vspSeen[slot] = frame; }
            }
            if (a < 0.999f) hud._echoes.Remove("wm:" + name);
            bool helpNear = R.InteractHideHelpText && Vector3.DistanceSquared(origin, bp) <= R.InteractHelpTextRange * R.InteractHelpTextRange;
            Vector3 position = new Vector3(bp.X, bp.Y, bp.Z + R.InteractZOffset);
            if (!Screen.IsSphereVisible(position, 0.4f)) continue;
            if (helpNear) hideHelp = true;
            if (a <= 0f || drawn >= R.InteractMaxMarkers) continue;
            PointF p = H.ViW2S(position, true);
            if (p.X <= 0f && p.Y <= 0f) continue;
            float cx = H.FromSprite(p.X);
            float cy = H.FromSprite(p.Y);
            if (a >= 0.999f) hud.DrawWorldMarker(cx, cy, name, "cross", "E", false, false, true);
            else
            {
                U.Scope scope = U.Push(a, 1f, cx, cy);
                try { hud.DrawWorldMarker(cx, cy, name, "cross", "E", false, false, true); }
                finally { scope.Dispose(); }
            }
            drawn++;
        }
        for (int s = _vspH.Count - 1; s >= 0; s--)
            if (_vspSeen[s] != frame) { _vspH.RemoveAt(s); _vspA.RemoveAt(s); _vspSeen.RemoveAt(s); }
        hud.DrawWorldBadges(player);
        hud.DrawVehiclePrompt(player, ref hideHelp);
        hud.UpdateTrunk(player, ref hideHelp);
        hud.DrawBountyPayoff(player, ref hideHelp);
        if (hideHelp)
        {
            Hud.HideComponentThisFrame(HudComponent.HelpText);
            Hud.HideComponentThisFrame(HudComponent.FloatingHelpText1);
            Hud.HideComponentThisFrame(HudComponent.FloatingHelpText2);
        }
    }
}
