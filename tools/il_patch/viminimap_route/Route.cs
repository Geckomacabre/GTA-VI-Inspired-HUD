using System;
using System.IO;
using GTA;
using GTA.Math;

// MiniMap on b0f58c2b. Read settings on the game thread, never in the renderer.
public class MiniMap : Script
{
    internal struct State { public int Stars, WantedMs; public bool SearchChasing; }
    private static string _settingsPath;
    private static int _viStarMode, _viCrimeAt;
    private static bool _viCrime;
    private static bool ViGtaViTint() => false;
    private static int ViReadStars() => 0;
    private double _wpX, _wpY;
    private int _routeNextSweep, _lastWpRoute;
    private bool _wasWaypoint, _routeLogged, _synthLogged, _missionRoute;
    private void ClearRoute() {}
    private void StepRoute(int now, bool waypoint, Vector3 pos, float speed) {}

    private static bool _v13Read, _v13OldRoute, _v13OldBlue;
    private double _v13X, _v13Y;
    private bool _v13Waypoint, _v13Mission;

    internal static int V13Stars()
    {
        if (!_v13Read && _settingsPath != null)
        {
            _v13Read = true;
            try
            {
                string[] lines = File.ReadAllLines(_settingsPath);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    int eq = line.IndexOf('=');
                    if (eq < 1) continue;
                    string key = line.Substring(0,eq).Trim();
                    bool off = line.Substring(eq+1).Trim() == "0";
                    if (string.Equals(key,"RefreshWaypoint",StringComparison.OrdinalIgnoreCase)) _v13OldRoute = off;
                    if (string.Equals(key,"LimitBlue",StringComparison.OrdinalIgnoreCase)) _v13OldBlue = off;
                }
            }
            catch (IOException) {}
            catch (UnauthorizedAccessException) {}
        }
        return ViReadStars();
    }

    internal void V13Route(int now, bool waypoint, Vector3 pos, float speed)
    {
        if (!_v13OldRoute)
        {
            double dx = _wpX - _v13X, dy = _wpY - _v13Y;
            if (waypoint != _v13Waypoint || _missionRoute != _v13Mission || (waypoint && dx*dx + dy*dy > 25))
            {
                // Discard the unfinished sweep as well as the published line. StepRoute
                // starts a fresh sample in this tick, even for active-to-active moves.
                ClearRoute();
                _routeNextSweep = now;
                _lastWpRoute = now;
                _routeLogged = _synthLogged = false;
                _wasWaypoint = _v13Waypoint = waypoint;
                _v13Mission = _missionRoute;
                _v13X = _wpX;
                _v13Y = _wpY;
            }
        }
        StepRoute(now, waypoint, pos, speed);
    }

    internal static int ViWantedMode(ref State st)
    {
        if (!ViGtaViTint()) return 0;
        int star = _viStarMode;
        if (st.Stars <= 0) return star == 5 ? 4 : 0;
        if (_viCrime && Environment.TickCount - _viCrimeAt < 1500) return 2;
        if (star == 1) return _v13OldBlue || st.WantedMs < 5000 ? 1 : (st.SearchChasing ? 2 : 3);
        if (star == 2) return 2;
        if (star == 3 || star == 4) return 3;
        if (st.WantedMs < 5000) return 1;
        return st.SearchChasing ? 2 : 3;
    }
}
