using System;
namespace MapBake
{
    static class Program
    {
        static int Main(string[] a)
        {
            if (a.Length < 1) { Console.WriteLine("mapbake extract <game folder> <raw.bin> | classify <raw.bin> <MiniMap.Data> <out folder> [x0 y0 x1 y1 preview]"); return 2; }
            if (a[0] == "extract") { Extract.Run(a[1], a[2]); return 0; }
            if (a[0] == "classify") { Classify.Run(a); return 0; }
            if (a[0] == "route") { RouteCmd.Run(a); return 0; }
            return 2;
        }
    }
}
