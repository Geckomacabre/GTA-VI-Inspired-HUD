

using System;
using System.Collections.Generic;
using System.Reflection;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViBetaFix
{
    static bool _viBetaFixDone;   // the patcher's marker

    public static void GTA6Hud__FindDroppedHat(H hud, Vector3 head)
    {
        _viBetaFixDone = true;
        Prop best = null;
        float bestDist = 3.5f;
        Prop[] near = World.GetNearbyProps(head, 3.5f);
        for (int i = 0; i < near.Length; i++)
        {
            Prop p = near[i];
            if (p == null || !p.Exists() || hud._knownProps.Contains(p.Handle) || p == hud._wornHat) continue;
            if (!ViHatLike(p)) continue;
            float d = p.Position.DistanceTo(head);
            if (d < bestDist)
            {
                bestDist = d;
                best = p;
            }
        }
        if (best == null) return;
        hud._knownProps.Add(best.Handle);
        Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, best, true, true);
        hud._droppedHats.Add(best);
        while (hud._droppedHats.Count > 12)
        {
            Prop old = hud._droppedHats[0];
            hud._droppedHats.RemoveAt(0);
            if (old.Exists()) old.MarkAsNoLongerNeeded();
        }
    }

    // A hat or helmet: not a weapon pickup (a dropped gun), and no bigger than one.
    static bool ViHatLike(Prop p)
    {
        if (Function.Call<bool>(Hash.IS_PICKUP_WEAPON_OBJECT_VALID, p)) return false;
        // Model.Dimensions: its two corners (rear bottom left, front top right)
        Vector3 size = p.Model.Dimensions.Item2 - p.Model.Dimensions.Item1;
        return size.X <= 0.6f && size.Y <= 0.6f && size.Z <= 0.5f;
    }

    public static void GTA6Hud__ViBagOff()
    {
        int ped = H._viBagPed;
        if (Function.Call<bool>(Hash.DOES_ENTITY_EXIST, ped) && !Function.Call<bool>(Hash.IS_ENTITY_DEAD, ped, false))
        {
            if (Function.Call<bool>(Hash.IS_PED_COMPONENT_VARIATION_VALID, ped, 9, H._viBagWas, H._viBagWasTex))
                Function.Call(Hash.SET_PED_COMPONENT_VARIATION, ped, 9, H._viBagWas, H._viBagWasTex, 0);
            else if (Function.Call<bool>(Hash.IS_PED_COMPONENT_VARIATION_VALID, ped, 9, H._viBagWas, 0))
                Function.Call(Hash.SET_PED_COMPONENT_VARIATION, ped, 9, H._viBagWas, 0, 0);
            else if (Function.Call<bool>(Hash.IS_PED_COMPONENT_VARIATION_VALID, ped, 9, 0, 0))
                Function.Call(Hash.SET_PED_COMPONENT_VARIATION, ped, 9, 0, 0, 0);
        }
        H._viBagOn = false;
        H._viBagTried = 0;
    }

    static int _viMapScan;                // refreshes since the last full scan of the other sprites
    static List<int> _viMapOthers;        // sprite ids with no atlas picture, seen in use at the last full scan

    public static void ViCore__RefreshMapBlips(H hud) { }

    public static void GTA6Hud__RefreshMapBlips(H hud)
    {
        ViCore__RefreshMapBlips(hud);   // the atlas sprites, as before (kept as RefreshMapBlipsCore)
        int[] sprites = H._mapSprites;
        if (sprites == null) return;
        // the other sprites: a full scan every 5th refresh (about 2 s), the ones found in use in between
        if (_viMapOthers == null || ++_viMapScan >= 5)
        {
            _viMapScan = 0;
            HashSet<int> known = new HashSet<int>();
            for (int i = 0; i < sprites.Length; i++) known.Add(sprites[i]);
            List<int> found = new List<int>();
            for (int s = 0; s < 900; s++)
            {
                if (s == 6 || s == 8 || known.Contains(s)) continue;
                int bl = Function.Call<int>(Hash.GET_FIRST_BLIP_INFO_ID, s);
                if (bl != 0 && Function.Call<bool>(Hash.DOES_BLIP_EXIST, bl)) found.Add(s);
            }
            _viMapOthers = found;
        }
        for (int i = 0; i < _viMapOthers.Count; i++) ViMapAdd(hud, _viMapOthers[i], true);
    }

    // The blips of one sprite that show on the big map; asDisc: drawn as a disc in the blip's HUD colour (sprite 1).
    static void ViMapAdd(H hud, int sprite, bool asDisc)
    {
        if (sprite == 8 || sprite == 6) return;
        int b = Function.Call<int>(Hash.GET_FIRST_BLIP_INFO_ID, sprite);
        for (int j = 0; j < 300; j++)
        {
            if (b == 0 || !Function.Call<bool>(Hash.DOES_BLIP_EXIST, b)) break;
            int display = Function.Call<int>(Hash.GET_BLIP_INFO_ID_DISPLAY, b);
            if (display == 2 || display == 3 || display == 4 || display == 6 || display == 8 || display == 9)
            {
                Vector3 at = Function.Call<Vector3>(Hash.GET_BLIP_INFO_ID_COORD, b);
                System.Drawing.Color tint = System.Drawing.Color.White;
                if (asDisc)
                {
                    OutputArgument r = new OutputArgument(), g = new OutputArgument(), bl = new OutputArgument(), a = new OutputArgument();
                    Function.Call(Hash.GET_HUD_COLOUR, Function.Call<int>(Hash.GET_BLIP_HUD_COLOUR, b), r, g, bl, a);
                    tint = System.Drawing.Color.FromArgb(255, r.GetResult<int>(), g.GetResult<int>(), bl.GetResult<int>());
                }
                H.MapBlip mb = new H.MapBlip();
                mb.X = at.X;
                mb.Y = at.Y;
                mb.Sprite = asDisc ? 1 : sprite;
                mb.Tint = tint;
                hud._mapBlips.Add(mb);
            }
            b = Function.Call<int>(Hash.GET_NEXT_BLIP_INFO_ID, sprite);
        }
    }

    static PropertyInfo _viHeatC, _viHeatR;   // ViExtras.WantedStars.HeatCentre / HeatRadius
    static int _viHeatLook;

    public static void ViCore__DrawPauseMapCore(H hud, GTA6Hud.PauseLayout.Frame f, float master) { }

    public static void GTA6Hud__DrawPauseMapCore(H hud, GTA6Hud.PauseLayout.Frame f, float master)
    {
        ViCore__DrawPauseMapCore(hud, f, master);
        try
        {
            if (Game.Player.Wanted.WantedLevel > 0) return;
            if (_viHeatC == null || _viHeatR == null)
            {
                if (Environment.TickCount - _viHeatLook < 3000 && _viHeatLook != 0) return;
                _viHeatLook = Environment.TickCount;
                Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < asms.Length; i++)
                {
                    if (asms[i].GetName().Name != "ViExtras") continue;
                    Type ws = asms[i].GetType("ViExtras.WantedStars", false);
                    if (ws == null) break;
                    _viHeatC = ws.GetProperty("HeatCentre", BindingFlags.Static | BindingFlags.Public);
                    _viHeatR = ws.GetProperty("HeatRadius", BindingFlags.Static | BindingFlags.Public);
                    break;
                }
                if (_viHeatC == null || _viHeatR == null) return;
            }
            float r = (float)_viHeatR.GetValue(null, null);
            if (r <= 0f) return;
            Vector3 c = (Vector3)_viHeatC.GetValue(null, null);
            float cx = hud.MapScreenX(H.WorldToMapX(c.X));
            float cy = hud.MapScreenY(H.WorldToMapY(c.Y));
            float ex = hud.MapScreenX(H.WorldToMapX(c.X + r));
            float rpx = Math.Abs(ex - cx);
            if (rpx < 2f) return;
            int a = (int)(110f * master);
            hud.PmIcon("I:disc", cx, cy, rpx * 2f, System.Drawing.Color.FromArgb(a, 196, 40, 58));
        }
        catch { }
    }
}
