

using System;
using System.IO;
using GTA;
using GTA.Math;
using GTA6Hud;
using H = GTA6Hud.GTA6Hud;

public static class ViPromptDoor
{
    static bool _viPromptDoorDone;   // the patcher's marker
    static bool _viPdRead;
    static float _viPromptScale;
    static float _viDoorCone;
    static string _viPdLog;
    static int _viPdLastCar;
    static int _viPdLastDoor;
    static int _viPdLines;

    static void ViPdRead()
    {
        if (_viPdRead) return;
        _viPdRead = true;
        _viPromptDoorDone = true;
        _viPromptScale = 0.65f;
        _viDoorCone = 0.34f;
        try
        {
            string dir = null;
            try { dir = Path.GetDirectoryName(new Uri(typeof(H).Assembly.CodeBase).LocalPath); } catch { }
            if (dir == null || !File.Exists(Path.Combine(dir, "GTA6Hud.ini"))) dir = AppDomain.CurrentDomain.BaseDirectory;
            _viPdLog = Path.Combine(dir, "GTA6Hud.doors.log");
            ScriptSettings s = ScriptSettings.Load(Path.Combine(dir, "GTA6Hud.ini"));
            _viPromptScale = ViPdNumber(s.GetValue("Interact", "PromptScale", "0.65"), 0.65f);
            _viDoorCone = ViPdNumber(s.GetValue("Interact", "DoorCone", "0.34"), 0.34f);
        }
        catch
        {
        }
        if (_viPromptScale < 0.5f) _viPromptScale = 0.5f;
        if (_viPromptScale > 1.5f) _viPromptScale = 1.5f;
        if (_viDoorCone < -1f) _viDoorCone = -1f;
        if (_viDoorCone > 0.99f) _viDoorCone = 0.99f;
    }

    static float ViPdNumber(string v, float def)
    {
        float r;
        if (v != null && float.TryParse(v.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out r)) return r;
        return def;
    }

    // ---- 1. the prompt's size ----

    public static void GTA6Hud__DrawFocusedWorldMarker(H hud, float x, float y, string label, string glyph, string key, bool hold, bool dots, bool enabled)
    {
        ViPdRead();
        float k = _viPromptScale;
        if (k > 0.999f && k < 1.001f)
        {
            ViCore__DrawFocusedWorldMarker(hud, x, y, label, glyph, key, hold, dots, enabled);
            return;
        }
        UiFx.Scope scope = UiFx.Push(1f, k, x, y, 0f, 0f);
        try { ViCore__DrawFocusedWorldMarker(hud, x, y, label, glyph, key, hold, dots, enabled); }
        finally { scope.Dispose(); }
    }

    public static void ViCore__DrawFocusedWorldMarker(H hud, float x, float y, string label, string glyph, string key, bool hold, bool dots, bool enabled) { }

    // ---- 2. the door ----

    // the nearer front door (its window bone, as before, or the door's); all four only when the car has no front door bones
    public static Vector3 GTA6Hud__NearestDoorPosition(Vehicle veh, Vector3 from)
    {
        Vector3 result = veh.Position;
        float best = float.MaxValue;
        int pick = -1;
        for (int i = 0; i < 2; i++)
        {
            EntityBone door = veh.Bones[H.DoorBones[i]];
            if (door == null || !door.IsValid) continue;
            float d = Vector3.DistanceSquared(from, door.Position);
            if (d >= best) continue;
            EntityBone window = veh.Bones[H.WindowBones[i]];
            best = d;
            result = window != null && window.IsValid ? window.Position : door.Position;
            pick = i;
        }
        if (pick < 0)
        {
            for (int i = 2; i < 4; i++)
            {
                EntityBone door = veh.Bones[H.DoorBones[i]];
                if (door == null || !door.IsValid) continue;
                float d = Vector3.DistanceSquared(from, door.Position);
                if (d >= best) continue;
                EntityBone window = veh.Bones[H.WindowBones[i]];
                best = d;
                result = window != null && window.IsValid ? window.Position : door.Position;
                pick = i;
            }
        }
        if (pick < 0) return veh.Position;
        ViPdNote(veh, pick, (float)Math.Sqrt(best));
        return result;
    }

    static void ViPdNote(Vehicle veh, int pick, float dist)
    {
        int car = veh.Handle;
        if (car == _viPdLastCar && pick == _viPdLastDoor) return;
        _viPdLastCar = car;
        _viPdLastDoor = pick;
        ViPdRead();
        if (_viPdLog == null || _viPdLines > 400) return;
        _viPdLines++;
        try
        {
            string why = pick < 2 ? "the nearer front door" : "no front door bones: the nearest back door";
            File.AppendAllText(_viPdLog, DateTime.Now.ToString("HH:mm:ss") + " car " + car + " (" + veh.DisplayName + "): " + H.DoorBones[pick]
                + ", " + dist.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m from you (" + why + "); camera cone cos >= "
                + _viDoorCone.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "\r\n");
        }
        catch
        {
        }
    }

    // within reach, and the camera pointing roughly at the door (DoorCone), not within 26 degrees of it
    public static bool GTA6Hud__FacingDoor(Ped player, Vector3 door, float range)
    {
        ViPdRead();
        if (Vector3.Distance2D(player.Position, door) > range) return false;
        Vector3 to = door - GameplayCamera.Position;
        Vector3 dir = GameplayCamera.Direction;
        to.Z = 0f;
        dir.Z = 0f;
        if (to.Length() < 0.05f || dir.Length() < 0.05f) return true;
        to.Normalize();
        dir.Normalize();
        return Vector3.Dot(to, dir) > _viDoorCone;
    }
}
