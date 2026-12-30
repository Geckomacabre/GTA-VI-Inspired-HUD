

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using GTA;
using GTA.Native;
using GTA.UI;

namespace GTA6Hud
{
    internal static class Ref
    {
        public static bool BuckMeEnabled;
        public static int BuckMeRingCap;
        public static int WalletCap;
        public static float CashShowSeconds;
        public static float MoneyIconFrac;
    }

    internal static class RefColor
    {
        public static Color MoneyDisc;
    }

    internal static class Lay
    {
        public static float CanvasWidth => 1080f;

        public static float U(float refValue) { return refValue; }
    }

    internal static class Scene
    {
        public static CustomSprite Sprite(string path, SizeF size, PointF pos, Color color, float rotation, bool centered) { return null; }
    }

    internal static class PlayerCash
    {
        public static int Money => 0;
    }

    internal class Wallet
    {
        public long Bank => 0;

        public int LastTransferTick => 0;

        public int DisplayCash => 0;

        public long DisplayBank => 0;
    }

    public class GTA6Hud : Script
    {
        // ---- existing in GTA6Hud.dll ----
        private sealed class InvLine
        {
            public string Text;
            public int At;
        }

        private class CashPopup
        {
            public int Amount;
            public string Text;
            public float Age;
            public bool ToBank;
            public bool ToWallet;
        }

        private enum KitAnchor
        {
            Left,
            Centre,
            Right
        }

        private bool _wheelOpen;
        private int _servicesPump;
        private int _atStationUntil;
        private float _cashVisibleFor;
        private CustomSprite _walletIcon;
        private readonly Wallet _wallet;
        private readonly List<CashPopup> _cashPopups;
        private readonly List<InvLine> _invLines;
        private static bool _viBagSeen;
        private static int _viBagLast;

        private new ScriptSettings Settings => null;
        private string HudDir => null;

        private static float Clamp01(float v) { return v; }
        private static Color Faded(Color c, float alpha) { return c; }
        private bool KitReady() { return false; }
        private void KitText(string s, char font, float size, float x, float boxTop, float boxW, float boxH, Color c, int align, KitAnchor a = KitAnchor.Left, float track = 0f) { }
        private void DrawText(string text, float x, float y, float size, Color color, Alignment align, GTA.UI.Font font, bool outline) { }
        private void DrawKitMoneyLine(float top, string icon, int colourIndex, long amount, float ringFrac) { }
        private void DrawDisc(float canvasCX, float canvasCY, float canvasD, Color tint) { }
        private void DrawSpriteCentred(CustomSprite s, float cx, float cy, float size, Color color) { }
        private float DrawCashRow(float rowTop) { return 0f; }
        private void UpdateCashStateCore(float dt) { }
        private void InventoryNotice(string message) { }
        private void DrawFocusedWorldMarker(float x, float y, string label, string glyph, string key, bool hold = false, bool dots = false, bool enabled = true) { }
        private void DrawListDots(float x, float y, int alpha) { }
        private static int ViBagTotal(GTA6Hud hud) { return 0; }
        private static void ViBagLine(GTA6Hud hud, float top, int bag) { }
        private static CustomSprite ViBagIcon(GTA6Hud hud) { return null; }

        // ---- added ----
        private static bool _viMoneyCfg, _viRowsAlways, _viNotesOff, _viLootOff;
        private static int _viMoneyCfgAt;
        private static int _viWalletAt, _viBankAt;
        private static int _viNoteCash;
        private static long _viNoteBank;
        private static bool _viNoteSeen;
        private static Dictionary<string, int> _viNoteIcon;      // "text|at" -> 1 wallet, 2 bag
        private static Dictionary<int, string> _viLootAt;        // where a loot prompt's disc is this frame -> its icon
        private static Dictionary<string, CustomSprite> _viIcons;

        private void ViMoneyConfig()
        {
            if (_viMoneyCfg && Game.GameTime - _viMoneyCfgAt < 2000 && Game.GameTime >= _viMoneyCfgAt) return;
            _viMoneyCfg = true;
            _viMoneyCfgAt = Game.GameTime;
            try
            {
                ScriptSettings s = Settings;
                _viRowsAlways = s.GetValue("TopRight", "MoneyRowsAlways", false);
                _viNotesOff = !s.GetValue("CashPopups", "AsNotes", true);
                _viLootOff = !s.GetValue("Prompts", "LootIcons", true);
            }
            catch
            {
            }
        }

