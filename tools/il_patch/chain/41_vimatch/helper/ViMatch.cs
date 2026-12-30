

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using GTA;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;
using HN = GTA6Hud;

public static class ViMatch
{
    static bool _viMatchDone;   // the patcher's marker

    // #10: the count-up, per money line (0 BuckMe, 1 wallet, 2-3 spare)
    static long[] _viCuTarget;
    static long[] _viCuFrom;
    static int[] _viCuAt;
    static bool[] _viCuSeen;

    // ---- #4 ----
    public static float GTA6Hud__ViPgGap(float v)
    {
        H._viPromptGapDone = true;
        H.ViPdRead();
        float s = H._viPromptScale;
        float g = (s < 0.5f || s > 1.5f) ? v : v / (float)Math.Sqrt(s);
        float k = 0.841f;
        if (v == 42f) k = 0.78f;
        else if (v == 64f) k = 0.882f;
        return g * k;
    }

    // ---- #9 / #10 ----
    static long ViCountUp(int idx, long amount)
    {
        if (idx < 0 || idx > 3) return amount;
        if (_viCuTarget == null)
        {
            _viCuTarget = new long[4];
            _viCuFrom = new long[4];
            _viCuAt = new int[4];
            _viCuSeen = new bool[4];
        }
        int now = Game.GameTime;
        if (!_viCuSeen[idx])
        {
            _viCuSeen[idx] = true;
            _viCuTarget[idx] = amount;
            _viCuFrom[idx] = amount;
            _viCuAt[idx] = now - 1000;
            return amount;
        }
        if (amount != _viCuTarget[idx])
        {
            _viCuFrom[idx] = ViCountShown(idx, now);
            _viCuTarget[idx] = amount;
            _viCuAt[idx] = now;
        }
        return ViCountShown(idx, now);
    }

    static long ViCountShown(int idx, int now)
    {
        int dt = now - _viCuAt[idx];
        if (dt < 0 || dt >= 500) return _viCuTarget[idx];
        if (dt < 170) return _viCuFrom[idx];
        double f = (dt - 170) / 330.0;
        return _viCuFrom[idx] + (long)Math.Round((_viCuTarget[idx] - _viCuFrom[idx]) * f);
    }

    public static void GTA6Hud__DrawKitMoneyLine(H hud, float top, string icon, int colourIndex, long amount, float ringFrac)
    {
        if (!hud.KitReady()) return;
        float num = H.KX(1856f, H.KitAnchor.Right);
        float cx = num + 17f;
        float cy = top + 17f;
        H.ViMoneyTex(hud, "hud_money_" + icon, num, top, 34f, 34f, Color.White, H.ViMoneyIcon(amount));
        Color[] array = hud.KitColors("money_fg");
        if (H.ViMoneyRing(ringFrac) > 0.001f && array.Length > colourIndex)
        {
            CustomSprite s = hud.GaugeFill((int)Math.Round(H.Clamp01(H.ViMoneyRing(ringFrac)) * 48f));
            if (s != null) hud.DrawSpriteCentred(s, cx, cy, 34f, array[colourIndex]);
        }
        float cap = 12.2f;
        long shown = ViCountUp(colourIndex, amount);
        hud.DrawText("$" + shown.ToString("N0", CultureInfo.InvariantCulture), num - 10f,
            hud.TextTopU(top / 1.6023738f + (21.218628f - cap) / 2f, cap), cap, H.ViMoneyText(255, 228, 228, 228),
            Alignment.Right, GTA.UI.Font.Pricedown, true);
    }

    public static float GTA6Hud__DrawCashRow(H hud, float rowTop)
    {
        float num = rowTop * 1.6023738f;
        float num2 = 0f;
        if (HN.Ref.BuckMeEnabled)
        {
            float ringFrac = (HN.Ref.BuckMeRingCap <= 0) ? 0f : H.Clamp01((float)hud._wallet.DisplayBank / (float)HN.Ref.BuckMeRingCap);
            hud.DrawKitMoneyLine(num, "buckme", 0, hud._wallet.DisplayBank, ringFrac);
            num += 38.1f;
            num2 += 38.1f;
        }
        float ringFrac2 = (HN.Ref.WalletCap <= 0) ? 0f : H.Clamp01((float)hud._wallet.DisplayCash / (float)HN.Ref.WalletCap);
        hud.DrawKitMoneyLine(num, "wallet", 1, hud._wallet.DisplayCash, ringFrac2);
        num2 += 34f;
        int num3 = H.ViBagTotal(hud);
        if (num3 > 0)
        {
            num += 38.1f;
            H.ViBagLine(hud, num, num3);
            num2 += 38.1f;
        }
        return num2 / 1.6023738f;
    }

