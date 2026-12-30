

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using H = GTA6Hud.GTA6Hud;

public static class ViPlaces
{
    static bool _viPlacesDone;      // the patcher's marker
    const int KindCar = 1, KindGoods = 2;
    const int SpriteCar = 686, SpriteGoods = 687;   // GTA's online-only roulette numbers: nothing in story mode uses them

    static bool _viPlRead, _viPlGameBlips;
    static List<Vector3> _viPlAt;
    static List<int> _viPlKind;
    static List<string> _viPlName;
    static List<Blip> _viPlBlips;
    static bool _viPlBlipsOn;
    static int _viPlGameScanAt, _viPlGoodsScanAt;
    static Blip[] _viPlGameCar, _viPlGameGoods;

    // ---------------------------------------------------------------- the file
    static void ViPlLoad(H hud)
    {
        if (_viPlRead) return;
        _viPlRead = true;
        _viPlAt = new List<Vector3>();
        _viPlKind = new List<int>();
        _viPlName = new List<string>();
        string file = "Hud\\World\\places.txt";
        try
        {
            file = hud.Settings.GetValue<string>("Places", "File", file);
            _viPlGameBlips = hud.Settings.GetValue<bool>("Fence", "GameBlips", false);
        }
        catch (Exception) { }
        string path = file;
        try
        {
            if (!Path.IsPathRooted(path)) path = Path.Combine(Path.GetDirectoryName(hud.HudDir), file);
            if (!File.Exists(path)) { hud.WorldLog("places: no " + path + (_viPlGameBlips ? "" : "; the fence works nowhere")); return; }
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].Trim();
                if (l.Length == 0 || l[0] == '#' || l[0] == ';') continue;
                string[] f = l.Split('\t');
                if (f.Length < 6) continue;
                int kind = f[0].Trim().ToUpperInvariant() == "CAR" ? KindCar : f[0].Trim().ToUpperInvariant() == "GOODS" ? KindGoods : 0;
                if (kind == 0) continue;
                float x, y, z;
                if (!float.TryParse(f[1], NumberStyles.Float, CultureInfo.InvariantCulture, out x)) continue;
                if (!float.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out y)) continue;
                if (!float.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out z)) continue;
                _viPlAt.Add(new Vector3(x, y, z));
                _viPlKind.Add(kind);
                _viPlName.Add(f[5].Trim());
            }
            hud.WorldLog("places: " + _viPlAt.Count + " fence places from " + path + (_viPlGameBlips ? ", and the game's garage / car wash blips" : ""));
        }
        catch (Exception e) { hud.WorldLog("places: " + path + ": " + e.Message); }
    }

    // ---------------------------------------------------------------- the blips
    static void ViPlBlipsOn()
    {
        if (_viPlBlipsOn) return;
        _viPlBlipsOn = true;
        ViPlClearOld();
        _viPlBlips = new List<Blip>();
        for (int i = 0; i < _viPlAt.Count; i++)
        {
            Blip b = World.CreateBlip(_viPlAt[i]);
            if (b == null) continue;
            b.Sprite = (BlipSprite)(_viPlKind[i] == KindCar ? SpriteCar : SpriteGoods);
            b.Color = BlipColor.Green;
            b.IsShortRange = true;
            b.Name = _viPlName[i];
            _viPlBlips.Add(b);
        }
    }

    static void ViPlBlipsOff()
    {
        if (!_viPlBlipsOn) return;
        _viPlBlipsOn = false;
        if (_viPlBlips != null)
            for (int i = 0; i < _viPlBlips.Count; i++)
                if (_viPlBlips[i] != null && _viPlBlips[i].Exists()) _viPlBlips[i].Delete();
        _viPlBlips = null;
    }

    // a reload of the scripts leaves the last run's blips behind: ours are the only ones with these numbers
    static void ViPlClearOld()
    {
        Blip[] old = World.GetAllBlips((BlipSprite)SpriteCar, (BlipSprite)SpriteGoods);
        for (int i = 0; i < old.Length; i++)
            if (old[i] != null && old[i].Exists()) old[i].Delete();
    }

    // the nearest place of this kind within range (and the game's blips, with [Fence] GameBlips): its distance, or -1
    static float ViPlNear(Vector3 p, int kind, Blip[] game)
    {
        float best = -1f, range = GTA6Hud.Ref.FenceRange;
        for (int i = 0; i < _viPlAt.Count; i++)
        {
            if (_viPlKind[i] != kind) continue;
            float d = Vector3.Distance(p, _viPlAt[i]);
            if (d < range && (best < 0f || d < best)) best = d;
        }
        if (game != null)
            for (int i = 0; i < game.Length; i++)
            {
                if (game[i] == null || !game[i].Exists()) continue;
                float d = Vector3.Distance(p, game[i].Position);
                if (d < range && (best < 0f || d < best)) best = d;
            }
        return best;
    }

    // ---------------------------------------------------------------- the car fence
    public static void GTA6Hud__UpdateFence(H hud, Ped player)
    {
        _viPlacesDone = true;
        ViPlLoad(hud);
        if (!GTA6Hud.Ref.FenceEnabled) { ViPlBlipsOff(); return; }
        ViPlBlipsOn();
        if (H.ViFenceTick(player) || player == null || !player.Exists() || player.IsDead) return;
        hud.LoadFence();
        hud.LoadTools();
        hud.UpdateTrackerRemoval(player);
        Vehicle car = player.CurrentVehicle;
        if (car == null || !car.Exists() || player.SeatIndex != VehicleSeat.Driver) return;
        if (_viPlGameBlips)
        {
            int now = Game.GameTime;
            if (now >= _viPlGameScanAt || _viPlGameCar == null)
            {
                _viPlGameScanAt = now + 1000;
                _viPlGameCar = World.GetNearbyBlips(player.Position, GTA6Hud.Ref.FenceRange * 4f, H.FenceSprites);
            }
        }
        if (ViPlNear(player.Position, KindCar, _viPlGameBlips ? _viPlGameCar : null) < 0f) return;
        H.CarProfile p = hud.ProfileOf(car);
        int pay = hud.FencePayout(car, p);
        hud.DrawFencePanel(car, p, pay);
        if (hud.InteractionPressed((GTA.Control)51, Keys.E)) hud.SellToFence(player, car, p, pay);
        else if (hud.InteractionPressed((GTA.Control)23, Keys.R)) hud.RegisterCar(car, p);
    }

    // ---------------------------------------------------------------- the goods fence
    public static void GTA6Hud__UpdateGoodsFence(H hud, Ped player)
    {
        if (hud._goodsValue <= 0 || player.IsInVehicle() || player.IsDead || !GTA6Hud.Ref.FenceEnabled) return;
        ViPlLoad(hud);
        if (_viPlGameBlips)
        {
            int now = Game.GameTime;
            if (now >= _viPlGoodsScanAt || _viPlGameGoods == null)
            {
                _viPlGoodsScanAt = now + 1000;
                _viPlGameGoods = World.GetNearbyBlips(player.Position, GTA6Hud.Ref.FenceRange * 2f, H.FenceSprites);
            }
        }
        if (ViPlNear(player.Position, KindGoods, _viPlGameBlips ? _viPlGameGoods : null) < 0f) return;
        hud.DrawShopPrompt("SELL GOODS  $" + hud._goodsValue.ToString("N0", CultureInfo.InvariantCulture));
        if (!hud.InteractionPressed((GTA.Control)203, Keys.E)) return;
        int value = hud._goodsValue;
        GTA6Hud.PlayerCash.Money += value;
        hud.ChEvent("fencegoods", 1);
        hud.ChEvent("fencecash", value);
        hud.CrimeCash(value);
        hud.PlayPickupSound();
        hud.WorldLog("fence bought " + hud._goodsCount + " goods for $" + value);
        hud._goodsValue = 0;
        hud._goodsCount = 0;
        hud.SaveGoods();
        if (hud._wl.Next(100) < 65) hud.GiveFenceTip(player);
    }
}