        // ---- replaced: UpdateCashState (GTA6Hud's own runs first, as UpdateCashStateCore) ----
        private void UpdateCashState(float dt)
        {
            ViMoneyConfig();
            UpdateCashStateCore(dt);
            int now = Game.GameTime;
            int money = PlayerCash.Money;
            long bank = _wallet.Bank;
            int bag = ViBagTotal(this);
            if (!_viNoteSeen)
            {
                _viNoteSeen = true;
                _viNoteCash = money;
                _viNoteBank = bank;
            }
            if (money != _viNoteCash)
            {
                int d = money - _viNoteCash;
                _viNoteCash = money;
                _viWalletAt = now == 0 ? 1 : now;
                bool atm = Environment.TickCount - _wallet.LastTransferTick <= 500;
                if (!_viNotesOff && !atm)
                {
                    // the popup GTA6Hud just made for it becomes the note
                    if (_cashPopups.Count > 0)
                    {
                        CashPopup p = _cashPopups[0];
                        if (p.Text == null && !p.ToBank && !p.ToWallet && p.Amount == d) _cashPopups.RemoveAt(0);
                    }
                    ViNote((d >= 0 ? "+ $" : "- $") + Math.Abs(d).ToString("N0", CultureInfo.InvariantCulture), 1);
                }
            }
            if (bank != _viNoteBank)
            {
                _viNoteBank = bank;
                _viBankAt = now == 0 ? 1 : now;
            }
            if (!_viBagSeen)
            {
                _viBagSeen = true;
                _viBagLast = bag;
            }
            else if (bag != _viBagLast)
            {
                if (bag > _viBagLast)
                {
                    _cashVisibleFor = Ref.CashShowSeconds;
                    if (!_viNotesOff) ViNote("+ $" + (bag - _viBagLast).ToString("N0", CultureInfo.InvariantCulture), 2);
                }
                _viBagLast = bag;
            }
            // the bag's row stays up while the bag has anything in it
            if (bag > 0 && !_viRowsAlways && _cashVisibleFor < 0.05f) _cashVisibleFor = 0.05f;
        }

        private void ViNote(string text, int icon)
        {
            InventoryNotice(text);
            if (_viNoteIcon == null) _viNoteIcon = new Dictionary<string, int>();
            if (_viNoteIcon.Count > 32) _viNoteIcon.Clear();
            _viNoteIcon[text + "|" + Game.GameTime.ToString(CultureInfo.InvariantCulture)] = icon;
        }

        // ---- added: the top-right stack's money rows ----
        private float ViCashRows(float rowTop)
        {
            ViMoneyConfig();
            bool peek = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 20) || _wheelOpen || _servicesPump != 0 || Game.GameTime < _atStationUntil;
            if (_viRowsAlways || peek) return DrawCashRow(rowTop);
            int now = Game.GameTime;
            int showMs = (int)(Ref.CashShowSeconds * 1000f);
            bool bank = Ref.BuckMeEnabled && _viBankAt != 0 && now - _viBankAt < showMs && now >= _viBankAt;
            bool wallet = _viWalletAt != 0 && now - _viWalletAt < showMs && now >= _viWalletAt;
            int bag = ViBagTotal(this);
            if (!bank && !wallet && bag <= 0) wallet = true;     // asked for by something else (a price): the wallet
            float y = rowTop * 1.6023738f;
            int rows = 0;
            if (bank)
            {
                float f = Ref.BuckMeRingCap <= 0 ? 0f : Clamp01((float)_wallet.DisplayBank / (float)Ref.BuckMeRingCap);
                DrawKitMoneyLine(y, "buckme", 0, _wallet.DisplayBank, f);
                y += 39f;
                rows++;
            }
            if (wallet)
            {
                float f2 = Ref.WalletCap <= 0 ? 0f : Clamp01((float)_wallet.DisplayCash / (float)Ref.WalletCap);
                DrawKitMoneyLine(y, "wallet", 1, _wallet.DisplayCash, f2);
                y += 39f;
                rows++;
            }
            if (bag > 0)
            {
                ViBagLine(this, y, bag);
                rows++;
            }
            float h = rows <= 0 ? 0f : 39f * (rows - 1) + 36f;
            return h / 1.6023738f;
        }

        // ---- replaced: DrawInventoryNotices (the same lines; a money note gets its icon after it) ----
        private void DrawInventoryNotices()
        {
            int now = Game.GameTime;
            for (int i = _invLines.Count - 1; i >= 0; i--)
            {
                if (now - _invLines[i].At >= 3000) _invLines.RemoveAt(i);
            }
            float right = Lay.CanvasWidth - 38f;
            float top = 410f;
            for (int j = 0; j < _invLines.Count; j++)
            {
                InvLine line = _invLines[j];
                int age = now - line.At;
                float fade = Math.Min(1f, (float)age / 180f) * Math.Min(1f, (float)(3000 - age) / 450f);
                if (fade <= 0.01f) continue;
                float y = top + (float)j * 40f;
                if (KitReady())
                {
                    KitText(line.Text, 'R', 28f, right - 900f + 1.5f, y + 1.5f, 900f, 34f, Color.FromArgb((int)(150f * fade), 0, 0, 0), 2);
                    KitText(line.Text, 'R', 28f, right - 900f, y, 900f, 34f, Color.FromArgb((int)(255f * fade), 245, 245, 245), 2);
                }
                else
                {
                    DrawText(line.Text, right, y, 14f, Color.FromArgb((int)(255f * fade), 245, 245, 245), Alignment.Right, GTA.UI.Font.ChaletLondon, true);
                }
                int icon;
                if (_viNoteIcon != null && _viNoteIcon.TryGetValue(line.Text + "|" + line.At.ToString(CultureInfo.InvariantCulture), out icon))
                {
                    const float d = 30f;
                    float cx = right + 6f + d * 0.5f, cy = y + 17f;
                    if (icon == 2)
                    {
                        CustomSprite b = ViBagIcon(this);
                        if (b != null) DrawSpriteCentred(b, cx, cy, d, Color.FromArgb((int)(255f * fade), 255, 255, 255));
                    }
                    else
                    {
                        DrawDisc(cx, cy, d, Faded(RefColor.MoneyDisc, fade));
                        if (_walletIcon != null)
                            DrawSpriteCentred(_walletIcon, cx, cy, d * Ref.MoneyIconFrac, Color.FromArgb((int)(255f * fade), 112, 214, 124));
                    }
                }
            }
        }

