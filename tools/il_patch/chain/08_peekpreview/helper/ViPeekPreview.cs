// The HUD peek and the bars' item preview as fields other scripts can set, in GTA6Hud on 2d7e3fdd (the other session's
// moneyvi stub), 2026-11-23. Asked for by the other session for its Vending script (src\ViExtras\Vending): while the
// machine's list is open the bars and the money should show, and the bars should preview what the selected snack gives,
// the way GTA VI's status bars preview an item (meterItemPreviewType / itemPreviewValueChange in its HUD files).
//
// Public static fields on GTA6Hud.GTA6Hud, set by reflection (BindingFlags.Public | BindingFlags.Static), each a
// Game.GameTime in ms; the setter refreshes them every frame (+250 ms) and they lapse on their own:
//   ViHudPeekUntil      the HUD peek (as holding Z / d-pad down): every bar shows, and the money with them.
//   ViBarPreviewUntil   the item preview, for the stats in ViBarPreviewStats (1 health, 2 stamina, 4 focus):
//                       that bar shows; stamina and focus show their buffed look (the extension, the notch and the ring
//                       on the icon); health shows ViBarPreviewHealth (0-1, the health it would add) as a light pulsing
//                       segment past the fill.
// A time more than 10 s ahead counts as unset, so a stale value can't pin the HUD up.
//
// The money: GTA6Hud's money rows already show while Game.GameTime < _atStationUntil (DrawTopRightCluster and
// ViCashRows both test it), so the peek moves _atStationUntil up to ViHudPeekUntil, once a frame, before the money is
// drawn (DrawTopLeftBars runs just before DrawTopRightCluster). Neither money method changes.
//
// Changed: DrawTopLeftBars (barspeek_patch's, plus the two fields), ViBarsBuffed (the original, kept as
// ViBarsBuffedCore, or the preview). Copied into GTA6Hud.dll by ..\patcher.
// Plain code only: no lambdas, LINQ, iterators, field initializers or static constructor.
using System;
using System.Drawing;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViPeekPreview
{
    static bool _viPeekPreviewDone;         // the patcher's "already patched" marker
    public static int ViHudPeekUntil;
    public static int ViBarPreviewUntil;
    public static int ViBarPreviewStats;
    public static float ViBarPreviewHealth;

    const int StaleMs = 10000;

    static bool ViPeekOn(int now)
    {
        return now < ViHudPeekUntil && ViHudPeekUntil - now <= StaleMs;
    }

    static int ViPreviewBits(int now)
    {
        if (now >= ViBarPreviewUntil || ViBarPreviewUntil - now > StaleMs) return 0;
        return ViBarPreviewStats;
    }

    // ViBarsBuffed: GTA6Hud's (a stamina boost or focus snack running), or the preview of one.
    public static bool ViCore__ViBarsBuffed(H hud, int stat) { return false; }

    public static bool GTA6Hud__ViBarsBuffed(H hud, int stat)
    {
        if (ViCore__ViBarsBuffed(hud, stat)) return true;
        int bits = ViPreviewBits(Game.GameTime);
        if (stat == 1) return (bits & 2) != 0;
        if (stat == 2) return (bits & 4) != 0;
        return false;
    }

    // The health a snack would add: a light pulsing segment from the fill to where it would reach, on the health bar's
    // own geometry (DrawStatBar's: BarInnerX, the row's top + BarInnerYOffset, BarWidthFor(0), halved for Lucia's half bars).
    static void ViPreviewHealthSeg(H hud, int slot, float pct, float add, float alpha)
    {
        float a = H.Clamp01(pct);
        float b = H.Clamp01(pct + add);
        if (b - a < 0.002f) return;
        float x = GTA6Hud.Lay.U(GTA6Hud.Ref.BarInnerX);
        float y = GTA6Hud.Lay.U(GTA6Hud.Ref.RowTopFor(slot) + GTA6Hud.Ref.BarInnerYOffset);
        float w = GTA6Hud.Lay.U(GTA6Hud.Ref.BarWidthFor(0));
        if (H.ViBarsLuciaHalf(hud) && H.IsLucia(Game.Player.Character)) w *= 0.5f;
        float h = GTA6Hud.Lay.U(GTA6Hud.Ref.BarInnerH);
        float t = (float)(0.5 + 0.5 * Math.Sin((double)Game.GameTime * 0.0057));
        Color c = H.Blend(GTA6Hud.RefColor.HealthFill, Color.White, 0.5f);
        hud.Rect(x + w * a, y, w * (b - a), h, H.Faded(c, alpha * (0.35f + 0.5f * t)));
    }

    public static void GTA6Hud__DrawTopLeftBars(H hud, Ped player)
    {
        int now = Game.GameTime;
        bool hudPeek = ViPeekOn(now);
        if (hudPeek && hud._atStationUntil < ViHudPeekUntil) hud._atStationUntil = ViHudPeekUntil;
        if (!hud._assetsReady || !hud._barsOn) return;
        int bits = ViPreviewBits(now);
        float lastFrameTime = Game.LastFrameTime;
        float num = H.HealthFraction(player);
        float num2 = H.Clamp01(hud._stamina.Value);
        bool flag = hud._prevHealthPct >= 0f && Math.Abs(num - hud._prevHealthPct) > 0.0015f;
        bool flag2 = hud._stamina.Spending || num2 < 0.999f;
        hud._prevHealthPct = num;
        hud._prevStaminaPct = num2;
        if (hud._healthPrev >= 0f && hud._healthPrev - num >= GTA6Hud.Ref.HealthChunkMin)
        {
            hud._healthChunkFrom = hud._healthPrev;
            hud._healthChunkTo = num;
            hud._healthChunkAt = Game.GameTime;
        }
        else if (num > hud._healthPrev && num > hud._healthChunkTo)
        {
            hud._healthChunkTo = num;
            if (hud._healthChunkTo >= hud._healthChunkFrom) hud._healthChunkAt = -100000;
        }
        hud._healthPrev = num;
        float chunkAlpha = 0f;
        int num3 = Game.GameTime - hud._healthChunkAt;
        if (num3 >= 0 && num3 < GTA6Hud.Ref.HealthChunkHoldMs + GTA6Hud.Ref.HealthChunkFadeMs)
            chunkAlpha = num3 < GTA6Hud.Ref.HealthChunkHoldMs ? 1f : 1f - (float)(num3 - GTA6Hud.Ref.HealthChunkHoldMs) / (float)GTA6Hud.Ref.HealthChunkFadeMs;
        bool wheelOpen = hud._wheelOpen;
        bool old = H.ViBarsOldRule(hud);
        bool peek = hudPeek || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 20) || Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, 20);
        bool low = num <= GTA6Hud.Ref.VitalsHealthAt;
        H.UpdateFade(ref hud._healthAlpha, ref hud._healthIdle,
            flag || wheelOpen || peek || low || (bits & 1) != 0 || hud.HealthOverpowered || (old && num < 0.995f), lastFrameTime);
        H.UpdateFade(ref hud._staminaAlpha, ref hud._staminaIdle, flag2 || wheelOpen || peek || (bits & 2) != 0, lastFrameTime);
        float num4 = 0f;
        if (Game.Player.HasSpecialAbility)
        {
            num4 = H.Clamp01(Game.Player.RemainingSpecialAbilityMeter / Math.Max(1f, Game.Player.MaxSpecialAbilityMeter));
            bool draining = num4 < H._viFocusPrev - 0.0005f;
            H.UpdateFade(ref hud._specialAlpha, ref hud._specialIdle,
                Game.Player.IsSpecialAbilityActive || draining || wheelOpen || peek || (bits & 4) != 0 || hud.FocusOverpowered || (old && num4 < 0.995f), lastFrameTime);
        }
        else
        {
            hud._specialAlpha = 0f;
            hud._specialIdle = 0f;
        }
        H._viFocusPrev = num4;
        float pct = hud.OxygenFraction(player);
        bool active = GTA6Hud.Ref.OxygenEnabled && player.IsSwimmingUnderWater;
        H.UpdateFade(ref hud._oxygenAlpha, ref hud._oxygenIdle, active, lastFrameTime);
        int num5 = 0;
        if (hud._healthAlpha > 0.01f)
        {
            float num6 = hud._healthAlpha;
            if (GTA6Hud.Ref.HealthBarPulse && num <= GTA6Hud.Ref.VitalsHealthAt)
            {
                float num7 = 1f - H.Clamp01(num / Math.Max(0.01f, GTA6Hud.Ref.VitalsHealthAt));
                float num8 = 3.2f + num7 * 5f;
                float num9 = (float)(0.5 + 0.5 * Math.Sin((double)Game.GameTime * 0.001 * (double)num8));
                num6 *= 1f - 0.45f * num7 * num9;
            }
            int slot = num5++;
            hud.DrawStatBar(slot, hud._healthBadge, num, hud.HealthOverpowered ? H.OverGold : GTA6Hud.RefColor.HealthFill, GTA6Hud.RefColor.HealthTrack, num6,
                GTA6Hud.Ref.HealthDividerFrac, null, hud._healthChunkFrom, hud._healthChunkTo, chunkAlpha, hud.HealthOverpowered);
            if ((bits & 1) != 0 && ViBarPreviewHealth > 0.001f && !hud.HealthOverpowered)
                ViPreviewHealthSeg(hud, slot, num, ViBarPreviewHealth, hud._healthAlpha);
        }
        if (hud._staminaAlpha > 0.01f)
        {
            Color value = Color.White;
            if (GTA6Hud.Ref.StaminaBarFlash && (hud._stamina.Spending || hud._stamina.Winded))
            {
                float num10 = 5f + (1f - num2) * 9f;
                float t = (float)(0.5 + 0.5 * Math.Sin((double)Game.GameTime * 0.001 * (double)num10));
                value = H.Blend(GTA6Hud.RefColor.StaminaFlashLow, GTA6Hud.RefColor.StaminaFlashHigh, t);
            }
            hud.DrawStatBar(num5++, hud._staminaBadge, num2, GTA6Hud.RefColor.StaminaFill, GTA6Hud.RefColor.StaminaTrack, hud._staminaAlpha, 0f, value);
        }
        if (hud._specialAlpha > 0.01f)
        {
            hud.DrawStatBar(num5++, hud._specialBadge, num4, hud.FocusOverpowered ? H.OverGold : GTA6Hud.RefColor.SpecialFill, GTA6Hud.RefColor.SpecialTrack, hud._specialAlpha,
                0f, null, 0f, 0f, 0f, hud.FocusOverpowered);
        }
        if (hud._oxygenAlpha > 0.01f)
        {
            GTA.UI.CustomSprite badge = (hud.HasAirTank() || hud._lungsBadge == null) ? hud._oxygenBadge : hud._lungsBadge;
            hud.DrawStatBar(num5++, badge, pct, GTA6Hud.RefColor.OxygenFill, GTA6Hud.RefColor.OxygenTrack, hud._oxygenAlpha);
        }
    }
}
