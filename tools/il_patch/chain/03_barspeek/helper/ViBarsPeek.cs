

using System;
using System.Drawing;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViBarsPeek
{
    static bool _viBarsPeekDone;            // the patcher's "already patched" marker
    static int _viBarsOldAt;
    static bool _viBarsOld;                 // [TopLeft] BarsWhenNotFull
    static float _viFocusPrev;

    static bool ViBarsOldRule(H hud)
    {
        int now = Game.GameTime;
        if (now >= _viBarsOldAt || now < _viBarsOldAt - 5000)
        {
            _viBarsOldAt = now + 2000;
            try { _viBarsOld = hud.Settings.GetValue("TopLeft", "BarsWhenNotFull", false); }
            catch { _viBarsOld = false; }
        }
        return _viBarsOld;
    }

    public static void GTA6Hud__DrawTopLeftBars(H hud, Ped player)
    {
        if (!hud._assetsReady || !hud._barsOn) return;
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
        bool old = ViBarsOldRule(hud);
        bool peek = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 20) || Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, 20);
        bool low = num <= GTA6Hud.Ref.VitalsHealthAt;
        H.UpdateFade(ref hud._healthAlpha, ref hud._healthIdle,
            flag || wheelOpen || peek || low || hud.HealthOverpowered || (old && num < 0.995f), lastFrameTime);
        H.UpdateFade(ref hud._staminaAlpha, ref hud._staminaIdle, flag2 || wheelOpen || peek, lastFrameTime);
        float num4 = 0f;
        if (Game.Player.HasSpecialAbility)
        {
            num4 = H.Clamp01(Game.Player.RemainingSpecialAbilityMeter / Math.Max(1f, Game.Player.MaxSpecialAbilityMeter));
            bool draining = num4 < _viFocusPrev - 0.0005f;
            H.UpdateFade(ref hud._specialAlpha, ref hud._specialIdle,
                Game.Player.IsSpecialAbilityActive || draining || wheelOpen || peek || hud.FocusOverpowered || (old && num4 < 0.995f), lastFrameTime);
        }
        else
        {
            hud._specialAlpha = 0f;
            hud._specialIdle = 0f;
        }
        _viFocusPrev = num4;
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
            hud.DrawStatBar(num5++, hud._healthBadge, num, hud.HealthOverpowered ? H.OverGold : GTA6Hud.RefColor.HealthFill, GTA6Hud.RefColor.HealthTrack, num6,
                GTA6Hud.Ref.HealthDividerFrac, null, hud._healthChunkFrom, hud._healthChunkTo, chunkAlpha, hud.HealthOverpowered);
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