        // ---- added: loot prompts ----
        private void ViLootFocused(float x, float y, string label, string glyph, string key, bool hold, bool dots, bool enabled)
        {
            string item, icon;
            if (!_viLootOff && ViLootLabel(label, out item, out icon))
            {
                if (icon != null)
                {
                    if (_viLootAt == null) _viLootAt = new Dictionary<int, string>();
                    if (_viLootAt.Count > 64) _viLootAt.Clear();
                    _viLootAt[ViLootKey(x + Lay.U(42f), y)] = icon;
                }
                DrawFocusedWorldMarker(x, y, item, glyph, key, hold, icon != null || dots, enabled);
                return;
            }
            DrawFocusedWorldMarker(x, y, label, glyph, key, hold, dots, enabled);
        }

        private static int ViLootKey(float x, float y)
        {
            return (int)Math.Round(x) * 10007 + (int)Math.Round(y);
        }

        private void ViLootDots(float x, float y, int alpha)
        {
            string icon;
            if (_viLootAt == null || !_viLootAt.TryGetValue(ViLootKey(x, y), out icon))
            {
                DrawListDots(x, y, alpha);
                return;
            }
            DrawDisc(x, y, Lay.U(26f), Color.FromArgb(alpha * 90 / 255, 0, 0, 0));
            CustomSprite s = ViIcon(icon);
            if (s == null) return;
            Color tint = Color.White;
            if (icon == "431") tint = Color.FromArgb(255, 120, 220, 140);        // cash: green, as GTA VI's
            else if (icon == "586") tint = Color.FromArgb(255, 96, 226, 200);    // the stash: the bag row's teal
            else if (icon == "140") tint = Color.FromArgb(255, 120, 210, 110);   // weed
            DrawSpriteCentred(s, x, y, Lay.U(16f), Color.FromArgb(alpha, tint.R, tint.G, tint.B));
        }

        private CustomSprite ViIcon(string blip)
        {
            if (_viIcons == null) _viIcons = new Dictionary<string, CustomSprite>();
            CustomSprite s;
            if (_viIcons.TryGetValue(blip, out s)) return s;
            s = null;
            try
            {
                string path = Path.Combine(HudDir, "Minimap", "Blips", blip + ".png");
                if (File.Exists(path)) s = Scene.Sprite(path, new SizeF(1f, 1f), new PointF(0f, 0f), Color.White, 0f, true);
            }
            catch
            {
                s = null;
            }
            _viIcons[blip] = s;
            return s;
        }

        // TAKE CASH -> CASH [$], TAKE THE STASH -> STASH [bag], TAKE <drug> -> <DRUG> [pill], LOOT BODY -> LOOT
        private static bool ViLootLabel(string label, out string item, out string icon)
        {
            item = null;
            icon = null;
            if (string.IsNullOrEmpty(label)) return false;
            string l = label.Trim().ToUpperInvariant();
            if (l == "TAKE CASH" || l == "TAKE THE CASH" || l == "GRAB THE CASH" || l == "GRAB CASH" || l == "CASH")
            {
                item = "CASH";
                icon = "431";
                return true;
            }
            if (l == "TAKE THE STASH" || l == "TAKE STASH")
            {
                item = "STASH";
                icon = "586";
                return true;
            }
            if (l == "LOOT BODY")
            {
                item = "LOOT";
                return true;
            }
            if (l.StartsWith("TAKE ", StringComparison.Ordinal))
            {
                string rest = l.Substring(5).Trim();
                if (rest.StartsWith("THE ", StringComparison.Ordinal)) rest = rest.Substring(4).Trim();
                if (rest.Contains("WEED") || rest.Contains("MARIJUANA"))
                {
                    item = rest;
                    icon = "140";
                    return true;
                }
                if (rest.Contains("COCAINE") || rest.Contains("COKE") || rest.Contains("METH") || rest.Contains("HEROIN")
                    || rest.Contains("DRUG") || rest.Contains("PILL") || rest.Contains("CRACK"))
                {
                    item = rest;
                    icon = "51";
                    return true;
                }
            }
            return false;
        }
    }
}
