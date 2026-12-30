using System;
using System.Collections.Generic;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;

// MiniMap on 453790bc (beta 13's). Shops keep off the map's edge: every store, clothes shop, barber and gun shop of the
// city stood in a row along it. They still show inside the map; one with a route to it stays on the edge.
// MiniMap.settings ShopsAtEdge=1: as before. File reads on the game thread, once.
public class MiniMap : Script
{
    internal struct IconBlip { public float X, Y; public string Icon; public int Tint, Ent; public bool Edge; }
    private static string _settingsPath;
    private readonly List<IconBlip> _scanIcons;
    private bool TryAddGameIcon(int b, int spr, Ped player, Vehicle veh, Vector3 pos, string packIcon) => false;

    private static bool _v14Read, _v14Edge;

    internal static void V14Load()
    {
        if (_v14Read || _settingsPath == null) return;
        _v14Read = true;
        try
        {
            string[] lines = File.ReadAllLines(_settingsPath);
            for (int i = 0; i < lines.Length; i++)
            {
                int eq = lines[i].IndexOf('=');
                if (eq > 0 && string.Equals(lines[i].Substring(0, eq).Trim(), "ShopsAtEdge", StringComparison.OrdinalIgnoreCase))
                    _v14Edge = lines[i].Substring(eq + 1).Trim() == "1";
            }
        }
        catch (IOException) {}
        catch (UnauthorizedAccessException) {}
    }

    internal static bool V14Shop(int spr)
    {
        return spr == 52 || spr == 59 || spr == 71 || spr == 72 || spr == 73 || spr == 75 || spr == 93 || spr == 100
            || spr == 110 || spr == 121 || spr == 313 || spr == 361;
    }

    internal bool V14Icon(int b, int spr, Ped player, Vehicle veh, Vector3 pos, string packIcon)
    {
        int before = _scanIcons.Count;
        bool done = TryAddGameIcon(b, spr, player, veh, pos, packIcon);
        V14Load();
        if (_v14Edge || !V14Shop(spr) || _scanIcons.Count != before + 1) return done;
        IconBlip icon = _scanIcons[before];
        if (!icon.Edge || Function.Call<bool>(Hash.DOES_BLIP_HAVE_GPS_ROUTE, b)) return done;
        float dx = icon.X - pos.X, dy = icon.Y - pos.Y;
        if (dx * dx + dy * dy >= 250000f) { _scanIcons.RemoveAt(before); return done; }
        icon.Edge = false;
        _scanIcons[before] = icon;
        return done;
    }
}
