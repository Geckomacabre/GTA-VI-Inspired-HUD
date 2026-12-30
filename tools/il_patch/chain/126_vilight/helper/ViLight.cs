using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;
using Ref = GTA6Hud.Ref;

// Beta 15. Each change has its switch in GTA6Hud.ini; False is beta 14's behaviour.
static class ViLight
{
    static bool _viLightDone;
    static bool _v15Guards, _v15Spread, _v15Patient;
    static int _v15HoopAt, _v15HoopNext, _v15PumpAt, _v15PumpNext, _v15CheckSince;
    static float _v15PumpBest;
    static Prop _v15Pump;
    static bool _v15City, _v15CitySeen;
    static int _v15CitySince, _v15CityLast, _v15TileSince, _v15TileLast, _v15CityAsk;
    static bool _v15CitySaid;

    static void V15Load(H hud)
    {
        if (_viLightDone || hud == null || hud.Settings == null) return;
        var s = hud.Settings;
        _v15Guards = s.GetValue("Performance", "GuardsWithoutWait", true);
        _v15Spread = s.GetValue("Performance", "SpreadScans", true);
        _v15Patient = s.GetValue("Performance", "PatientInstallCheck", true);
        _v15City = s.GetValue("PauseMap", "CityStyle", true);
        _viLightDone = true;
    }

    // The guards of a restricted area: asking for their model waited up to 2 s inside the HUD's own tick, and the whole
    // HUD stood still for it. Now it is asked for and the guards appear on a later tick, once it is there.
    static void ViCore__SpawnGuards(H hud, H.RestrictedZone z) {}
    static void GTA6Hud__SpawnGuards(H hud, H.RestrictedZone z)
    {
        V15Load(hud);
        if (_v15Guards)
        {
            int hash = Game.GenerateHash("s_m_m_security_01");
            if (!Function.Call<bool>(Hash.HAS_MODEL_LOADED, hash)) { Function.Call(Hash.REQUEST_MODEL, hash); return; }
        }
        ViCore__SpawnGuards(hud, z);
    }

    // The nearest gas pump: seven searches through the objects around the player in one frame. One a time now, a whole
    // round still takes a third of a second.
    static Prop ViCore__NearestPump(H hud, Vector3 at, float range) { return null; }
    static Prop GTA6Hud__NearestPump(H hud, Vector3 at, float range)
    {
        V15Load(hud);
        if (!_v15Spread || H._pumpModels == null) return ViCore__NearestPump(hud, at, range);
        int now = Game.GameTime;
        if (now - _v15PumpAt >= 50 || now < _v15PumpAt)
        {
            _v15PumpAt = now;
            if (_v15PumpNext == 0) { _v15Pump = null; _v15PumpBest = range * range; }
            Prop p = V15Closest(at, range, H._pumpModels[_v15PumpNext].Hash);
            if (p != null)
            {
                float d = Vector3.DistanceSquared(at, p.Position);
                if (d <= _v15PumpBest) { _v15PumpBest = d; _v15Pump = p; }
            }
            _v15PumpNext++;
            if (_v15PumpNext >= H._pumpModels.Length) { _v15PumpNext = 0; hud._nearPump = _v15Pump; }
            else if (hud._nearPump == null && _v15Pump != null) hud._nearPump = _v15Pump;
        }
        Prop near = hud._nearPump;
        if (near == null || !near.Exists() || Vector3.DistanceSquared(at, near.Position) > range * range) return null;
        return near;
    }

    // The nearest basketball hoop: the same, four searches in one frame before
    static bool ViCore__FindHoop(H hud, Ped player) { return false; }
    static bool GTA6Hud__FindHoop(H hud, Ped player)
    {
        V15Load(hud);
        if (!_v15Spread) return ViCore__FindHoop(hud, player);
        Prop hoop = hud._hoop;
        if (hoop != null)
        {
            if (hoop.Exists() && Vector3.Distance(player.Position, hud._hoopPos) <= Ref.BasketballRange * 1.5f) return true;
            hud._hoop = null;
        }
        int now = Game.GameTime;
        if (now - _v15HoopAt < 125 && now >= _v15HoopAt) return false;
        _v15HoopAt = now;
        if (_v15HoopNext >= H.HoopModels.Length) _v15HoopNext = 0;
        Prop p = V15Closest(player.Position, Ref.BasketballRange, Game.GenerateHash(H.HoopModels[_v15HoopNext]));
        _v15HoopNext++;
        if (p == null) return false;
        hud._hoop = p;
        hud._hoopPos = p.Position + new Vector3(0f, 0f, Ref.BasketballRingOffset);
        return true;
    }

    static Prop V15Closest(Vector3 at, float range, int hash)
    {
        int h = Function.Call<int>(Hash.GET_CLOSEST_OBJECT_OF_TYPE, at.X, at.Y, at.Z, range, hash, false, false, false);
        if (h == 0) return null;
        Prop p = Entity.FromHandle(h) as Prop;
        return p != null && p.Exists() ? p : null;
    }

