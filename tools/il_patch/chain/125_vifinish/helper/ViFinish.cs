using System;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;
using Ref = GTA6Hud.Ref;

// Beta 14. Every change has its switch in GTA6Hud.ini; False (or the old word) is beta 13's behaviour.
static class ViFinish
{
    static bool _viFinishDone;
    static bool _v14Punch, _v14Zoom, _v14ShopHide, _v14Bed, _v14Scroll;
    static int _v14Race;   // 0 Brief, 1 Always, 2 Off

    static void V14Load(H hud)
    {
        if (_viFinishDone || hud == null || hud.Settings == null) return;
        var s = hud.Settings;
        _v14Punch = s.GetValue("Camera", "PunchPullIn", false);
        _v14Zoom = s.GetValue("Camera", "SmoothFocusZoom", true);
        _v14ShopHide = s.GetValue("Interactions", "StoreHidesHud", true);
        _v14Bed = s.GetValue("Bodies", "PickupBeds", true);
        _v14Scroll = s.GetValue("Wheel", "ScrollOnFoot", true);
        string race = (s.GetValue("Races", "MeetText", "Brief") ?? "").Trim();
        _v14Race = race.Equals("Always", StringComparison.OrdinalIgnoreCase) ? 1
            : (race.Equals("Off", StringComparison.OrdinalIgnoreCase) || race.Equals("False", StringComparison.OrdinalIgnoreCase)) ? 2 : 0;
        _viFinishDone = true;
    }

    static bool V14Unarmed(Ped p)
    {
        return Function.Call<uint>(Hash.GET_SELECTED_PED_WEAPON, p) == 2725352035u;
    }

    // ---- the on-foot camera -------------------------------------------------------------------------------------
    // [Camera] Enabled pulls in to AimDistance while the game says you're "free aiming", and it says so for a bare
    // punch too (RT / left click). So each punch pulled the camera in and let it back out.
    static void ViCore__UpdateViCamera(H hud, Ped p) {}
    static void GTA6Hud__UpdateViCamera(H hud, Ped p)
    {
        V14Load(hud);
        if (_v14Punch || !Ref.CameraEnabled || p == null || !p.Exists() || !V14Unarmed(p)) { ViCore__UpdateViCamera(hud, p); return; }
        float aim = Ref.CameraAimDistance;
        Ref.CameraAimDistance = Ref.CameraWalkDistance;
        try { ViCore__UpdateViCamera(hud, p); }
        finally { Ref.CameraAimDistance = aim; }
    }

    // the shoulder swap is for guns: with bare hands a punch cut to the swapped shoulder and back
    static void ViCore__UpdateShoulder(H hud, Ped p) {}
    static void GTA6Hud__UpdateShoulder(H hud, Ped p)
    {
        V14Load(hud);
        if (!_v14Punch && p != null && p.Exists() && V14Unarmed(p)) { hud.DropShoulderCam(); return; }
        ViCore__UpdateShoulder(hud, p);
    }

