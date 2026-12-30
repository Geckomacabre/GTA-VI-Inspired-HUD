

using System;
using System.Diagnostics;

public static class ViTick
{
    public static bool _viTickDone;
    public static long _vtT0;

    public static int VtTick()
    {
        long t = Stopwatch.GetTimestamp();
        if (_vtT0 == 0) _vtT0 = t == 0 ? 1 : t;
        long ms = (t - _vtT0) * 1000L / Stopwatch.Frequency;
        return (int)(1000000L + ms);
    }
}
