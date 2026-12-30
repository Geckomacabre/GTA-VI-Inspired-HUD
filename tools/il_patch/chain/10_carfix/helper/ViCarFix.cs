

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;

public static class ViCarFix
{
    public static bool _viCarFixDone;          // the patcher's marker

    const int DrivenMax = 200;                 // cars remembered as driven, newest kept
    const int SlimJimPrice = 125;              // the clerk's prices (GTA6Hud's shop menu)
    const int KeyClonerPrice = 2500;

    static H _vcfHud;                          // for NeedsDoorUnlock, which is static
    static bool _vcfLoaded, _vcfCfg;
    static string _vcfRegPath, _vcfDrivenPath;
    static HashSet<string> _vcfRegistered, _vcfDriven;
    static List<string> _vcfRegList, _vcfDrivenList;
    static int _vcfLastDriven;
    static float _vcfCut;
    static int _vcfMax;
    static int _vcfHintCar, _vcfHintAt;
    static bool _vcfSlimTipShown;              // the slim jim tip: once a session
    static int _vcfClerkScanAt;
    static Ped _vcfClerk;

    // ---- whose car it is ----

    // "PLATE|model", or null when the plate can't be read.
    static string ViCfKey(Vehicle car)
    {
        try
        {
            string plate = car.Mods.LicensePlate;
            if (plate == null) return null;
            plate = plate.Trim().ToUpperInvariant();
            if (plate.Length == 0) return null;
            return plate + "|" + car.Model.Hash.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        catch
        {
            return null;
        }
    }

    static void ViCfLoad(H hud)
    {
        if (_vcfLoaded || hud == null || hud._hudDir == null) return;
        _vcfLoaded = true;
        _vcfRegistered = new HashSet<string>();
        _vcfDriven = new HashSet<string>();
        _vcfRegList = new List<string>();
        _vcfDrivenList = new List<string>();
        try
        {
            _vcfRegPath = GTA6Hud.HudPaths.Save(hud._hudDir, "registered_cars.txt");
            _vcfDrivenPath = GTA6Hud.HudPaths.Save(hud._hudDir, "driven_cars.txt");
            ViCfRead(_vcfRegPath, _vcfRegistered, _vcfRegList);
            ViCfRead(_vcfDrivenPath, _vcfDriven, _vcfDrivenList);
        }
        catch
        {
        }
    }

    static void ViCfRead(string path, HashSet<string> set, List<string> list)
    {
        if (path == null || !File.Exists(path)) return;
        string[] lines = File.ReadAllLines(path);
        for (int i = 0; i < lines.Length; i++)
        {
            string s = lines[i].Trim();
            if (s.Length == 0 || s.IndexOf('|') < 0 || set.Contains(s)) continue;
            set.Add(s);
            list.Add(s);
        }
    }

    static void ViCfWrite(string path, List<string> list)
    {
        if (path == null) return;
        try
        {
            string[] lines = new string[list.Count];
            for (int i = 0; i < list.Count; i++) lines[i] = list[i];
            File.WriteAllLines(path, lines);
        }
        catch
        {
        }
    }

    static H.CarProfile ViCore__ProfileOf(H hud, Vehicle v) { return null; }

    // ProfileOf rebuilds a car's lock, alarm and tracker from its handle, so a registered car could come back with a
    // tracker in a later session, and selling it to the fence would then report it. A registered car's profile is
    // always unlocked, with no alarm and no tracker. Checked only while the profile still has one of them, so a
    // cleaned profile costs nothing more.
    static H.CarProfile GTA6Hud__ProfileOf(H hud, Vehicle v)
    {
        H.CarProfile p = ViCore__ProfileOf(hud, v);
        if (p != null && (p.Tier != H.LockTier.Unlocked || p.Alarm || p.Tracker) && ViCfRegistered(hud, v))
        {
            p.Tier = H.LockTier.Unlocked;
            p.Alarm = false;
            p.Tracker = false;
        }
        return p;
    }

    static bool ViCfRegistered(H hud, Vehicle car)
    {
        ViCfLoad(hud);
        if (_vcfRegistered == null || car == null || !car.Exists()) return false;
        string key = ViCfKey(car);
        return key != null && _vcfRegistered.Contains(key);
    }

    // The player's car: driven before (any session), registered, or blipped as a personal vehicle.
    static bool ViCfIsOurs(H hud, Vehicle car)
    {
        if (car == null || !car.Exists()) return false;
        ViCfLoad(hud);
        string key = ViCfKey(car);
        if (key != null && _vcfRegistered != null && (_vcfRegistered.Contains(key) || _vcfDriven.Contains(key))) return true;
        // Personal vehicle blips: the story characters' own cars, GTA6Hud's bought and rented cars, and the saved cars
        // of garage mods.
        int blip = Function.Call<int>(Hash.GET_BLIP_FROM_ENTITY, car);
        if (blip != 0)
        {
            int sprite = Function.Call<int>(Hash.GET_BLIP_SPRITE, blip);
            if (sprite == 225 || sprite == 226) return true;
        }
        return false;
    }

    static bool ViCore__AlreadyOpened(H hud, Ped player, Vehicle car) { return false; }

    static bool GTA6Hud__AlreadyOpened(H hud, Ped player, Vehicle car)
    {
        if (ViCore__AlreadyOpened(hud, player, car)) return true;
        if (car == null || hud.IsLotVehicle(car)) return false;   // the dealer's and the meets' cars stay theirs
        return ViCfIsOurs(hud, car);
    }

    static void ViCore__RememberOpenedCar(H hud, Ped player) { }

    // Every tick: the cars the player drives are remembered between sessions, so walking back to one (a garage car,
    // the car you came in) never needs a break-in.
    static void GTA6Hud__RememberOpenedCar(H hud, Ped player)
    {
        _vcfHud = hud;
        ViCore__RememberOpenedCar(hud, player);
        if (player == null || !player.Exists() || !player.IsInVehicle()) return;
        Vehicle car = player.CurrentVehicle;
        if (car == null || !car.Exists() || car.Handle == _vcfLastDriven) return;
        if (player.SeatIndex != VehicleSeat.Driver) return;
        _vcfLastDriven = car.Handle;
        ViCfLoad(hud);
        if (_vcfDriven == null) return;
        string key = ViCfKey(car);
        if (key == null || _vcfDriven.Contains(key)) return;
        _vcfDriven.Add(key);
        _vcfDrivenList.Add(key);
        while (_vcfDrivenList.Count > DrivenMax)
        {
            _vcfDriven.Remove(_vcfDrivenList[0]);
            _vcfDrivenList.RemoveAt(0);
        }
        ViCfWrite(_vcfDrivenPath, _vcfDrivenList);
    }

    static bool ViCore__NeedsDoorUnlock(Vehicle car) { return false; }

    // A locked car of the player's own is unlocked as they come near it, instead of getting the break-in prompts.
    static bool GTA6Hud__NeedsDoorUnlock(Vehicle car)
    {
        if (!ViCore__NeedsDoorUnlock(car)) return false;
        H hud = _vcfHud;
        if (hud == null || hud.IsLotVehicle(car)) return true;
        Ped player = Game.Player.Character;
        if (!hud.AlreadyOpened(player, car)) return true;
        car.LockStatus = VehicleLockStatus.Unlocked;
        return false;
    }

    // WAiNK (off by default): never the player's own cars, mission cars or the dealer's lot.
    static Vehicle GTA6Hud__NearestScannable(H hud, Ped player)
    {
        Vehicle result = null;
        float best = GTA6Hud.Ref.WainkScanRange;
        Vehicle[] cars = World.GetNearbyVehicles(player.Position, GTA6Hud.Ref.WainkScanRange);
        for (int i = 0; i < cars.Length; i++)
        {
            Vehicle v = cars[i];
            if (v == null || !v.Exists() || v.IsDead || v == player.CurrentVehicle) continue;
            float d = Vector3.Distance(player.Position, v.Position);
            if (d >= best || !hud.LookingAtPart(player, v.Position, GTA6Hud.Ref.WainkScanRange)) continue;
            if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, v) || hud.IsLotVehicle(v) || hud.AlreadyOpened(player, v)) continue;
            result = v;
            best = d;
        }
        return result;
    }

    // ---- registering ----

    // Takes the cash, then the bank (BuckMe), like the shops. The car is saved as the player's, so it is never locked
    // again; its alarm and tracker go.
    static void GTA6Hud__RegisterCar(H hud, Vehicle car, H.CarProfile p)
    {
        if (car == null || !car.Exists() || p == null) return;
        if (ViCfRegistered(hud, car))
        {
            H.Notify("Already registered to you.");
            return;
        }
        int cost = Math.Max(0, p.RegisterCost);
        if (hud._wallet.Available < cost)
        {
            H.Notify("~r~Not enough money.");
            return;
        }
        if (!hud._wallet.TrySpend(cost))
        {
            H.Notify("~r~Payment failed.");
            return;
        }
        hud.PlayPickupSound();
        string key = ViCfKey(car);
        if (key != null && _vcfRegistered != null && !_vcfRegistered.Contains(key))
        {
            _vcfRegistered.Add(key);
            _vcfRegList.Add(key);
            ViCfWrite(_vcfRegPath, _vcfRegList);
        }
        p.Tier = H.LockTier.Unlocked;
        p.Alarm = false;
        p.Tracker = false;
        hud._carProfiles[car.Handle] = p;
        hud._openedCars.Add(car.Handle);
        car.LockStatus = VehicleLockStatus.Unlocked;
        Function.Call(Hash.SET_VEHICLE_HAS_BEEN_OWNED_BY_PLAYER, car, true);
        Function.Call(Hash.SET_VEHICLE_IS_STOLEN, car, false);
        try
        {
            GTA6Hud.TrunkStorage.ClaimPersonalIfUnset(car.Mods.LicensePlate, car.Model.Hash);
        }
        catch
        {
        }
        H.Notify("~g~Registered. It is yours now.");
    }

    // ---- the fence ----

    static void ViCfCfg(H hud)
    {
        if (_vcfCfg) return;
        _vcfCfg = true;
        _vcfCut = 0.12f;
        _vcfMax = 12000;
        try
        {
            // As Ref.G reads its floats (private, so not callable from here): the invariant culture first, then a
            // comma read as a point, so 0.12 is 0.12 on a Windows set to a comma decimal.
            string cut = hud.Settings.GetValue("Fence", "PayoutCut", "0.12");
            float v;
            if (cut != null && (float.TryParse(cut, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)
                || float.TryParse(cut.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
                && !float.IsNaN(v) && !float.IsInfinity(v))
                _vcfCut = v;
            _vcfMax = hud.Settings.GetValue("Fence", "PayoutMax", 12000);
        }
        catch
        {
        }
        if (_vcfCut < 0f) _vcfCut = 0f;
        if (_vcfCut > 1f) _vcfCut = 1f;
        if (_vcfMax < 0) _vcfMax = 0;
    }

    // A cut of the car's value (the class's price by its top speed), at most PayoutMax; a wreck pays less, as before.
    static int GTA6Hud__FencePayout(H hud, Vehicle car, H.CarProfile p)
    {
        ViCfCfg(hud);
        float health = car.BodyHealth / 1000f;
        if (health < 0f) health = 0f;
        if (health > 1f) health = 1f;
        float condition = 1f - (1f - health) * GTA6Hud.Ref.FenceWreckedPenalty;
        float price = p.FenceValue * _vcfCut;
        if (_vcfMax > 0 && price > _vcfMax) price = _vcfMax;
        return Math.Max(100, (int)(price * condition));
    }

    // The fence's panel: a registered car says so; the price to register is red only when cash and bank together fall short.
    static void GTA6Hud__DrawFencePanel(H hud, Vehicle car, H.CarProfile p, int pay)
    {
        bool registered = ViCfRegistered(hud, car);
        bool tracker = p.Tracker && !registered;
        float w = GTA6Hud.Lay.U(GTA6Hud.Ref.WainkPanelW);
        float rowH = GTA6Hud.Lay.U(GTA6Hud.Ref.WainkRowH);
        float x = GTA6Hud.Lay.CanvasWidth - w - GTA6Hud.Lay.U(GTA6Hud.Ref.WainkPanelRight);
        float y = GTA6Hud.Lay.U(GTA6Hud.Ref.WainkPanelTop);
        hud.RoundPanel(x, y, w, rowH * (tracker ? 5.2f : 4.2f), GTA6Hud.Lay.U(6f), GTA6Hud.RefColor.WainkPanel);
        float lx = x + GTA6Hud.Lay.U(10f);
        float rx = x + w - GTA6Hud.Lay.U(10f);
        float ty = y + GTA6Hud.Lay.U(7f);
        hud.DrawTextAtCanvasY("FENCE", lx, ty, GTA6Hud.Ref.WainkTitleCap, GTA6Hud.RefColor.WainkTitle, Alignment.Left);
        hud.DrawTextAtCanvasY(car.LocalizedName.ToUpperInvariant(), rx, ty, GTA6Hud.Ref.WainkTitleCap, GTA6Hud.RefColor.WainkText, Alignment.Right);
        ty += rowH * 1.5f;
        hud.Row(lx, rx, ref ty, rowH, "SELL  [E]", "$" + pay.ToString("N0"), GTA6Hud.RefColor.WainkGood);
        if (registered)
            hud.Row(lx, rx, ref ty, rowH, "REGISTER", "YOURS", GTA6Hud.RefColor.WainkGood);
        else
            hud.Row(lx, rx, ref ty, rowH, "REGISTER  [R]", "$" + p.RegisterCost.ToString("N0"),
                hud._wallet.Available >= p.RegisterCost ? GTA6Hud.RefColor.WainkText : GTA6Hud.RefColor.WainkBad);
        if (tracker) hud.Row(lx, rx, ref ty, rowH, "TRACKER", "WILL BE REPORTED", GTA6Hud.RefColor.WainkBad);
    }

    // ---- what a locked car needs ----

    // Once per car (again after 30 s): why it won't open, and where to get the tool.
    static void ViCfLockHint(H hud, Vehicle car, bool slimJimNeeded)
    {
        if (car == null || !car.Exists()) return;
        int now = Game.GameTime;
        if (car.Handle == _vcfHintCar && now - _vcfHintAt < 30000) return;
        _vcfHintCar = car.Handle;              // looked at once per car per 30 s, tip or not (HasSlimJim reads a file)
        _vcfHintAt = now;
        string tip = null;
        if (H.ViCloneElectronic(hud, car))
        {
            if (!hud._keyCloner)
            {
                int left = GTA6Hud.Ref.FenceSalesForKeyCloner - hud._fenceSales;
                tip = "Electronic lock: a slim jim won't open it. Buy a key cloner from a store clerk ($"
                    + KeyClonerPrice.ToString("N0") + ")"
                    + (GTA6Hud.Ref.FenceEnabled && left > 0 ? ", or sell " + left + (left == 1 ? " more car" : " more cars") + " to a fence." : ".");
            }
        }
        else if (slimJimNeeded && !_vcfSlimTipShown && !hud.HasSlimJim)
        {
            // Most locked cars take a slim jim, and SMASH WINDOW always works: a reminder once a session, not at every door.
            _vcfSlimTipShown = true;
            tip = "A slim jim opens it quietly: $" + SlimJimPrice + " from a store clerk.";
        }
        if (tip != null) hud.ShowTip(tip, 7000);
    }

    static void ViCore__DrawEntryChoice(H hud, Vehicle car, float offset, string text, string iconFile, string glyph, string key, bool enabled) { }

    static void GTA6Hud__DrawEntryChoice(H hud, Vehicle car, float offset, string text, string iconFile, string glyph, string key, bool enabled)
    {
        ViCore__DrawEntryChoice(hud, car, offset, text, iconFile, glyph, key, enabled);
        if (text == "CLONE KEY") ViCfLockHint(hud, car, true);
    }

    static void ViCore__HandleEntry(H hud, Ped player, Vehicle car, H.CarProfile p) { }

    static void GTA6Hud__HandleEntry(H hud, Ped player, Vehicle car, H.CarProfile p)
    {
        ViCore__HandleEntry(hud, player, car, p);
        if (p != null && p.Tier == H.LockTier.Electronic) ViCfLockHint(hud, car, false);   // WAiNK's own slim jim needs none
    }

    // ---- the store counter ----

    static bool ViCore__UpdateShelfPurchases(H hud, Ped player) { return false; }

    // The candy on the counter sits right in front of the clerk, and the shelves come first, so hold E bought a
    // chocolate instead of opening the clerk's menu. While the clerk is in view and the camera points at the clerk at least
    // as much as at the shelf, the shelf gives way and the clerk's STAFF MEMBER prompt shows.
    static bool GTA6Hud__UpdateShelfPurchases(H hud, Ped player)
    {
        if (ViCfClerkWins(hud, player))
        {
            hud._shelfTarget = -1;
            hud._worldItemHold = 0f;
            return false;
        }
        return ViCore__UpdateShelfPurchases(hud, player);
    }

    static bool ViCfClerkWins(H hud, Ped player)
    {
        if (!GTA6Hud.Ref.StoreBuyEnabled || player == null || !player.Exists() || player.IsInVehicle() || hud.Armed(player)) return false;
        int spot = hud.FindShelfSpot(player);
        if (spot < 0) return false;
        int now = Game.GameTime;
        if (now >= _vcfClerkScanAt || now < _vcfClerkScanAt - 1000)
        {
            _vcfClerkScanAt = now + 250;
            _vcfClerk = null;
            float best = 5.5f;
            Ped[] peds = World.GetNearbyPeds(player.Position, 5.5f);
            for (int i = 0; i < peds.Length; i++)
            {
                Ped q = peds[i];
                if (q == null || !q.Exists() || q.IsDead || q.IsInCombat || !H.IsClerk(q) || !H.InConvenienceStore(q.Position)) continue;
                if (hud._threatClerk != null && q == hud._threatClerk) continue;
                float d = Vector3.Distance(q.Position, player.Position);
                if (d < best && Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY, player, q, 17))
                {
                    best = d;
                    _vcfClerk = q;
                }
            }
        }
        Ped clerk = _vcfClerk;
        if (clerk == null || !clerk.Exists() || clerk.IsDead) return false;
        Vector3 at = H.ClerkFocusPoint(clerk);
        if (!H.Focused(at)) return false;
        if (ViCfMasked(player)) return false;  // the clerk won't serve a mask (StaffRefuses): the shelf stays open
        Vector3 cam = GameplayCamera.Position;
        Vector3 dir = GameplayCamera.Direction;
        float toClerk = ViCfAngle(at - cam, dir);
        float toShelf = ViCfAngle(H.ShelfSpots[spot].Position - cam, dir);
        return toClerk <= toShelf + 3f;
    }

    // StaffRefuses' test, without its tip.
    static bool ViCfMasked(Ped player)
    {
        GTA6Hud.Clothing.ResolveMaskSlot(player);
        GTA6Hud.Clothing.Slot[] slots = GTA6Hud.Clothing.Slots;
        for (int i = 0; i < slots.Length; i++)
            if (slots[i].Id == "mask" && GTA6Hud.Clothing.IsWorn(player, slots[i])) return true;
        return false;
    }

    // Degrees between a direction and the camera's.
    static float ViCfAngle(Vector3 v, Vector3 dir)
    {
        float len = v.Length();
        if (len < 0.05f) return 0f;
        float dot = Vector3.Dot(v / len, dir);
        if (dot > 1f) dot = 1f;
        if (dot < -1f) dot = -1f;
        return (float)(Math.Acos(dot) * 180.0 / Math.PI);
    }
}