    // "not registered with the game, reinstall": the check ran 15 s after loading, and on a slow PC the pause menu's art
    // was still on its way. It gets a minute before it is called missing.
    static void ViCore__UpdateInstallCheckCore(H hud) {}
    static void GTA6Hud__UpdateInstallCheckCore(H hud)
    {
        V15Load(hud);
        if (_v15Patient && !hud._installChecked && hud._installCheckAt >= 0 && !Game.IsLoading && Game.GameTime >= hud._installCheckAt)
        {
            if (_v15CheckSince == 0) _v15CheckSince = Math.Max(1, Game.GameTime);
            if (Game.GameTime - _v15CheckSince < 60000 && !hud.PmTxdReady()) { hud._installCheckAt = Game.GameTime + 2000; return; }
        }
        ViCore__UpdateInstallCheckCore(hud);
    }

    // The pause map in the city minimap's look: the same tiles under other dictionary names (vic_ for vix_, the names of the
    // pictures inside are the same). The patcher puts this call behind every such name in GTA6Hud but VmFam's.
    static string V15Map(string name)
    {
        if (!V15CityNow()) return name;
        if (name == "vix_mm_") return "vic_mm_";
        if (name == "vix_mmn_") return "vic_mmn_";
        if (name == "vix_mz_") return "vic_mz_";
        if (name == "vix_mzn_") return "vic_mzn_";
        if (name == "vix_maphd") return "vic_maphd";
        if (name == "vix_maphdn") return "vic_maphdn";
        return name;
    }

    // The new look while its tiles are loaded or on their way. Not there after 8 s of an open map: the old look meanwhile,
    // and the new one as soon as they are. ViMap3D (Map3D.CityNow) goes by the same rule, so both maps agree.
    static bool V15CityNow()
    {
        if (!_v15City) return false;
        int now = Environment.TickCount & int.MaxValue;
        if (now == _v15CityLast && _v15CitySince != 0) return _v15CitySeen;
        if (Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vic_maphd")) { _v15CitySince = 0; _v15CityLast = now; _v15CitySeen = true; return true; }
        if (_v15CitySince == 0 || now - _v15CityLast > 1000 || now < _v15CityLast) { _v15CitySince = Math.Max(1, now); _v15CityAsk = 0; }
        _v15CityLast = now;
        if (_v15CityAsk == 0 || now - _v15CityAsk > 1000 || now < _v15CityAsk)
        {
            _v15CityAsk = Math.Max(1, now);
            Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, "vic_maphd", false);
        }
        _v15CitySeen = now - _v15CitySince <= 8000;
        return _v15CitySeen;
    }

    // which kind of tile a dictionary holds: by either look's name
    static int ViCore__VmFam(string dict) { return 0; }
    static int GTA6Hud__VmFam(string dict)
    {
        if (dict != null && dict.StartsWith("vic_", StringComparison.Ordinal)) dict = "vix_" + dict.Substring(4);
        return ViCore__VmFam(dict);
    }

    // The flat pause map's six tiles. "m_" is the soft old picture under everything, "d_" the sharp one fading in over it
    // from zoom 1.15 on. In the city look the sharp one is there at every zoom, or the map would change its look on zooming.
    // The first moment, while it loads: only the sea, not a flash of the old map.
    // (This is the innermost ViMapTex: a "d_" only comes this far when the sharp tiles aren't loaded.)
    static void ViCore__ViMapTexCoreCore(H hud, string tex, float x, float y, float w, float h, System.Drawing.Color c, float rot) {}
    static void GTA6Hud__ViMapTexCoreCore(H hud, string tex, float x, float y, float w, float h, System.Drawing.Color c, float rot)
    {
        V15Load(hud);
        if (_v15City && !_v15CitySaid && tex != null && !V15CityNow())
        {
            _v15CitySaid = true;
            hud.PauseLog("the city look's tiles (vic_maphd) didn't load in 8 s: the old look until they do");
        }
        if (_v15City && tex != null && tex.Length == 5 && tex[1] == '_' && (tex[0] == 'm' || tex[0] == 'd') && H.HdOn(hud))
        {
            if (tex[0] == 'm')
            {
                if (hud._mapZoom >= 1.75f) return;      // the sharp one covers it from here on
                if (H.HdDraw(hud, tex[2] - 48, tex[4] - 48, x, y, w, h, c, rot)) return;
            }
            int now = Environment.TickCount & int.MaxValue;
            if (_v15TileSince == 0 || now - _v15TileLast > 1000 || now < _v15TileLast) _v15TileSince = Math.Max(1, now);
            _v15TileLast = now;
            if (now - _v15TileSince < 1500) return;
        }
        ViCore__ViMapTexCoreCore(hud, tex, x, y, w, h, c, rot);
    }

    // the sea round the tiles, in the tiles' own colour
    static void ViCore__ViMapRectCore(H hud, float x, float y, float w, float h, System.Drawing.Color c) {}
    static void GTA6Hud__ViMapRectCore(H hud, float x, float y, float w, float h, System.Drawing.Color c)
    {
        V15Load(hud);
        if (_v15City && c.R == 72 && c.G == 160 && c.B == 192 && H.HdOn(hud) && !H.ViPicOn() && V15CityNow())
        {
            float n = Math.Max(0f, Math.Min(1f, hud.ViMapNightF()));
            hud.Rect(x, y, w, h, System.Drawing.Color.FromArgb(c.A, (int)(120f - 94f * n), (int)(160f - 94f * n), (int)(166f - 68f * n)));
            return;
        }
        ViCore__ViMapRectCore(hud, x, y, w, h, c);
    }
}
