

using System;
using System.IO;
using GTA;
using GTA.Math;
using GTA6Hud;
using H = GTA6Hud.GTA6Hud;

public static class ViAimRay
{
    static bool _viAimRayDone;   // the patcher's marker
    static bool _viArRead;
    static bool _viArOn;
    static int _viArFrame;
    static bool _viArHit;
    static Vector3 _viArAt;
    static int _viArEntity;

    static void ViArRead()
    {
        if (_viArRead) return;
        _viArRead = true;
        _viAimRayDone = true;
        _viArOn = true;
        try
        {
            string dir = null;
            try { dir = Path.GetDirectoryName(new Uri(typeof(H).Assembly.CodeBase).LocalPath); } catch { }
            if (dir == null || !File.Exists(Path.Combine(dir, "GTA6Hud.ini"))) dir = AppDomain.CurrentDomain.BaseDirectory;
            ScriptSettings s = ScriptSettings.Load(Path.Combine(dir, "GTA6Hud.ini"));
            string v = s.GetValue("Interact", "AimRay", "true");
            if (v != null && (v.Trim().Equals("false", StringComparison.OrdinalIgnoreCase) || v.Trim() == "0")) _viArOn = false;
        }
        catch
        {
        }
    }

    // the ray, once a frame
    static bool ViArAim()
    {
        ViArRead();
        if (!_viArOn) return false;
        int f = Game.FrameCount;
        if (f == _viArFrame) return _viArHit;
        _viArFrame = f;
        _viArHit = false;
        _viArEntity = 0;
        try
        {
            Ped me = Game.Player.Character;
            Vector3 from = GameplayCamera.Position;
            Vector3 dir = GameplayCamera.Direction;
            if (dir.Length() < 0.1f) return false;
            RaycastResult r = World.Raycast(from, dir, 8f, IntersectFlags.Map | IntersectFlags.Vehicles | IntersectFlags.Objects | IntersectFlags.Pickups, me);
            if (!r.DidHit) return false;
            _viArHit = true;
            _viArAt = r.HitPosition;
            Entity e = r.HitEntity;
            if (e != null) _viArEntity = e.Handle;
        }
        catch
        {
            _viArHit = false;
        }
        return _viArHit;
    }

    public static bool GTA6Hud__Focused(Vector3 position)
    {
        if (ViCore__Focused(position)) return true;
        if (!ViArAim()) return false;
        if (Vector3.Distance(position, GameplayCamera.Position) > 6f) return false;
        return Vector3.Distance(position, _viArAt) < 0.45f;
    }

    public static bool ViCore__Focused(Vector3 position) { return false; }

    public static bool GTA6Hud__FacingDoor(Ped player, Vector3 door, float range)
    {
        if (ViCore__FacingDoor(player, door, range)) return true;
        if (Vector3.Distance2D(player.Position, door) > range) return false;
        if (!ViArAim() || _viArEntity == 0) return false;
        Entity e = Entity.FromHandle(_viArEntity);
        if (!(e is Vehicle)) return false;
        return Vector3.Distance(door, _viArAt) < 1.8f;
    }

    public static bool ViCore__FacingDoor(Ped player, Vector3 door, float range) { return false; }

    public static Vector3 GTA6Hud__NearestDoorPosition(Vehicle veh, Vector3 from)
    {
        if (veh != null && ViArAim() && _viArEntity != 0 && _viArEntity == veh.Handle)
            return ViCore__NearestDoorPosition(veh, _viArAt);
        return ViCore__NearestDoorPosition(veh, from);
    }

    public static Vector3 ViCore__NearestDoorPosition(Vehicle veh, Vector3 from) { return from; }

    // GTA6Hud.doors.log (step 28's ViPdNote, body replaced): it remembered one car, so with two cars near (the prompt asks
    // for each, every frame) it logged a "change" every frame and hit its 400-line cap in seconds (16:02:41, BUFFALO02 /
    // HUNTLEY). Now the last door per car, and a line only when that car's door really changes.
    static System.Collections.Generic.Dictionary<int, int> _viArDoors;

    public static void GTA6Hud__ViPdNote(Vehicle veh, int pick, float dist)
    {
        int car = veh.Handle;
        if (_viArDoors == null) _viArDoors = new System.Collections.Generic.Dictionary<int, int>();
        int last;
        if (_viArDoors.TryGetValue(car, out last) && last == pick) return;
        if (_viArDoors.Count > 64) _viArDoors.Clear();
        _viArDoors[car] = pick;
        H.ViPdRead();
        if (H._viPdLog == null || H._viPdLines > 400) return;
        H._viPdLines++;
        try
        {
            string why = pick < 2 ? "the nearer front door" : "no front door bones: the nearest back door";
            string aim = ViArAim() && _viArEntity == car ? ", picked at the aim point" : "";
            File.AppendAllText(H._viPdLog, DateTime.Now.ToString("HH:mm:ss") + " car " + car + " (" + veh.DisplayName + "): " + H.DoorBones[pick]
                + ", " + dist.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m (" + why + aim + "); camera cone cos >= "
                + H._viDoorCone.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "\r\n");
        }
        catch
        {
        }
    }
}