    // ---- #11 / #12 ----
    public static void GTA6Hud__DrawVehicleCardCoreCore(H hud, Ped player)
    {
        hud._vehCardTop = 0f;
        if (!HN.Ref.VehicleCardEnabled || !hud._assetsReady) return;
        if (!player.IsInVehicle())
        {
            hud._lastVehicleHandle = 0;
            hud._vehCardFullFor = 0f;
            return;
        }
        Vehicle veh = player.CurrentVehicle;
        if (veh == null || !veh.Exists()) return;
        if (veh.Handle != hud._lastVehicleHandle)
        {
            hud._lastVehicleHandle = veh.Handle;
            hud._vehCardFullFor = HN.Ref.VehCardFullSeconds;
        }
        else if (hud._vehCardFullFor > 0f)
        {
            hud._vehCardFullFor -= Game.LastFrameTime;
        }
        bool full = hud._vehCardFullFor > 0f;
        bool gauges = !veh.Model.IsBicycle && (full || H.ViIconsShown(hud, veh));
        if ((!full && !gauges) || !hud.KitReady()) return;
        float w = hud.KitStackWidth();
        float left = hud.KitStackLeft();
        float cx = left + w * 0.5f;
        float bottom = hud.KitCardBottom();
        string text = "";
        string text2 = "";
        string make = "";
        if (full)
        {
            text = hud.VehicleMake(veh);
            make = text;
            text2 = veh.LocalizedName;
            if (string.IsNullOrEmpty(text2) || text2 == "NULL") text2 = veh.DisplayName;
            text2 = (text2 ?? "VEHICLE").ToUpperInvariant();
            if (text.Length == 0 || text2.StartsWith(text, StringComparison.OrdinalIgnoreCase))
            {
                text = text2;
                text2 = "";
            }
        }
        float h = full ? 110f : 36.7f;
        float top = bottom - h;
        if (full)
        {
            hud.PmTexAt("hud_vehinfo_bg", left, top, w, 110f, Color.White);
            string brand = hud.BrandTexture(make);
            if (brand != null)
            {
                // centred 36.6 below the card's top like before; 200 high, so the cut is v 63.4 / 200 .. 135.4 / 200
                hud.PmTexUvAt(brand, cx - 100f, top, 200f, 72f, Color.FromArgb(26, 255, 255, 255), 0f, 0.317f, 1f, 0.677f);
            }
            Color first = text2.Length > 0 ? Color.FromArgb(186, 255, 255, 255) : Color.White;
            hud.KitText(text, 'C', 26f, left, top + 4f, w, 30f, first, 1, H.KitAnchor.Left, 0f);
            if (text2.Length > 0) hud.KitText(text2, 'C', 26f, left, top + 33f, w, 30f, Color.White, 1, H.KitAnchor.Left, 0f);
        }
        if (gauges) hud.DrawVehicleGauges(veh, cx, top + h - 18.35f);
        hud._vehCardTop = top;
    }

    // ---- #24 / #25 ----
    static void ViSlotOffsets()
    {
        float[] dx = HN.Ref.SlotDX;
        float[] dy = HN.Ref.SlotDY;
        if (dx == null || dy == null || dx.Length < 8 || dy.Length < 8) return;
        float k = dx[2] / 181.8f;   // the side slots don't move: they carry the wheel's scale
        if (k <= 0f) return;
        float d = 101.1f * k;       // 162 / 1.6023738
        dy[1] = -d;
        dy[7] = -d;
        dy[3] = d;
        dy[5] = d;
        dy[4] = 169.44f * k;        // 271.5 / 1.6023738
    }

    public static void GTA6Hud__DrawWheelCenterLabels(H hud)
    {
        ViSlotOffsets();
        if (hud._wheelTab == H.WheelTab.Consumables)
        {
            hud.DrawConsumableCenter();
            return;
        }
        string text = "EMPTY";
        string text2 = "";
        Color c = HN.RefColor.WheelEmptyText;
        Color glow = HN.RefColor.WheelGlow;
        Color teal = Color.FromArgb(255, glow.R, glow.G, glow.B);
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
                text2 = inHand ? "IN HAND" : ((text == slot.Label) ? "" : slot.Label);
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
}
