

using System;
using System.Drawing;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;
using HN = GTA6Hud;

public static class ViVehCard
{
    static bool _viVehCardDone;   // the patcher's marker

    static int _viVcPage;
    static int _viVcSeenAt;
    static int _viVcPageAt;
    static string _viVcFor;
    static Vehicle _viVcVeh;
    static int _viVcLookAt;

    static void ViCore__DrawKitStatPanel(H hud, float bottom, string make, string model, HN.VehStats cur, HN.VehStats? preview, int dots, int dot, bool keyIcon) { }

    public static void GTA6Hud__DrawKitStatPanel(H hud, float bottom, string make, string model, HN.VehStats cur, HN.VehStats? preview, int dots, int dot, bool keyIcon)
    {
        int now = Game.GameTime;
        if (now - _viVcSeenAt > 500 || _viVcFor != model) _viVcPage = 0;   // a new opening starts on page 1
        _viVcSeenAt = now;
        _viVcFor = model;
        bool flip = false;
        try
        {
            Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 26, true);
            flip = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 26);
        }
        catch { }
        if (flip && now - _viVcPageAt > 150)
        {
            _viVcPage = 1 - _viVcPage;
            _viVcPageAt = now;
            hud.PlayUiSound();
        }
        if (_viVcPage == 0) ViCore__DrawKitStatPanel(hud, bottom, make, model, cur, preview, dots, dot, keyIcon);
        else
        {
            try { ViVcPage2(hud, bottom, make, model, cur, preview, keyIcon); }
            catch { ViCore__DrawKitStatPanel(hud, bottom, make, model, cur, preview, dots, dot, keyIcon); }
        }
        try { ViVcPips(hud, bottom, dots); }
        catch { }
    }

    // two page pips and the R3 badge above the card's right end, left of the rent / buy dots when there are some
    static void ViVcPips(H hud, float bottom, int dots)
    {
        float right = H.RX(1890f);
        float y = bottom - 415f - 22f;
        if (dots > 1) right = right - 20f - 21f * (dots - 1) - 11f - 14f;
        float badge = right - 14f;
        hud.DrawViBadge(badge, y, 28f, "r3", "C", true, -1f, 255, false);
        hud.DrawDisc(badge - 40f, y, _viVcPage == 0 ? 11f : 8f, Color.FromArgb(_viVcPage == 0 ? 255 : 150, 255, 255, 255));
        hud.DrawDisc(badge - 20f, y, _viVcPage == 1 ? 11f : 8f, Color.FromArgb(_viVcPage == 1 ? 255 : 150, 255, 255, 255));
    }

    // the car the card is about: the shop's, else one near by with that name (looked up twice a second)
    static Vehicle ViVcCar(H hud, string model)
    {
        Vehicle c = hud._cVeh;
        if (c != null && c.Exists() && H.ModelName(c.Model) == model) return c;
        int now = Game.GameTime;
        if (_viVcVeh != null && _viVcVeh.Exists() && now - _viVcLookAt < 500) return _viVcVeh;
        _viVcLookAt = now;
        _viVcVeh = null;
        Ped me = Game.Player.Character;
        if (me == null || !me.Exists()) return null;
        Vehicle[] near = World.GetNearbyVehicles(me, 12f);
        float best = 1e9f;
        for (int i = 0; i < near.Length; i++)
        {
            Vehicle v = near[i];
            if (v == null || !v.Exists() || H.ModelName(v.Model) != model) continue;
            float d = v.Position.DistanceToSquared(me.Position);
            if (d < best)
            {
                best = d;
                _viVcVeh = v;
            }
        }
        return _viVcVeh;
    }

    static void ViVcPage2(H hud, float bottom, string make, string model, HN.VehStats cur, HN.VehStats? preview, bool keyIcon)
    {
        HN.VehStats s = preview ?? cur;
        float right = H.RX(1890f);
        float left = right - 419f;
        float top = bottom - 415f;
        hud.PmTexAt("hud_stats", left, top, 419f, 415f, Color.White);
        Color ink = Color.FromArgb(255, 241, 235, 250);
        float nx = left + 13f;
        if (keyIcon)
        {
            hud.SpriteRect("Vehicle/veh_key.png", nx, top + 9f, 32f, 25f, Color.White);
            nx += 40f;
        }
        hud.KitText(make, 'C', 26f, nx, top + 5f, 360f, 32f, ink, 0, H.KitAnchor.Left, 0f);
        hud.KitText(model, 'C', 25f, left + 13f, top + 37f, 380f, 32f, Color.FromArgb(204, 255, 255, 255), 0, H.KitAnchor.Left, 0f);
        Vehicle car = ViVcCar(hud, model);
        string[] labels = new string[3];
        string[] values = new string[3];
        int n = 0;
        int hash = (car != null) ? car.Model.Hash : 0;
        if (hash == 0) hash = Function.Call<int>(Hash.GET_HASH_KEY, model);
        if (hash != 0 && Function.Call<bool>(Hash.IS_MODEL_A_VEHICLE, hash))
        {
            int cls = Function.Call<int>(Hash.GET_VEHICLE_CLASS_FROM_NAME, hash);
            labels[n] = "TYPE";
            values[n] = H.LocalizedOr("VEH_CLASS_" + cls, "").ToUpperInvariant();
            if (values[n].Length > 0) n++;
            int seats = Function.Call<int>(Hash.GET_VEHICLE_MODEL_NUMBER_OF_SEATS, hash);
            if (seats > 0)
            {
                labels[n] = "SEATS";
                values[n] = seats.ToString();
                n++;
            }
        }
        if (car != null)
        {
            int body = (int)Math.Round(Math.Max(0f, Math.Min(1000f, car.BodyHealth)) / 10f);
            labels[n] = "BODY CONDITION";
            values[n] = body + "%";
            n++;
        }
        float row = top + 96f;
        for (int i = 0; i < n; i++)
        {
            float rt = row + 48f * i;
            hud.KitText(labels[i], 'C', 26f, left + 13f, rt + 9f, 240f, 30f, ink, 0, H.KitAnchor.Left, 0f);
            hud.KitText(values[i], 'C', 26f, left + 13f, rt + 9f, 393f, 30f, Color.White, 2, H.KitAnchor.Left, 0f);
            if (i < n - 1) hud.Rect(left + 13f, rt + 47f, 393f, 1.5f, Color.FromArgb(77, 255, 255, 255));
        }
        float rr = top + 370f;
        hud.KitText("RATING", 'C', 26f, left + 13f, rr, 200f, 45f, ink, 0, H.KitAnchor.Left, 0f);
        hud.KitRating(left + 275f, rr, s.OffRoadRating, cur.OffRoadRating, preview.HasValue);
        hud.KitRating(left + 361f, rr, s.AsphaltRating, cur.AsphaltRating, preview.HasValue);
    }
}
