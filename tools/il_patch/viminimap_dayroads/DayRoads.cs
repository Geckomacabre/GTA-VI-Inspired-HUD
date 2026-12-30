using System;
using System.IO;
using GTA;

// MiniMap on 39bfb451 (the first beta 14's). While wanted by day the map was one flat red or blue: the ground (156) and
// the roads (about 171) are nearly as light as each other, and the wanted colour (ViTint: colour * (light / 156) ^ 0.8)
// left 8 % between them. By day the difference from the ground is now five times as strong; at night, where the roads
// always stood out, nothing changes, and dusk goes from one to the other (_viNightF). MiniMap.settings WantedRoads=0: as before.
public class MiniMap : Script
{
    private static string _settingsPath;
    private static float _viNightF;
    private static bool _v15Read, _v15Off;

    // in ViTint, for Math.Pow(light / 156, 0.8)
    internal static double V15Light(double light, double power)
    {
        if (!_v15Read) V15Load();
        double before = Math.Pow(light, power);
        if (_v15Off) return before;
        double day = 0.88 + 4.6 * (light - 1.0);
        if (day < 0.5) day = 0.5;
        if (day > 1.8) day = 1.8;
        double night = _viNightF < 0f ? 0.0 : _viNightF > 1f ? 1.0 : _viNightF;
        return day + (before - day) * night;
    }

    internal static void V15Load()
    {
        if (_settingsPath == null) return;
        _v15Read = true;
        try
        {
            string[] lines = File.ReadAllLines(_settingsPath);
            for (int i = 0; i < lines.Length; i++)
            {
                int eq = lines[i].IndexOf('=');
                if (eq > 0 && string.Equals(lines[i].Substring(0, eq).Trim(), "WantedRoads", StringComparison.OrdinalIgnoreCase))
                    _v15Off = lines[i].Substring(eq + 1).Trim() == "0";
            }
        }
        catch (IOException) {}
        catch (UnauthorizedAccessException) {}
    }
}
