

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using GTA;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;
using HN = GTA6Hud;

public static class ViWheel
{
    static bool _viWheelDone;   // the patcher's marker

    // help box: the words GTA marked bold in the help message showing now (HelpText.Accept fills it)
    public static List<string> _viHbBold;

    // stats card
    static bool _viScRead;
    static bool _viScOn;
    static uint _viScHash;
    static float[] _viScVal;
    static int _viScPage;
    static int _viScPageAt;

    static Color ViTeal(int a)
    {
        return Color.FromArgb(a, 98, 255, 217);
    }

    static string ViClassOf(Weapon w)
    {
        if (w == null) return "";
        switch (w.Group)
        {
            case WeaponGroup.Pistol:
            case WeaponGroup.Stungun:
                return "SIDEARM";
            case WeaponGroup.Melee:
                return "MELEE";
            case WeaponGroup.Thrown:
                return "THROWABLE";
            case WeaponGroup.PetrolCan:
            case WeaponGroup.FireExtinguisher:
            case WeaponGroup.Parachute:
            case WeaponGroup.DigiScanner:
            case WeaponGroup.NightVision:
                return "EQUIPMENT";
            case WeaponGroup.Unarmed:
                return "";
            default:
                return "LONGARM";
        }
    }

    // ---- 1.3: the centre text ----
    public static void GTA6Hud__DrawWheelCenterLabels(H hud)
    {
        H.ViSlotOffsets();
        if (hud._wheelTab == H.WheelTab.Consumables)
        {
            hud.DrawConsumableCenter();
            return;
        }
        string text = "EMPTY";
        string text2 = "";
        Color c = HN.RefColor.WheelEmptyText;
        Color teal = ViTeal(255);
        List<H.WheelSlot> slots = hud.ActiveSlots;
        int hi = hud._highlightIndex;
        if (hi >= 0 && hi < slots.Count)
        {
            H.WheelSlot slot = slots[hi];
            text2 = slot.Label;
            Weapon current = Game.Player.Character.Weapons.Current;
            bool inHand = hud._wheelTab == H.WheelTab.Weapons && (slot.IsUnarmed
                ? (current == null || current.Hash == WeaponHash.Unarmed)
                : (slot.Weapon != null && current != null && current.Hash == slot.Weapon.Hash));
            if (slot.Category != null)
            {
                text = slot.Label;
                text2 = slot.Category;
                c = (slot.Available || slot.IsHelmet || slot.IsOutfit) ? Color.White : HN.RefColor.WheelEmptyText;
            }
            else if (slot.IsUnarmed)
            {
                text = "UNARMED";
                text2 = inHand ? "IN HAND" : (slot.Label ?? "");
                c = Color.White;
            }
            else if (slot.Weapon != null)
            {
                string name = slot.Weapon.LocalizedName;
                text = string.IsNullOrEmpty(name) ? slot.Label : name.ToUpperInvariant();
                string cls = ViClassOf(slot.Weapon);
                text2 = inHand ? "IN HAND" : (cls.Length > 0 ? cls : ((text == slot.Label) ? "" : slot.Label));
                c = teal;
            }
            else if (slot.IsOutfit)
            {
                text = hud._clothing.HasSavedOutfit ? "SAVED OUTFIT" : "SAVE OUTFIT";
                text2 = "WARDROBE";
                c = Color.White;
            }
            else if (slot.IsEquipment)
            {
                text = slot.Label;
                text2 = "EQUIPMENT";
                c = teal;
            }
            else if (slot.IsThrowables)
            {
                text = slot.Available ? slot.Label : "NO THROWABLES";
                text2 = (slot.VariationCount > 1) ? ("THROWABLE  " + (slot.VariationIndex + 1) + " OF " + slot.VariationCount) : "THROWABLE";
                c = slot.Available ? teal : HN.RefColor.WheelEmptyText;
            }
            else if (slot.Wearable != null)
            {
                text = slot.Label;
                text2 = !slot.Available ? "NONE ON THIS MODEL"
                    : (slot.On ? ("WORN  " + (slot.VariationIndex + 1) + " OF " + slot.VariationCount) : ("OFF  " + slot.VariationCount + " AVAILABLE"));
                c = slot.Available ? Color.White : HN.RefColor.WheelEmptyText;
            }
        }
        hud.KitText(text, 'C', 32f, 660f, 480.42f, 600f, 42f, c, 1, H.KitAnchor.Centre, 0f);
        if (text2.Length > 0)
            hud.KitText(text2, 'C', 26f, 660f, 520.45f, 600f, 34f, Color.FromArgb(255, 204, 204, 209), 1, H.KitAnchor.Centre, 0f);
    }

