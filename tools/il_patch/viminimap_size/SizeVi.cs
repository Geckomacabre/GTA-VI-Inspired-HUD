

using System;
using System.IO;
using GTA;

public class MiniMap : Script
{
    // ---- existing in ViMinimap.dll ----
    private static string _settingsPath;
    internal static void ViMapSettings() { }

    // ---- NEW ----
    private static bool _viGta6Size;

    // Renderer.Layout's body with the panel's size by the setting: pw x ph inside an m-pixel margin.
    internal static void ViLayout(float unit, out int pw, out int ph, out int m)
    {
        float w = _viGta6Size ? 201.33333f : 208f;
        float h = _viGta6Size ? 112.33333f : 115f;
        pw = (int)Math.Round(w * unit);
        ph = (int)Math.Round(h * unit);
        m = (int)Math.Ceiling(11f * unit);
    }

    internal static void ViSizeSettings()
    {
        ViMapSettings();
        bool on = false;
        try
        {
            string path = _settingsPath;
            if (path != null && File.Exists(path))
            {
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    if (line.Substring(0, eq).Trim() == "Gta6Size") on = line.Substring(eq + 1).Trim() != "0";
                }
            }
        }
        catch
        {
        }
        _viGta6Size = on;
    }
}
