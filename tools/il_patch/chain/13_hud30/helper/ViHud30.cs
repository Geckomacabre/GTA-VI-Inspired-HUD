

using System;
using System.Drawing;
using System.Globalization;
using GTA;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;

public static class ViHud30
{
    public static bool _viHud30Done;          // the patcher's marker
    public static int ViCardRightUntil;       // set by ViExtras' radio menu: the card on the right until this GameTime

    static bool _vh30Cfg;
    static int _vh30CfgAt;
    static float _vh30StarSize, _vh30RegShare;
    static bool _vh30Motion;
    static int _vh30LastN, _vh30SeenAt, _vh30ShowAt, _vh30NewAt, _vh30NewIdx;
    static bool _vh30Right;

    static float ViH30F(H hud, string section, string key, float def)
    {
        try
        {
            string s = hud.Settings.GetValue(section, key, def.ToString(CultureInfo.InvariantCulture));
            float v;
            if (s != null && (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)
                || float.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                && !float.IsNaN(v) && !float.IsInfinity(v))
                return v;
        }
        catch
        {
        }
        return def;
    }

    // Read again every 2 s, as GTA6Hud's own settings are, so F10 picks a change up.
    static void ViH30Cfg(H hud)
    {
        int now = Environment.TickCount;
        if (_vh30Cfg && (uint)(now - _vh30CfgAt) < 2000u) return;
        _vh30Cfg = true;
        _vh30CfgAt = now;
        _vh30StarSize = ViH30F(hud, "TopRight", "ViStarSize", 26f);
        if (_vh30StarSize < 8f) _vh30StarSize = 8f;
        if (_vh30StarSize > 40f) _vh30StarSize = 40f;
        _vh30Motion = true;
        try
        {
            _vh30Motion = hud.Settings.GetValue("TopRight", "StarMotion", true);
        }
        catch
        {
        }
        _vh30RegShare = ViH30F(hud, "Fence", "RegisterShare", 0.5f);
        if (_vh30RegShare < 0f) _vh30RegShare = 0f;
        if (_vh30RegShare > 5f) _vh30RegShare = 5f;
    }

    // ---------------------------------------------------------------- 1. the wanted stars

    public static void GTA6Hud__ViStarsRow(H hud, float rowTop, Wanted wanted, int heat)
    {
        int look = H._viStarLook;
        if (look <= 0 || !hud.KitReady())
        {
            if (wanted.WantedLevel > 0) hud.DrawWantedStars(rowTop, wanted);
            return;
        }
        ViH30Cfg(hud);
        int n = wanted.WantedLevel > 0 ? hud.DisplayedWantedLevel(wanted) : heat;
        string tex = null;
        Color c = Color.White;
        switch (look)
        {
            case 1:
                tex = "hud_star_filled";
                break;
            case 2:
                tex = "hud_star_searching";
                break;
            case 3:
                tex = "hud_star_filled";
                c = Color.FromArgb(255, 150, 150, 158);
                break;
            case 4:
                tex = "hud_star_filled";
                c = Color.FromArgb(255, 100, 12, 28);
                break;
            case 5:
                tex = "hud_star_searching";
                c = Color.FromArgb(255, 150, 24, 40);
                break;
            case 7:
                tex = "hud_star_searching";
                c = Color.FromArgb(255, 150, 150, 158);
                break;
        }

        // the motion: the row is "shown" again after 0.4 s without being drawn; a new star is one more than last time
        int now = Game.GameTime;
        if ((uint)(now - _vh30SeenAt) > 400u) _vh30ShowAt = now;
        _vh30SeenAt = now;
        if (n > _vh30LastN && (uint)(now - _vh30ShowAt) > 50u)
        {
            _vh30NewAt = now;
            _vh30NewIdx = n - 1;
        }
        _vh30LastN = n;
        float slide = 1f;
        float shakeT = 1f;
        if (_vh30Motion)
        {
            float t = (now - _vh30ShowAt) / 330f;
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            float u = 1f - t;
            slide = 1f - u * u * u;                       // GTA VI's strong ease-out
            shakeT = (now - _vh30NewAt) / 330f;
        }

        float size = _vh30StarSize;
        float cy = rowTop * 1.6023738f + 14f;             // the 28 px box's centre, as before
        float right = H.KX(1890f, H.KitAnchor.Right);
        for (int i = 0; i < 6; i++)
        {
            float cx = right - 14f - 36f * i;
            cx += (1f - slide) * 36f * i;                  // from the right-hand slot into its own
            if (i == _vh30NewIdx && shakeT >= 0f && shakeT < 1f)
                cx += (float)Math.Sin(shakeT * Math.PI * 6.0) * 3f * (1f - shakeT);
            if (tex != null && i < n)
                hud.PmTexAt(tex, cx - size * 0.5f, cy - size * 0.5f, size, size, c);
            else
                hud.PmTexAt("hud_star_empty", cx - size * 0.5f, cy - size * 0.5f, size, size, Color.White);
        }
    }

    // ---------------------------------------------------------------- 2. the notes on the right