    // ---- 1.6: the stats card ----
    static void ViScLoad()
    {
        if (_viScRead) return;
        _viScRead = true;
        _viScOn = true;
        try
        {
            string dir = null;
            try { dir = Path.GetDirectoryName(new Uri(typeof(H).Assembly.CodeBase).LocalPath); }
            catch { }
            if (dir == null || !File.Exists(Path.Combine(dir, "GTA6Hud.ini"))) dir = AppDomain.CurrentDomain.BaseDirectory;
            string on = ScriptSettings.Load(Path.Combine(dir, "GTA6Hud.ini")).GetValue("GunInfo", "StatsCard", "true");
            if (on != null && (on.Trim().Equals("false", StringComparison.OrdinalIgnoreCase) || on.Trim() == "0")) _viScOn = false;
        }
        catch { }
    }

    static float ViScStat(int v)
    {
        float f = (float)Math.Round(v / 10f, 1);
        if (f < 0f) f = 0f;
        if (f > 9.9f) f = 9.9f;
        return f;
    }

    static void ViScStats(Weapon w)
    {
        uint hash = (uint)w.Hash;
        if (_viScVal != null && hash == _viScHash) return;
        if (_viScVal == null) _viScVal = new float[4];
        _viScHash = hash;
        try
        {
            WeaponHudStats stats = w.HudStats;
            _viScVal[0] = ViScStat(H.ViWeaponStat(ref stats, "Damage"));
            _viScVal[1] = ViScStat(H.ViWeaponStat(ref stats, "Accuracy"));
            _viScVal[2] = ViScStat(H.ViWeaponStat(ref stats, "Speed"));
            _viScVal[3] = ViScStat(H.ViWeaponStat(ref stats, "Range"));
        }
        catch
        {
            _viScVal[0] = 0f;
            _viScVal[1] = 0f;
            _viScVal[2] = 0f;
            _viScVal[3] = 0f;
        }
    }

    // a line of the card's text with its top at capTop (cap px high), a 1.5 px dark shadow under it
    static void ViScText(H hud, string s, char font, float cap, float x, float capTop, Color c, bool right)
    {
        float size = cap * 64f / 45f;
        float pen = x;
        if (right) pen = x - hud.KitMeasure(s, font, size, 0f);
        float baseline = capTop + cap;
        hud.KitTextAt(s, font, size, pen + 1.5f, baseline + 1.5f, Color.FromArgb(c.A * 150 / 255, 0, 0, 0), 0f);
        hud.KitTextAt(s, font, size, pen, baseline, c, 0f);
    }

    // one row: the name, the value in its dark box, the bar with the nub at frac (0-1)
    static void ViScRow(H hud, float left, float w, float top, string name, string value, float frac)
    {
        ViScText(hud, name, 'C', 17f, left + 13f, top, Color.White, false);
        float bw = 39f;
        float bx = left + w - 13f - bw;
        H.KitRect(bx, top - 5.5f, bw, 27f, Color.FromArgb(235, 33, 29, 42), H.KitAnchor.Left);
        ViScText(hud, value, 'C', 15.5f, left + w - 18f, top, Color.White, true);
        float barX = left + 13f;
        float barW = w - 26f;
        float barY = top + 25.5f;
        if (frac < 0f) frac = 0f;
        if (frac > 1f) frac = 1f;
        H.KitRect(barX, barY, barW, 12f, Color.FromArgb(77, 255, 255, 255), H.KitAnchor.Left);
        H.KitRect(barX, barY, barW * frac, 12f, Color.FromArgb(240, 253, 247, 254), H.KitAnchor.Left);
        float nx = barX + barW * frac - 3f;
        H.KitRect(nx - 1f, barY - 5.5f, 8f, 23f, Color.FromArgb(200, 20, 18, 26), H.KitAnchor.Left);
        H.KitRect(nx, barY - 4.5f, 6f, 21f, Color.FromArgb(255, 250, 250, 252), H.KitAnchor.Left);
    }

