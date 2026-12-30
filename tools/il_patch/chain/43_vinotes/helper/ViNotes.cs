

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using GTA;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;
using HN = GTA6Hud;

public static class ViNotes
{
    static bool _viNotesDone;   // the patcher's marker

    // side notes: the list (read once) and the notes waiting for the next draw
    static bool _viSnRead;
    static Dictionary<string, int> _viSnWhole;
    static List<string> _viSnStart;
    static List<int> _viSnStartIcon;
    static List<string> _viSnEnd;
    static List<int> _viSnEndIcon;
    static List<string> _viSnQueue;
    static List<int> _viSnQueueIcon;

    // the help box being drawn (EchoMark replays ViHelpDraw)
    static H _viHbHud;
    static List<string> _viHbLines;
    static float _viHbW;

    // ---- side notes ----
    static int ViSnIcon(string name)
    {
        string n = name.Trim().ToLowerInvariant();
        if (n == "wallet") return 1;
        if (n == "bag") return 2;
        if (n == "health") return 3;
        if (n == "engine") return 4;
        if (n == "fuel") return 5;
        return 0;
    }

    static void ViSnLoad()
    {
        if (_viSnRead) return;
        _viSnRead = true;
        try
        {
            string dir = null;
            try { dir = Path.GetDirectoryName(new Uri(typeof(H).Assembly.CodeBase).LocalPath); }
            catch { }
            if (dir == null || !File.Exists(Path.Combine(dir, "GTA6Hud.ini"))) dir = AppDomain.CurrentDomain.BaseDirectory;
            string on = ScriptSettings.Load(Path.Combine(dir, "GTA6Hud.ini")).GetValue("Notifications", "SideNotes", "true");
            if (on != null && (on.Trim().Equals("false", StringComparison.OrdinalIgnoreCase) || on.Trim() == "0")) return;
            string path = Path.Combine(Path.Combine(Path.Combine(dir, "Hud"), "Data"), "sidenotes.txt");
            if (!File.Exists(path)) return;
            var whole = new Dictionary<string, int>();
            var start = new List<string>();
            var startIcon = new List<int>();
            var end = new List<string>();
            var endIcon = new List<int>();
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length < 2) continue;
                char c = line[0];
                if (c != '=' && c != '^' && c != '$') continue;
                string body = line.Substring(1);
                int icon = 0;
                int bar = body.LastIndexOf('|');
                if (bar >= 0)
                {
                    icon = ViSnIcon(body.Substring(bar + 1));
                    body = body.Substring(0, bar);
                }
                body = H.ViQfPlain(body);
                if (c == '^') body = body.TrimStart();
                if (body.Length == 0) continue;
                if (c == '=') whole[body] = icon;
                else if (c == '^') { start.Add(body); startIcon.Add(icon); }
                else { end.Add(body); endIcon.Add(icon); }
            }
            _viSnQueue = new List<string>();
            _viSnQueueIcon = new List<int>();
            _viSnStart = start;
            _viSnStartIcon = startIcon;
            _viSnEnd = end;
            _viSnEndIcon = endIcon;
            _viSnWhole = whole;
        }
        catch { }
    }

    // True when the message is a side note: it is queued for the notes on the right and isn't for the feed.
    // Also called by ViExtras (Core\SideNotes.cs) by reflection.
    static bool ViSnTake(string message)
    {
        if (string.IsNullOrEmpty(message)) return false;
        ViSnLoad();
        if (_viSnWhole == null) return false;
        string text = H.ViQfPlain(message);
        int icon = -1;
        if (_viSnWhole.ContainsKey(text)) icon = _viSnWhole[text];   // no TryGetValue: the patcher can't import its out !1
        else
        {
            for (int i = 0; i < _viSnStart.Count && icon < 0; i++)
                if (text.StartsWith(_viSnStart[i], StringComparison.Ordinal)) icon = _viSnStartIcon[i];
            for (int i = 0; i < _viSnEnd.Count && icon < 0; i++)
                if (text.EndsWith(_viSnEnd[i], StringComparison.Ordinal)) icon = _viSnEndIcon[i];
        }
        if (icon < 0) return false;
        lock (H._pendingLock)
        {
            if (_viSnQueue.Count < 8)
            {
                _viSnQueue.Add(text);
                _viSnQueueIcon.Add(icon);
            }
        }
        return true;
    }

    public static void GTA6Hud__Notify(string message)
    {
        if (H.ViQfCut(message)) return;
        if (ViSnTake(message)) return;
        H.NotifyCore(message);
    }

    static void ViSnDrain(H hud)
    {
        if (_viSnQueue == null) return;
        lock (H._pendingLock)
        {
            for (int i = 0; i < _viSnQueue.Count; i++)
            {
                string t = H.ViTr(_viSnQueue[i]);
                if (_viSnQueueIcon[i] > 0) hud.ViNote(t, _viSnQueueIcon[i]);
                else hud.InventoryNotice(t);
            }
            _viSnQueue.Clear();
            _viSnQueueIcon.Clear();
        }
    }

    public static void GTA6Hud__DrawInventoryNoticesCore(H hud)
    {
        ViSnDrain(hud);
        int gameTime = Game.GameTime;
        for (int k = hud._invLines.Count - 1; k >= 0; k--)
        {
            if (gameTime - hud._invLines[k].At >= 3000) hud._invLines.RemoveAt(k);
        }
        float right = HN.Lay.CanvasWidth - 38f;
        float top = 410f;
        for (int i = 0; i < hud._invLines.Count; i++)
        {
            H.InvLine line = hud._invLines[i];
            int age = gameTime - line.At;
            float a = Math.Min(1f, (float)age / 200f) * Math.Min(1f, (float)(3000 - age) / 200f);
            if (a <= 0.01f) continue;
            float inT = Math.Min(1f, (float)age / 200f);
            float k3 = 1f - inT;
            float x = right + 20f * k3 * k3 * k3;
            float y = top + (float)i * 40f;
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
            string key = line.Text + "|" + line.At.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!H._viNoteIcon.ContainsKey(key)) continue;
            int icon = H._viNoteIcon[key];
            float cx = x + 6f + 15f;
            float cy = y + 17f;
            Color white = Color.FromArgb((int)(255f * a), 255, 255, 255);
            if (icon == 2)
            {
                CustomSprite s = H.ViBagIcon(hud);
                if (s != null) hud.DrawSpriteCentred(s, cx, cy, 30f, white);
            }
            else if (icon == 3)
            {
                if (hud.KitReady()) hud.PmTexAt("hud_bar_health", cx - 13f, cy - 13f, 26f, 26f, white);
            }
            else if (icon == 4)
            {
                if (hud.KitReady()) hud.PmTexAt("hud_gauge_engine", cx - 13f, cy - 8.4f, 26f, 16.8f, white);
            }
            else if (icon == 5)
            {
                if (hud.KitReady()) hud.PmTexAt("hud_gauge_fuel", cx - 11.2f, cy - 12f, 22.4f, 24f, white);
            }
            else
            {
                hud.DrawDisc(cx, cy, 30f, H.Faded(HN.RefColor.MoneyDisc, a));
                if (hud._walletIcon != null)
                    hud.DrawSpriteCentred(hud._walletIcon, cx, cy, 30f * HN.Ref.MoneyIconFrac, Color.FromArgb((int)(255f * a), 112, 214, 124));
            }
        }
    }

    // ---- #9: the rows that matter ----
    public static float GTA6Hud__ViCashRows(H hud, float rowTop)
    {
        hud.ViMoneyConfig();
        bool held = GTA.Native.Function.Call<bool>(GTA.Native.Hash.IS_DISABLED_CONTROL_PRESSED, 0, 20) || hud._wheelOpen || hud._servicesPump != 0
            || Game.GameTime < hud._atStationUntil;
        if (H._viRowsAlways || held) return hud.DrawCashRow(rowTop);
        int now = Game.GameTime;
        int showMs = (int)(HN.Ref.CashShowSeconds * 1000f);
        bool bank = HN.Ref.BuckMeEnabled && H._viBankAt != 0 && now - H._viBankAt < showMs && now >= H._viBankAt;
        bool wallet = H._viWalletAt != 0 && now - H._viWalletAt < showMs && now >= H._viWalletAt;
        int bag = H.ViBagTotal(hud);
        if (!bank && !wallet && bag <= 0) wallet = true;
        float y = rowTop * 1.6023738f;
        int rows = 0;
        if (bank)
        {
            float ringFrac = (HN.Ref.BuckMeRingCap <= 0) ? 0f : H.Clamp01((float)hud._wallet.DisplayBank / (float)HN.Ref.BuckMeRingCap);
            hud.DrawKitMoneyLine(y, "buckme", 0, hud._wallet.DisplayBank, ringFrac);
            y += 38.1f;
            rows++;
        }
        if (wallet)
        {
            float ringFrac2 = (HN.Ref.WalletCap <= 0) ? 0f : H.Clamp01((float)hud._wallet.DisplayCash / (float)HN.Ref.WalletCap);
            hud.DrawKitMoneyLine(y, "wallet", 1, hud._wallet.DisplayCash, ringFrac2);
            y += 38.1f;
            rows++;
        }
        if (bag > 0)
        {
            H.ViBagLine(hud, y, bag);
            rows++;
        }
        return ((rows <= 0) ? 0f : (38.1f * (float)(rows - 1) + 34f)) / 1.6023738f;
    }

    // ---- #13: the help box ----
    // the line split round the context key: before, key, after (key empty when the line hasn't it as a word)
    static void ViHbSplit(string line, out string pre, out string key, out string post)
    {
        pre = line;
        key = "";
        post = "";
        string k = HN.Ref.HelpContextButton;
        if (string.IsNullOrEmpty(k)) return;
        int at = 0;
        while (at <= line.Length - k.Length)
        {
            int i = line.IndexOf(k, at, StringComparison.Ordinal);
            if (i < 0) return;
            int j = i + k.Length;
            bool startOk = i == 0 || line[i - 1] == ' ' || line[i - 1] == '(' || line[i - 1] == '[';
            bool endOk = j == line.Length || line[j] == ' ' || line[j] == ')' || line[j] == ']' || line[j] == '.' || line[j] == ',' || line[j] == ':';
            if (startOk && endOk)
            {
                pre = line.Substring(0, i);
                key = k;
                post = line.Substring(j);
                return;
            }
            at = i + 1;
        }
    }

    static float ViHbMeasure(H hud, string line)
    {
        string pre, key, post;
        ViHbSplit(line, out pre, out key, out post);
        if (key.Length == 0) return hud.KitMeasure(line, 'R', 24f, 0f);
        return hud.KitMeasure(pre, 'R', 24f, 0f) + hud.KitMeasure(key, 'B', 24f, 0f) + hud.KitMeasure(post, 'R', 24f, 0f);
    }

    static void ViHelpDraw()
    {
        H hud = _viHbHud;
        List<string> lines = _viHbLines;
        if (hud == null || lines == null) return;
        float w = _viHbW + 36f;
        float h = 22f + 30f * (float)lines.Count;
        // 3-slice: 24 px ends from the art's own ends, the middle stretched
        const float cap = 24f;
        float u = cap / 463f;
        hud.PmTexUvAt("hud_tooltip", 32f, 288.35f, cap, h, Color.White, 0f, 0f, u, 1f);
        if (w > cap * 2f) hud.PmTexUvAt("hud_tooltip", 32f + cap, 288.35f, w - cap * 2f, h, Color.White, u, 0f, 1f - u, 1f);
        hud.PmTexUvAt("hud_tooltip", 32f + w - cap, 288.35f, cap, h, Color.White, 1f - u, 0f, 1f, 1f);
        for (int i = 0; i < lines.Count; i++)
        {
            float top = 299.35f + 30f * (float)i;
            string pre, key, post;
            ViHbSplit(lines[i], out pre, out key, out post);
            if (key.Length == 0)
            {
                hud.KitText(lines[i], 'R', 24f, 50f, top, 408f, 30f, Color.White, 0, H.KitAnchor.Left, 0f);
                continue;
            }
            float x = 50f;
            if (pre.Length > 0)
            {
                hud.KitText(pre, 'R', 24f, x, top, 408f, 30f, Color.White, 0, H.KitAnchor.Left, 0f);
                x += hud.KitMeasure(pre, 'R', 24f, 0f);
            }
            hud.KitText(key, 'B', 24f, x, top, 408f, 30f, Color.White, 0, H.KitAnchor.Left, 0f);
            x += hud.KitMeasure(key, 'B', 24f, 0f);
            if (post.Length > 0) hud.KitText(post, 'R', 24f, x, top, 408f, 30f, Color.White, 0, H.KitAnchor.Left, 0f);
        }
    }

    public static void GTA6Hud__UpdateAndDrawHelpTextCore(H hud)
    {
        if (!HN.Ref.HelpTextEnabled) return;
        hud._help.Update();
        string text = (hud._help.Active && !string.IsNullOrEmpty(hud._help.Text)) ? hud._help.Text : ((Game.GameTime < hud._tipUntil) ? hud._tipText : null);
        if (string.IsNullOrEmpty(text)) return;
        Hud.HideComponentThisFrame(HudComponent.HelpText);
        if (H.ViHelpInWorld(hud, text)) return;
        GTA.UI.Font notifyFont = (GTA.UI.Font)HN.Ref.NotifyFont;
        float maxCanvasW = HN.Lay.U(HN.Ref.NotifyW - HN.Ref.NotifyPadX * 2f);
        List<string> list = hud.KitReady() ? hud.KitWrap(text, 'R', 24f, 408f) : hud.WrapText(text, HN.Ref.NotifyCapHeight, notifyFont, maxCanvasW);
        if (list.Count == 0) return;
        if (hud._helpSfxText != text)
        {
            hud._helpSfxText = text;
            hud.PlayUiSound();
        }
        if (hud.KitReady())
        {
            float widest = 0f;
            for (int i = 0; i < list.Count; i++) widest = Math.Max(widest, ViHbMeasure(hud, list[i]));
            _viHbHud = hud;
            _viHbLines = list;
            _viHbW = Math.Min(408f, widest);
            Action action = new Action(ViHelpDraw);   // explicit: a method group would be cached in a <>O class
            float arrive = hud.Arrive("help:" + text);
            using (HN.UiFx.Push(arrive, 1f, 32f, 288.35f, -16f * (1f - arrive)))
            {
                action();
            }
            hud.EchoMark("help:" + text, 32f, 288.35f, action);
            return;
        }
        float pitch = HN.Ref.NotifyCapHeight + HN.Ref.NotifyLineGap;
        float refValue = HN.Ref.NotifyPadY * 2f + (float)list.Count * HN.Ref.NotifyCapHeight + (float)(list.Count - 1) * HN.Ref.NotifyLineGap;
        float x = HN.Lay.U(HN.Ref.HelpTextX);
        float y = HN.Lay.U(HN.Ref.HelpTextTop);
        hud.RoundPanel(x, y, HN.Lay.U(HN.Ref.NotifyW), HN.Lay.U(refValue), HN.Lay.U(HN.Ref.NotifyCornerRadius), HN.RefColor.NotifyBg);
        float lineTop = HN.Ref.HelpTextTop + HN.Ref.NotifyPadY;
        for (int i = 0; i < list.Count; i++)
        {
            hud.DrawText(list[i], HN.Lay.U(HN.Ref.HelpTextX + HN.Ref.NotifyPadX), hud.TextTopU(lineTop, HN.Ref.NotifyCapHeight), HN.Ref.NotifyCapHeight,
                HN.RefColor.NotifyText, Alignment.Left, notifyFont);
            lineTop += pitch;
        }
    }
}
