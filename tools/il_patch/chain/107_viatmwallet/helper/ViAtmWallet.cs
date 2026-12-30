

using System;
using H = GTA6Hud.GTA6Hud;

public static class ViAtmWallet
{
    public static bool _viAtmWalletDone;

    static int _awCfgAt;
    static bool _awCfgRead;
    static bool _awOn;

    static bool AwOn(H hud)
    {
        int now = H.VtTick();
        if (_awCfgRead && now - _awCfgAt < 2000 && now - _awCfgAt >= 0) return _awOn;
        _awCfgRead = true;
        _awCfgAt = now;
        _awOn = true;
        try { _awOn = hud.Settings.GetValue("TopRight", "AtmWalletLimit", true); }
        catch { }
        return _awOn;
    }

    public static long ViCore__AtmMax(H hud) { return 0; }
    public static long GTA6Hud__AtmMax(H hud)
    {
        if (!hud._atmWithdraw || !AwOn(hud)) return ViCore__AtmMax(hud);
        long wallet = Math.Max(0, hud._wallet.DisplayCash);
        long room = GTA6Hud.Ref.WalletCapEnabled ? Math.Max(0L, (long)GTA6Hud.Ref.WalletCap - wallet) : int.MaxValue - wallet;
        return Math.Max(0L, Math.Min(hud._wallet.DisplayBank, room));
    }
}
