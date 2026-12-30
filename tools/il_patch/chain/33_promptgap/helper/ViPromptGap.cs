// GTA6Hud chain step 33 (2026-12-02): the focused prompt's gaps, GTA VI's. Step 28 scales the whole prompt by
// [Interact] PromptScale (0.65), gaps included, so at 0.65 the label started 27 px (1080p) from the key's centre;
// GTA VI's fridge rail (footage, measured) has 44. Now the gaps (key to label 26 / 22 ref, key to dots 42, label after the
// dots 64) scale by sqrt(PromptScale): at 0.65, 34 px to the label. Key, dots and text keep PromptScale.
// The patcher feeds the four constants of DrawFocusedWorldMarkerCore through ViPgGap. Plain code only.
using System;
using H = GTA6Hud.GTA6Hud;

public static class ViPromptGap
{
    static bool _viPromptGapDone;   // the patcher's marker

    public static float ViPgGap(float v)
    {
        _viPromptGapDone = true;
        H.ViPdRead();
        float k = H._viPromptScale;
        if (k < 0.5f || k > 1.5f) return v;
        return v / (float)Math.Sqrt(k);
    }
}