    public static void GTA6Hud__DrawGunInfoBox(H hud)
    {
        if (hud._wheelTab != H.WheelTab.Weapons) return;
        List<H.WheelSlot> slots = hud.ActiveSlots;
        int hi = hud._highlightIndex;
        if (hi < 0 || hi >= slots.Count) return;
        H.WheelSlot slot = slots[hi];
        ViScLoad();
        if (!_viScOn || !hud.KitReady() || slot.Weapon == null || slot.IsUnarmed)
        {
            if (HN.Ref.GunInfoBoxEnabled) ViOldBox(hud, slot);
            return;
        }
        Weapon w = slot.Weapon;
        ViScStats(w);
        int now = Game.GameTime;
        if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 26) && now - _viScPageAt > 150)
        {
            _viScPage = 1 - _viScPage;
            _viScPageAt = now;
            hud.PlayUiSound();
        }
        float left = H.KX(1456f, H.KitAnchor.Right);
        float width = 432f;
        float bottom = 1000f;
        float headTop = 672f;
        float bodyTop = headTop + 72f;
        // pips and R3 above the card
        float pipY = 650.5f;
        hud.DrawDisc(left + 357f, pipY, 11f, Color.FromArgb(_viScPage == 0 ? 255 : 150, 255, 255, 255));
        hud.DrawDisc(left + 377f, pipY, _viScPage == 1 ? 11f : 8f, Color.FromArgb(_viScPage == 1 ? 255 : 150, 255, 255, 255));
        hud.DrawViBadge(left + 417f, pipY, 28f, "r3", "C", true, -1f, 255, false);
        // body, header, outline
        H.KitRect(left, bodyTop, width, bottom - bodyTop, Color.FromArgb(150, 46, 44, 54), H.KitAnchor.Left);
        H.KitRect(left, headTop, width, 72f, Color.FromArgb(235, 38, 36, 48), H.KitAnchor.Left);
        Color edge = Color.FromArgb(77, 12, 10, 16);
        H.KitRect(left - 1.5f, headTop - 1.5f, width + 3f, 1.5f, edge, H.KitAnchor.Left);
        H.KitRect(left - 1.5f, bottom, width + 3f, 1.5f, edge, H.KitAnchor.Left);
        H.KitRect(left - 1.5f, headTop, 1.5f, bottom - headTop, edge, H.KitAnchor.Left);
        H.KitRect(left + width, headTop, 1.5f, bottom - headTop, edge, H.KitAnchor.Left);
        string name = w.LocalizedName;
        name = string.IsNullOrEmpty(name) || name == "NULL" ? (slot.Label ?? "") : name.ToUpperInvariant();
        string sub = ViClassOf(w);
        if (!string.IsNullOrEmpty(slot.Label) && slot.Label != name) sub = slot.Label;
        ViScText(hud, name, 'C', 15.75f, left + 14f, headTop + 14.5f, ViTeal(255), false);
        ViScText(hud, sub, 'C', 15.75f, left + 14f, headTop + 39f, Color.FromArgb(255, 189, 188, 193), false);
        float rowTop = bodyTop + 20.5f;
        if (_viScPage == 0)
        {
            string[] names = { "DAMAGE", "ACCURACY", "HANDLING", "RANGE" };
            for (int i = 0; i < 4; i++)
            {
                float v = _viScVal[i];
                ViScRow(hud, left, width, rowTop + 62f * i, names[i], v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), v / 10f);
            }
        }
        else
        {
            int clip = 0, inClip = 0, ammo = 0, max = 0;
            try
            {
                clip = w.MaxAmmoInClip;
                inClip = w.AmmoInClip;
                ammo = w.Ammo;
                max = w.MaxAmmo;
            }
            catch { }
            ViScRow(hud, left, width, rowTop, "IN THE CLIP", inClip.ToString(), clip > 0 ? (float)inClip / clip : 0f);
            ViScRow(hud, left, width, rowTop + 62f, "CARRIED", ammo.ToString(), max > 0 ? (float)ammo / max : 0f);
            ViScRow(hud, left, width, rowTop + 124f, "CLIP SIZE", clip.ToString(), clip > 0 ? 1f : 0f);
            ViScRow(hud, left, width, rowTop + 186f, "MOST CARRIED", max.ToString(), max > 0 ? 1f : 0f);
        }
    }

    // the old [GunInfo] box (Enabled = True), unchanged, for what the card doesn't cover
    static void ViOldBox(H hud, H.WheelSlot slot)
    {
        string label = slot.Label;
        string content;
        if (slot.IsUnarmed) content = "UNARMED";
        else if (slot.Weapon != null)
        {
            string localizedName = slot.Weapon.LocalizedName;
            content = string.IsNullOrEmpty(localizedName) ? slot.Label : localizedName.ToUpperInvariant();
        }
        else content = "EMPTY";
        float num = HN.Lay.U(HN.Ref.GunInfoW);
        float num2 = HN.Lay.U(HN.Ref.GunInfoH);
        float num3 = HN.Lay.RU(HN.Ref.GunInfoRight) - num;
        float num4 = HN.Lay.U(HN.Ref.GunInfoY);
        hud.Rect(num3, num4, num, num2, HN.RefColor.GunInfoBg);
        if (hud._gunInfoBg != null)
        {
            hud._gunInfoBg.Position = new PointF(H.ToSprite(num3), H.ToSprite(num4));
            hud._gunInfoBg.Size = new SizeF(H.ToSprite(num), H.ToSprite(num2));
            hud._gunInfoBg.Color = Color.FromArgb((int)(255f * H.Clamp01(HN.Ref.GunInfoBgAlpha)), 255, 255, 255);
            HN.UiFx.Draw(hud._gunInfoBg);
        }
        float num5 = HN.Ref.GunInfoNameCap + HN.Ref.GunInfoLineGap + HN.Ref.GunInfoSubCap;
        float num6 = HN.Ref.GunInfoY + (HN.Ref.GunInfoH - num5) / 2f;
        float refCapTop = num6 + HN.Ref.GunInfoNameCap + HN.Ref.GunInfoLineGap;
        float canvasX = num3 + HN.Lay.U(HN.Ref.GunInfoPadX);
        hud.DrawText(content, canvasX, hud.TextTopU(num6, HN.Ref.GunInfoNameCap), HN.Ref.GunInfoNameCap, HN.RefColor.GunInfoName, Alignment.Left);
        hud.DrawText(label, canvasX, hud.TextTopU(refCapTop, HN.Ref.GunInfoSubCap), HN.Ref.GunInfoSubCap, HN.RefColor.GunInfoSub, Alignment.Left);
    }

    // ---- help box: GTA's ~h~ words ----
    // All in here: this body goes into HelpText, which may call its own Clean but not GTA6Hud's private methods.
    public static void HelpText__Accept(HN.HelpText self, string label)
    {
        self._match = label;
        string raw = Game.GetLocalizedString(label);
        self._text = HN.HelpText.Clean(raw);
        // the words between ~h~ and the next ~h~ / ~s~, cleaned the way the text is, without punctuation round them
        var words = new List<string>();
        int at = 0;
        while (!string.IsNullOrEmpty(raw) && at < raw.Length)
        {
            int i = raw.IndexOf("~h~", at, StringComparison.Ordinal);
            if (i < 0) break;
            int s = i + 3;
            int j = raw.IndexOf('~', s);
            string part = j < 0 ? raw.Substring(s) : raw.Substring(s, j - s);
            string clean = HN.HelpText.Clean(part);
            if (!string.IsNullOrEmpty(clean))
            {
                string[] ws = clean.Split(' ');
                for (int k = 0; k < ws.Length; k++)
                {
                    string w = ws[k];
                    int a = 0, b = w.Length;
                    while (a < b && ".,:;!?()[]\"'".IndexOf(w[a]) >= 0) a++;
                    while (b > a && ".,:;!?()[]\"'".IndexOf(w[b - 1]) >= 0) b--;
                    if (b > a) words.Add(w.Substring(a, b - a));
                }
            }
            if (j < 0) break;
            if (j + 3 <= raw.Length && (string.CompareOrdinal(raw, j, "~h~", 0, 3) == 0 || string.CompareOrdinal(raw, j, "~s~", 0, 3) == 0)) at = j + 3;
            else at = j + 1;
        }
        _viHbBold = words;
        self._seen.Remove(label);
        self._seen.Insert(0, label);
        while (self._seen.Count > HN.Ref.HelpTextRecentMax)
        {
            self._seen.RemoveAt(self._seen.Count - 1);
        }
    }

    // a word without the punctuation round it
    static string ViWordCore(string w)
    {
        int a = 0, b = w.Length;
        while (a < b && ".,:;!?()[]\"'".IndexOf(w[a]) >= 0) a++;
        while (b > a && ".,:;!?()[]\"'".IndexOf(w[b - 1]) >= 0) b--;
        return w.Substring(a, b - a);
    }

    static bool ViHbIsBold(string word, bool useMarks)
    {
        string core = ViWordCore(word);
        if (core.Length == 0) return false;
        if (useMarks)
        {
            for (int i = 0; i < _viHbBold.Count; i++)
                if (string.Equals(_viHbBold[i], core, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        string key = HN.Ref.HelpContextButton;
        return !string.IsNullOrEmpty(key) && core == key;
    }

    static bool ViHbMarks(H hud)
    {
        return _viHbBold != null && _viHbBold.Count > 0 && hud._help.Active;
    }

    static bool ViHbAnyBold(string line, bool useMarks)
    {
        string[] ws = line.Split(' ');
        for (int i = 0; i < ws.Length; i++) if (ViHbIsBold(ws[i], useMarks)) return true;
        return false;
    }

    public static float GTA6Hud__ViHbMeasure(H hud, string line)
    {
        bool marks = ViHbMarks(hud);
        if (!ViHbAnyBold(line, marks)) return hud.KitMeasure(line, 'R', 24f, 0f);
        string[] ws = line.Split(' ');
        float space = hud.KitMeasure(" ", 'R', 24f, 0f);
        float x = 0f;
        for (int i = 0; i < ws.Length; i++)
        {
            if (i > 0) x += space;
            x += hud.KitMeasure(ws[i], ViHbIsBold(ws[i], marks) ? 'B' : 'R', 24f, 0f);
        }
        return x;
    }

    public static void GTA6Hud__ViHelpDraw()
    {
        H hud = H._viHbHud;
        List<string> lines = H._viHbLines;
        if (hud == null || lines == null) return;
        float w = H._viHbW + 36f;
        float h = 22f + 30f * (float)lines.Count;
        const float cap = 24f;
        float u = cap / 463f;
        hud.PmTexUvAt("hud_tooltip", 32f, 288.35f, cap, h, Color.White, 0f, 0f, u, 1f);
        if (w > cap * 2f) hud.PmTexUvAt("hud_tooltip", 32f + cap, 288.35f, w - cap * 2f, h, Color.White, u, 0f, 1f - u, 1f);
        hud.PmTexUvAt("hud_tooltip", 32f + w - cap, 288.35f, cap, h, Color.White, 1f - u, 0f, 1f, 1f);
        bool marks = ViHbMarks(hud);
        float space = hud.KitMeasure(" ", 'R', 24f, 0f);
        for (int i = 0; i < lines.Count; i++)
        {
            float top = 299.35f + 30f * (float)i;
            if (!ViHbAnyBold(lines[i], marks))
            {
                hud.KitText(lines[i], 'R', 24f, 50f, top, 408f, 30f, Color.White, 0, H.KitAnchor.Left, 0f);
                continue;
            }
            string[] ws = lines[i].Split(' ');
            float x = 50f;
            for (int k = 0; k < ws.Length; k++)
            {
                if (k > 0) x += space;
                char f = ViHbIsBold(ws[k], marks) ? 'B' : 'R';
                if (ws[k].Length > 0) hud.KitText(ws[k], f, 24f, x, top, 408f, 30f, Color.White, 0, H.KitAnchor.Left, 0f);
                x += hud.KitMeasure(ws[k], f, 24f, 0f);
            }
        }
    }
}