    public static void GTA6Hud__DrawInventoryNotices(H hud)
    {
        int now = Game.GameTime;
        for (int k = hud._invLines.Count - 1; k >= 0; k--)
        {
            if (now - hud._invLines[k].At >= 3000) hud._invLines.RemoveAt(k);
        }
        float right = GTA6Hud.Lay.CanvasWidth - 38f;
        float top = 410f;
        for (int i = 0; i < hud._invLines.Count; i++)
        {
            H.InvLine line = hud._invLines[i];
            int age = now - line.At;
            float a = Math.Min(1f, age / 200f) * Math.Min(1f, (3000 - age) / 200f);   // the HUD fade, 0.2 s each way (1c2a4000.psin)
            if (a <= 0.01f) continue;
            float s = Math.Min(1f, age / 200f);
            float u = 1f - s;
            float x = right + 20f * u * u * u;             // in from 20 px to the right
            float y = top + i * 40f;
            if (hud.KitReady())
            {
                hud.KitText(line.Text, 'R', 28f, x - 900f + 1.5f, y + 1.5f, 900f, 34f, Color.FromArgb((int)(150f * a), 0, 0, 0), 2, H.KitAnchor.Left, 0f);
                hud.KitText(line.Text, 'R', 28f, x - 900f, y, 900f, 34f, Color.FromArgb((int)(255f * a), 245, 245, 245), 2, H.KitAnchor.Left, 0f);
            }
            else
            {
                hud.DrawText(line.Text, x, y, 14f, Color.FromArgb((int)(255f * a), 245, 245, 245), Alignment.Right, GTA.UI.Font.ChaletLondon, true);
            }
            if (H._viNoteIcon == null) continue;
            string key = line.Text + "|" + line.At.ToString(CultureInfo.InvariantCulture);
            if (!H._viNoteIcon.ContainsKey(key)) continue;
            int icon = H._viNoteIcon[key];
            float ix = x + 6f + 15f;
            float iy = y + 17f;
            if (icon == 2)
            {
                CustomSprite bag = H.ViBagIcon(hud);
                if (bag != null) hud.DrawSpriteCentred(bag, ix, iy, 30f, Color.FromArgb((int)(255f * a), 255, 255, 255));
            }
            else
            {
                hud.DrawDisc(ix, iy, 30f, H.Faded(GTA6Hud.RefColor.MoneyDisc, a));
                if (hud._walletIcon != null)
                    hud.DrawSpriteCentred(hud._walletIcon, ix, iy, 30f * GTA6Hud.Ref.MoneyIconFrac, Color.FromArgb((int)(255f * a), 112, 214, 124));
            }
        }
    }

    // ---------------------------------------------------------------- 3. the vehicle status rings

    public static void GTA6Hud__DrawKitGauge(H hud, float cx, float cy, float fraction, string icon, float iw, float ih, Color colour)
    {
        hud.PmTexAt("hud_gauge_bg", cx - 17f, cy - 17f, 34f, 34f, Color.White);
        if (fraction > 0.001f)
        {
            float f = fraction > 1f ? 1f : fraction;
            CustomSprite fill = hud.GaugeFill((int)Math.Round(f * 48f));
            if (fill != null) hud.DrawSpriteCentred(fill, cx, cy, 30f, colour);
        }
        hud.PmTexAt(icon, cx - iw * 0.5f, cy - ih * 0.5f, iw, ih, colour);
    }

    // ---------------------------------------------------------------- 4. the card on the right with the radio open

    public static void ViCore__DrawVehicleCard(H hud, Ped player) { }

    public static void GTA6Hud__DrawVehicleCard(H hud, Ped player)
    {
        int until = ViCardRightUntil;
        int now = Game.GameTime;
        _vh30Right = until != 0 && now < until && until - now < 10000;
        try
        {
            ViCore__DrawVehicleCard(hud, player);
        }
        finally
        {
            _vh30Right = false;
        }
    }

    public static float ViCore__KitStackLeft(H hud) { return 0f; }

    public static float GTA6Hud__KitStackLeft(H hud)
    {
        float left = ViCore__KitStackLeft(hud);
        if (!_vh30Right) return left;
        return GTA6Hud.Lay.CanvasWidth - left - hud.KitStackWidth();   // mirrored: the same margin on the right
    }

    // ---------------------------------------------------------------- 5. what registering costs

    static void ViH30RegCost(H hud, H.CarProfile p)
    {
        if (p == null) return;
        ViH30Cfg(hud);
        if (_vh30RegShare <= 0f)
        {
            p.RegisterCost = (int)(p.FenceValue * GTA6Hud.Ref.WainkRegisterMultiplier);
            return;
        }
        H.ViCfCfg(hud);
        float price = p.FenceValue * H._vcfCut;
        if (H._vcfMax > 0 && price > H._vcfMax) price = H._vcfMax;
        int cost = (int)Math.Round(price * _vh30RegShare / 10f) * 10;
        p.RegisterCost = Math.Max(0, cost);
    }

    public static void ViCore__RegisterCar(H hud, Vehicle car, H.CarProfile p) { }

    public static void GTA6Hud__RegisterCar(H hud, Vehicle car, H.CarProfile p)
    {
        ViH30RegCost(hud, p);
        ViCore__RegisterCar(hud, car, p);
    }

    public static void ViCore__DrawFencePanel(H hud, Vehicle car, H.CarProfile p, int pay) { }

    public static void GTA6Hud__DrawFencePanel(H hud, Vehicle car, H.CarProfile p, int pay)
    {
        ViH30RegCost(hud, p);
        ViCore__DrawFencePanel(hud, car, p, pay);
    }
}
