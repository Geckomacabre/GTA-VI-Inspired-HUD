

public static class ViPromptBadge
{
    static bool _viPromptBadgeDone;   // the patcher's marker

    public static void ViPbMark() { _viPromptBadgeDone = true; }
}