    // The small zoom on what you look at with aim held: it had its own camera that trailed behind while you moved and cut
    // back at once when the thing left the middle of the screen, also in a fight. Now it is the game's camera plus an
    // offset that eases in and out, and a fight ends it.
    static float _v14K;
    static int _v14FightAt;
    static void ViCore__UpdateFocusCamera(H hud, Ped p) {}
    static void GTA6Hud__UpdateFocusCamera(H hud, Ped p)
    {
        V14Load(hud);
        V14Shop(hud);
        if (!_v14Zoom) { ViCore__UpdateFocusCamera(hud, p); return; }
        int now = Game.GameTime;
        if (Function.Call<bool>(Hash.IS_PED_IN_MELEE_COMBAT, p) || Function.Call<bool>(Hash.IS_PED_PERFORMING_MELEE_ACTION, p)
            || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 24) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 140)) _v14FightAt = now + 2000;
        bool cut = hud._bodyTarget != null || p.IsInVehicle() || p.IsDead || Game.IsPaused || hud.Hidden(p) || hud._shopOpen || hud._servicesPump != 0
            || hud._wheelOpen || hud._settingsOpen || hud._killCamera != null || hud._entryVehicle != null || hud._trunkOpen
            || Function.Call<int>(Hash.GET_FOLLOW_PED_CAM_VIEW_MODE) == 4;
        if (cut) { _v14K = 0f; hud.CloseFocusCamera(); return; }
        bool want = now >= _v14FightAt && V14Unarmed(p)
            && (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 25) || Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, 25)) && V14Focused(hud);
        if (hud._focusCamera == null)
        {
            _v14K = 0f;
            if (!want || World.RenderingCamera != null) return;
            hud._focusCamera = World.CreateCamera(GameplayCamera.Position, GameplayCamera.Rotation, GameplayCamera.FieldOfView);
            if (hud._focusCamera == null) return;
            World.RenderingCamera = hud._focusCamera;
        }
        float dt = Math.Min(Game.LastFrameTime, 0.1f);
        _v14K = want ? Math.Min(1f, _v14K + dt * 4f) : Math.Max(0f, _v14K - dt * 5f);
        if (!want && _v14K <= 0f) { hud.CloseFocusCamera(); return; }
        float k = _v14K * _v14K * (3f - 2f * _v14K);
        float fov = GameplayCamera.FieldOfView;
        hud._focusCamera.Position = GameplayCamera.Position + (GameplayCamera.Direction * 0.3f - new Vector3(0f, 0f, 0.18f)) * k;
        hud._focusCamera.Rotation = GameplayCamera.Rotation;
        hud._focusCamera.FieldOfView = fov + (Math.Max(35f, fov - 6f) - fov) * k;
    }

    static bool V14Focused(H hud)
    {
        for (int i = 0; i < hud._passiveTargets.Count; i++) if (H.Focused(hud._passiveTargets[i])) return true;
        return false;
    }

    // ---- the store menu: nothing of the HUD's on top of it ---------------------------------------------------------
    static bool _v14ShopHeld;
    static void V14Shop(H hud)
    {
        if (hud._shopOpen && _v14ShopHide)
        {
            _v14ShopHeld = true;
            if (!hud._overlayMenuOpen) hud.SetOverlayMenuOpen(true);
        }
        else if (_v14ShopHeld)
        {
            _v14ShopHeld = false;
            hud.SetOverlayMenuOpen(false);
        }
    }

    static void ViCore__DrawTopRightClusterCore(H hud, Ped p) {}
    static void GTA6Hud__DrawTopRightClusterCore(H hud, Ped p)
    {
        if (_v14ShopHide && hud._shopOpen)
        {
            H.ViHide(HudComponent.WantedStars);
            H.ViHide(HudComponent.Cash);
            H.ViHide(HudComponent.MpCash);
            H.ViHide(HudComponent.CashChange);
            H.ViHide(HudComponent.WeaponIcon);
            return;
        }
        ViCore__DrawTopRightClusterCore(hud, p);
    }

    // ---- "Bring a ... vehicle to enter ..." -------------------------------------------------------------------------
    static int _v14MeetSeen, _v14MeetFrom, _v14MeetCar;
    static void ViCore__MeetObjective(H hud, Ped p, H.RaceDef def) {}
    static void GTA6Hud__MeetObjective(H hud, Ped p, H.RaceDef def)
    {
        V14Load(hud);
        if (_v14Race == 2) return;
        if (_v14Race == 0)
        {
            int now = Game.GameTime;
            var car = p.CurrentVehicle;
            int h = car == null ? 0 : car.Handle;
            // told when you arrive and when you get in or out of something, 8 seconds each
            if (now - _v14MeetSeen > 5000 || now < _v14MeetSeen || h != _v14MeetCar) { _v14MeetFrom = now; _v14MeetCar = h; }
            _v14MeetSeen = now;
            if (now - _v14MeetFrom > 8000) return;
        }
        ViCore__MeetObjective(hud, p, def);
    }

    // ---- decimals in the saved ini ----------------------------------------------------------------------------------
    // ScriptSettings reads and writes numbers the PC's own way: where decimals have a comma (German, Portuguese, Russian,
    // Turkish...) the shipped "0.08" was read as 8, and saved with a comma. The HUD's thread keeps the point from its first
    // tick on (V14Point); the crosshair's values are also put right where they were already saved wrong.
    static string V14Key(int i)
    {
        switch (i)
        {
            case 0: return "HitDisplayDuration";
            case 1: return "ArBaseRatio";
            case 2: return "ArRecoilRatio";
            case 3: return "BaseIdleScalePx";
            case 4: return "BaseRecoilScalePx";
            case 5: return "XMarkerStartSizePx";
            case 6: return "XMarkerSizePx";
            case 7: return "PistolBaseOffsetPx";
            case 8: return "PistolRecoilOffsetPx";
            case 9: return "ShotgunBaseOffsetPx";
            default: return "ShotgunRecoilOffsetPx";
        }
    }
    static void ViCore__ViceLoadSettingsCore(H hud) {}
    static void GTA6Hud__ViceLoadSettingsCore(H hud)
    {
        if (hud._viceLoaded || hud.Settings == null) { ViCore__ViceLoadSettingsCore(hud); return; }
        var s = hud.Settings;
        for (int i = 0; i < 11; i++)
        {
            string v = s.GetValue("Reticle", V14Key(i), "");
            if (v != null && v.IndexOf(',') >= 0 && v.IndexOf('.') < 0) s.SetValue("Reticle", V14Key(i), v.Replace(',', '.'));
        }
        // already read back wrong and saved again: 0.2 as 2, 0.08 as 8 and 0.6 as 6, all three together
        if (s.GetValue("Reticle", "HitDisplayDuration", "") == "2" && s.GetValue("Reticle", "ArBaseRatio", "") == "8" && s.GetValue("Reticle", "ArRecoilRatio", "") == "6")
        {
            s.SetValue("Reticle", "HitDisplayDuration", "0.2");
            s.SetValue("Reticle", "ArBaseRatio", "0.08");
            s.SetValue("Reticle", "ArRecoilRatio", "0.6");
        }
        CultureInfo was = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        try { ViCore__ViceLoadSettingsCore(hud); }
        finally { Thread.CurrentThread.CurrentCulture = was; }
    }

    // ---- a body put down at a pickup's tail goes in the bed ------------------------------------------------------------
    static bool V14Pickup(int model)
    {
        string names = "bison,bison2,bison3,bobcatxl,sadler,sadler2,rebel,rebel2,sandking,sandking2,bodhi2,dloader,picador,ratloader,ratloader2,slamvan,"
            + "yosemite,yosemite2,yosemite3,yosemite1500,everon,everon2,caracara2,kamacho,riata,contender,dubsta3,guardian,utillitruck3,terminus,l35";
        string[] a = names.Split(',');
        for (int i = 0; i < a.Length; i++) if (Game.GenerateHash(a[i]) == model) return true;
        return false;
    }

    static Vehicle V14Bed(Ped p, out Vector3 at)
    {
        at = Vector3.Zero;
        Vehicle[] near = World.GetNearbyVehicles(p.Position, 8f);
        for (int i = 0; i < near.Length; i++)
        {
            Vehicle v = near[i];
            if (v == null || !v.Exists() || v.Speed > 0.5f || !V14Pickup(v.Model.Hash)) continue;
            Vector3 max = v.Model.Dimensions.frontTopRight, min = v.Model.Dimensions.rearBottomLeft;
            Vector3 l = v.GetPositionOffset(p.Position);
            float len = max.Y - min.Y;
            // at the tail, or beside the back third
            if (Math.Abs(l.X) > max.X + 1.1f || l.Y < min.Y - 1.6f || l.Y > min.Y + len * 0.33f) continue;
            float y = min.Y + len * 0.2f;
            Vector3 from = v.GetOffsetPosition(new Vector3(0f, y, max.Z + 0.6f)), to = v.GetOffsetPosition(new Vector3(0f, y, min.Z));
            RaycastResult hit = World.Raycast(from, to, IntersectFlags.Vehicles, p);
            if (hit.DidHit && hit.HitEntity != null && hit.HitEntity.Handle == v.Handle) at = hit.HitPosition + new Vector3(0f, 0f, 0.45f);
            else at = v.GetOffsetPosition(new Vector3(0f, y, min.Z + (max.Z - min.Z) * 0.45f + 0.45f));
            return v;
        }
        return null;
    }

    static void ViCore__ReleaseBody(H hud) {}
    static void GTA6Hud__ReleaseBody(H hud)
    {
        V14Load(hud);
        Ped body = hud._bodyTarget;
        bool carried = hud._bodyHidden && (hud._bodyPhase == 3 || hud._bodyPhase == 4);
        ViCore__ReleaseBody(hud);
        if (!_v14Bed || !carried || body == null || !body.Exists()) return;
        Ped p = Game.Player.Character;
        if (p == null || !p.Exists() || p.IsDead || p.IsInVehicle()) return;
        try
        {
            Vector3 at;
            Vehicle v = V14Bed(p, out at);
            if (v == null) return;
            Function.Call(Hash.SET_ENTITY_COORDS_NO_OFFSET, body, at.X, at.Y, at.Z, false, false, false);
            Function.Call(Hash.SET_ENTITY_HEADING, body, v.Heading);
            Function.Call(Hash.SET_PED_TO_RAGDOLL, body, 1500, 3000, 0, false, false, false);
            Function.Call(Hash.SET_ENTITY_VELOCITY, body, 0f, 0f, -0.2f);
        }
        catch (Exception) { }
    }

    // ---- the mouse wheel changes weapon on foot -------------------------------------------------------------------------
    static uint[] _v14Guns;
    static int _v14GunCount, _v14ScrollAt;

    static int V14Order(uint hash)
    {
        switch (Function.Call<uint>(Hash.GET_WEAPONTYPE_GROUP, hash))
        {
            case 2685387236u: return 0;   // bare hands
            case 3566412244u: return 1;   // melee
            case 416676503u: return 2;    // pistols
            case 690389602u: return 3;    // stun gun
            case 3337201093u: return 4;   // smg
            case 860033945u: return 5;    // shotguns
            case 970310034u: return 6;    // rifles
            case 1159398588u: return 7;   // machine guns
            case 3082541095u: return 8;   // snipers
            case 2725924767u: return 9;   // heavy
            case 1548507267u: return 10;  // thrown
            default: return -1;
        }
    }

    static void V14ListGuns()
    {
        Array all = Enum.GetValues(typeof(WeaponHash));
        _v14Guns = new uint[all.Length];
        int[] order = new int[all.Length];
        _v14GunCount = 0;
        for (int i = 0; i < all.Length; i++)
        {
            uint h = (uint)(WeaponHash)all.GetValue(i);
            int o = V14Order(h);
            if (o < 0) continue;
            bool twice = false;
            for (int j = 0; j < _v14GunCount; j++) if (_v14Guns[j] == h) twice = true;
            if (twice) continue;
            int at = _v14GunCount++;
            while (at > 0 && order[at - 1] > o) { _v14Guns[at] = _v14Guns[at - 1]; order[at] = order[at - 1]; at--; }
            _v14Guns[at] = h;
            order[at] = o;
        }
    }

    // ViMinimapBridge.HudMenuOpen: our other scripts' menus set it too
    static FieldInfo _v14MenuField;
    static bool _v14MenuTried;
    static bool V14MenuUp(H hud)
    {
        if (hud._overlayMenuOpen) return true;
        try
        {
            if (!_v14MenuTried)
            {
                _v14MenuTried = true;
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < all.Length && _v14MenuField == null; i++)
                {
                    Type t = all[i].GetType("ViMinimapBridge", false);
                    if (t != null) _v14MenuField = t.GetField("HudMenuOpen", BindingFlags.Static | BindingFlags.Public);
                }
            }
            return _v14MenuField != null && (bool)_v14MenuField.GetValue(null);
        }
        catch (Exception) { return false; }
    }

    static void V14ScrollGun(H hud, Ped p)
    {
        if (!_v14Scroll || H._viWheelOff || p == null || !p.Exists() || p.IsDead || p.IsInVehicle() || p.IsRagdoll || H.UsingPad()) return;
        if (hud._wheelOpen || hud._trunkOpen || hud._shopOpen || hud._settingsOpen || hud._servicesPump != 0 || hud._consumeIndex >= 0
            || hud._bodyTarget != null || hud._radio.IsOpen || Game.IsPaused) return;
        // the game's own quick change is held off so one notch is one weapon (not while aiming: a scope zooms with it)
        if (!Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 25))
            for (int c = 14; c <= 17; c++) Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, c, true);
        int step = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 14) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 16) ? 1
            : Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 15) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 17) ? -1 : 0;
        if (step == 0) return;
        int now = Game.GameTime;
        if (now - _v14ScrollAt < 120 && now >= _v14ScrollAt) return;
        // the scroll is somebody else's: aiming (a scope's zoom), the phone, a menu, a cutscene, another camera
        if (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 25) || !Function.Call<bool>(Hash.IS_CONTROL_ENABLED, 0, 24)
            || !Function.Call<bool>(Hash.IS_PLAYER_CONTROL_ON, Game.Player) || hud.Hidden(p) || V14MenuUp(hud)
            || Function.Call<int>(Hash.GET_RENDERING_CAM) != -1 || Function.Call<bool>(Hash.IS_PED_RUNNING_MOBILE_PHONE_TASK, p)
            || Function.Call<int>(Hash.GET_NUMBER_OF_THREADS_RUNNING_THE_SCRIPT_WITH_THIS_HASH, Game.GenerateHash("cellphone_flashhand")) > 0) return;
        _v14ScrollAt = now;
        if (_v14Guns == null) V14ListGuns();
        uint cur = Function.Call<uint>(Hash.GET_SELECTED_PED_WEAPON, p);
        int from = 0;
        for (int i = 0; i < _v14GunCount; i++) if (_v14Guns[i] == cur) from = i;
        for (int n = 1; n < _v14GunCount; n++)
        {
            int i = ((from + step * n) % _v14GunCount + _v14GunCount) % _v14GunCount;
            uint g = _v14Guns[i];
            if (g != 2725352035u && (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, p, g, false) || H.NaEmpty(p, g))) continue;
            hud.RequestEquip(p, (WeaponHash)g);
            return;
        }
    }

    static void ViCore__UpdateAndDrawWeaponWheelCoreCore(H hud, Ped p) {}
    static void GTA6Hud__UpdateAndDrawWeaponWheelCoreCore(H hud, Ped p)
    {
        ViCore__UpdateAndDrawWeaponWheelCoreCore(hud, p);
        V14Load(hud);
        V14ScrollGun(hud, p);
    }

    // ---- beta 13 looked for the closest vehicle on every frame (trunk in front); four times a second is enough -----------
    // (no ViCore__ here: the body is replaced outright, step 124's own original stays UpdateHoodCore)
    static Vehicle _v14Near;
    static int _v14NearAt;
    static bool GTA6Hud__UpdateHood(H hud, Ped p)
    {
        H.V13Load();
        if (H._v13Front && Ref.TrunkEnabled && !Game.IsMissionActive && !p.IsInVehicle())
        {
            int now = Game.GameTime;
            if (now - _v14NearAt > 250 || now < _v14NearAt) { _v14NearAt = now; _v14Near = World.GetClosestVehicle(p.Position, 4.5f); }
            if (H.V13Front(_v14Near)) return false;
        }
        return hud.UpdateHoodCore(p);
    }

    // ---- cars lifting off in fast turns ------------------------------------------------------------------------------------
    // [Driving] BodyRoll (0.55) went on the anti-roll bar and on the height of the roll centre. A roll centre at about half
    // its height levers the inside wheels off the road. The lean stays with the bar and the softer springs.
    static bool _v14Wheels, _v14WheelsRead;
    static void ViCore__RetuneHandling(H hud, Vehicle v) {}
    static void GTA6Hud__RetuneHandling(H hud, Vehicle v)
    {
        if (!_v14WheelsRead && hud.Settings != null) { _v14WheelsRead = true; _v14Wheels = hud.Settings.GetValue("Driving", "KeepWheelsDown", true); }
        ViCore__RetuneHandling(hud, v);
        if (!_v14Wheels || v == null || !v.Exists()) return;
        int c = (int)v.ClassType;
        if (c == 8 || c == 13 || c == 14 || c == 15 || c == 16 || c == 21) return;
        HandlingData d = v.HandlingData;
        if (d == null || !d.IsValid) return;
        long at = d.MemoryAddress.ToInt64();
        if (at == 0L || !hud._handlingOriginal.ContainsKey(at)) return;
        float[] was = hud._handlingOriginal[at];
        float k = Math.Max(Ref.DrivingBodyRoll, 0.92f);
        if (Ref.DrivingBodyRoll > 1f) k = Ref.DrivingBodyRoll;
        if (Math.Abs(d.RollCenterHeightFront - was[0] * k) < 0.0001f && Math.Abs(d.RollCenterHeightRear - was[1] * k) < 0.0001f) return;
        d.RollCenterHeightFront = was[0] * k;
        d.RollCenterHeightRear = was[1] * k;
    }

    static bool _v14Point;
    static void ViCore__OnTickCoreCore(H hud, object sender, EventArgs e) {}
    static void GTA6Hud__OnTickCoreCore(H hud, object sender, EventArgs e)
    {
        if (!_v14Point)
        {
            _v14Point = true;
            CultureInfo own = Thread.CurrentThread.CurrentCulture;
            if (own.NumberFormat.NumberDecimalSeparator != ".")
            {
                CultureInfo point = (CultureInfo)own.Clone();
                point.NumberFormat.NumberDecimalSeparator = ".";
                point.NumberFormat.NumberGroupSeparator = ",";
                Thread.CurrentThread.CurrentCulture = point;
            }
        }
        ViCore__OnTickCoreCore(hud, sender, e);
    }
}
