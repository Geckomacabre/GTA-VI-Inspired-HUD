using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Reflection;

static class Program
{
    static int Main(string[] args)
    {
        if (args.Length < 2) { Console.WriteLine("bridgetest <ViMap3D.dll> <out.png> [x y headingDegrees [night]]"); return 2; }
        Assembly asm = Assembly.LoadFrom(args[0]);
        Type t = asm.GetType("ViMap3D.CityMap", true);
        MethodInfo m = t.GetMethod("Draw", BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(float[]), typeof(IntPtr), typeof(int), typeof(byte[]) }, null);
        var draw = (Func<float[], IntPtr, int, byte[], int>)Delegate.CreateDelegate(typeof(Func<float[], IntPtr, int, byte[], int>), m);
        float F(int i, float d) { return args.Length > i ? float.Parse(args[i], CultureInfo.InvariantCulture) : d; }
        float x = F(2, 247.5f), y = F(3, -173.5f), head = F(4, -21.8f), night = F(5, 0f);
        int pw = 302, ph = 168; double th = head * Math.PI / 180;
        // the order of vimap.h's VM_A_*
        float[] a = { x, y, (float)Math.Cos(th), (float)Math.Sin(th), 3.87f, pw, ph, 1f, 0f, 0.85f, 0.8f, night, 0.34f, 0.25f, 50f, 1f, 38f, 0.5f, 7f, 0.55f, 0.30f, 1f, 1f, 3f, 0f, 1f };
        byte[] cover = new byte[pw * ph];
        using (Bitmap bmp = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb))
        {
            int rc = -1; Stopwatch sw = Stopwatch.StartNew(); long first = 0;
            for (int i = 0; i < 200; i++)
            {
                BitmapData bd = bmp.LockBits(new Rectangle(0, 0, pw, ph), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                try { rc = draw(a, bd.Scan0, bd.Stride, cover); } finally { bmp.UnlockBits(bd); }
                if (i == 0) first = sw.ElapsedMilliseconds;
                if (rc != 0) break;
            }
            if (rc != 0) { Console.WriteLine("draw failed: " + rc + " " + t.GetField("LastError").GetValue(null)); return 1; }
            Console.WriteLine("first call " + first + " ms (device, data, shaders); then " + ((sw.ElapsedMilliseconds - first) / 199.0).ToString("0.00", CultureInfo.InvariantCulture) + " ms a picture");
            bmp.Save(args[1], ImageFormat.Png);
            using (Bitmap c = new Bitmap(pw, ph, PixelFormat.Format32bppArgb))
            {
                for (int j = 0; j < ph; j++) for (int i = 0; i < pw; i++) { int v = cover[j * pw + i]; c.SetPixel(i, j, Color.FromArgb(255, v, v, v)); }
                c.Save(args[1].Replace(".png", ".cover.png"), ImageFormat.Png);
            }
        }
        return 0;
    }
}
