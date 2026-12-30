

using System;
using System.Drawing;
using System.Globalization;
using GTA;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;
using HN = GTA6Hud;

public static class ViCast
{
    static bool _viCastDone;   // the patcher's marker

    static string _viCaNow;     // the character the page last saw you play
    static string _viCaMate;    // the one before: the partner
    static int _viCaShot;       // the player's ped headshot
    static int _viCaShotPed;
    static int _viCaReadAt;
    static string _viCaReadFor;
    static int[] _viCaSkills;
    static string[] _viCaRecK;
    static string[] _viCaRecV;
    static int _viCaRecN;
    static int _viCaMateCash;

    static int ViCaSlot(string who)
    {
        if (who == "MICHAEL") return 0;
        if (who == "FRANKLIN") return 1;
        if (who == "TREVOR") return 2;
        if (who == "LUCIA") return (HN.PlayerCash.HostSlot < 0) ? 1 : HN.PlayerCash.HostSlot;
        return -1;
    }

    static string ViCaName(string who)
    {
        if (string.IsNullOrEmpty(who)) return "";
        return who.Substring(0, 1) + who.Substring(1).ToLowerInvariant();
    }

    static string ViCaPartner(string me)
    {
        if (!string.IsNullOrEmpty(_viCaMate) && _viCaMate != me) return _viCaMate;
        if (me == "FRANKLIN") return "MICHAEL";
        if (me == "JASON") return "LUCIA";
        return "FRANKLIN";
    }

    // the partner's skills, record and cash from their SP stats, read once a second
    static void ViCaRead(H hud, string mate)
    {
        int now = Game.GameTime;
        if (_viCaReadFor == mate && now - _viCaReadAt < 1000 && _viCaSkills != null) return;
        _viCaReadFor = mate;
        _viCaReadAt = now;
        if (_viCaSkills == null)
        {
            _viCaSkills = new int[8];
            _viCaRecK = new string[10];
            _viCaRecV = new string[10];
        }
        int slot = ViCaSlot(mate);
        _viCaRecN = 0;
        _viCaMateCash = -1;
        for (int i = 0; i < _viCaSkills.Length && i < H.PmSkillStats.Length; i++)
            _viCaSkills[i] = (slot >= 0) ? Math.Max(0, Math.Min(100, H.StatInt("SP" + slot + "_" + H.PmSkillStats[i]))) : 0;
        if (slot < 0) return;
        string p = "SP" + slot + "_";
        _viCaMateCash = H.StatInt(p + "TOTAL_CASH");
        ViCaRec("KILLS", H.StatInt(p + "KILLS").ToString("N0", CultureInfo.InvariantCulture));
        ViCaRec("HEADSHOTS", H.StatInt(p + "HEADSHOTS").ToString("N0", CultureInfo.InvariantCulture));
        ViCaRec("DEATHS", H.StatInt(p + "DEATHS").ToString("N0", CultureInfo.InvariantCulture));
        ViCaRec("TIMES BUSTED", H.StatInt(p + "BUSTED").ToString("N0", CultureInfo.InvariantCulture));
        ViCaRec("CARS STOLEN", H.StatInt(p + "NUMBER_STOLEN_CARS").ToString("N0", CultureInfo.InvariantCulture));
        ViCaRec("CARS DESTROYED", H.StatInt(p + "CARS_EXPLODED").ToString("N0", CultureInfo.InvariantCulture));
        ViCaRec("WANTED STARS", H.StatInt(p + "STARS_ATTAINED").ToString("N0", CultureInfo.InvariantCulture));
        ViCaRec("DISTANCE DRIVEN", (H.StatFloat(p + "DIST_DRIVING_CAR") / 1609.34f).ToString("N1", CultureInfo.InvariantCulture) + " mi");
    }

    static void ViCaRec(string k, string v)
    {
        if (_viCaRecN >= _viCaRecK.Length) return;
        _viCaRecK[_viCaRecN] = k;
        _viCaRecV[_viCaRecN] = v;
        _viCaRecN++;
    }

    // the player's headshot texture, or null while it isn't ready
    static string ViCaShotTxd()
    {
        Ped me = Game.Player.Character;
        if (me == null || !me.Exists()) return null;
        if (_viCaShot != 0 && (_viCaShotPed != me.Handle || !Function.Call<bool>(Hash.IS_PEDHEADSHOT_VALID, _viCaShot)))
        {
            Function.Call(Hash.UNREGISTER_PEDHEADSHOT, _viCaShot);
            _viCaShot = 0;
        }
        if (_viCaShot == 0)
        {
            _viCaShot = Function.Call<int>(Hash.REGISTER_PEDHEADSHOT, me);
            _viCaShotPed = me.Handle;
            return null;
        }
        if (!Function.Call<bool>(Hash.IS_PEDHEADSHOT_READY, _viCaShot)) return null;
        return Function.Call<string>(Hash.GET_PEDHEADSHOT_TXD_STRING, _viCaShot);
    }

    public static void GTA6Hud__VpDrawStats(H hud, float W, float a)
    {
        string me = hud._pmChar;
        if (string.IsNullOrEmpty(me) || ViCaSlot(me) < 0 && me != "JASON")
        {
            H.VpDrawStatsCore(hud, W, a);
            return;
        }
        if (_viCaNow != me)
        {
            if (!string.IsNullOrEmpty(_viCaNow)) _viCaMate = _viCaNow;
            _viCaNow = me;
        }
        string mate = ViCaPartner(me);
        ViCaRead(hud, mate);
        float top = 176f;
        float pw = 684f;
        float ph = 760f;
        float lx = 32f;
        float rx = W - 32f - pw;
        ViCaPanel(hud, lx, top, pw, ph, me, true, a);
        ViCaPanel(hud, rx, top, pw, ph, mate, false, a);
        ViCaChip(hud, W, me, mate, a);
    }

    static void ViCaPanel(H hud, float x, float y, float w, float h, string who, bool mine, float a)
    {
        Color white = Color.FromArgb(255, 255, 255, 255);
        hud.PmStretch("I:white", x, y, w, h, Color.FromArgb((int)(150f * a), 30, 18, 40));
        hud.PmStretch("I:white", x, y, w, 64f, Color.FromArgb((int)(220f * a), 38, 24, 52));
        Color edge = Color.FromArgb((int)(77f * a), 255, 255, 255);
        hud.PmStretch("I:white", x, y, w, 1.5f, edge);
        hud.PmStretch("I:white", x, y + h - 1.5f, w, 1.5f, edge);
        hud.PmStretch("I:white", x, y, 1.5f, h, edge);
        hud.PmStretch("I:white", x + w - 1.5f, y, 1.5f, h, edge);
        // name row: the name, an arrow, the chip
        float nw = hud.PmText(who, x + 32f, y + 20f, 24f, H.ViAl(white, a), Alignment.Left, 100, false);
        hud.PmText(">", x + 32f + nw + 14f, y + 20f, 24f, H.ViAl(white, a * 0.7f), Alignment.Left, 100, false);
        string chip = mine ? "YOU" : "PARTNER";
        float cw = hud.PmMeasure(chip, 13f, 100) + 28f;
        hud.PmStretch("I:white", x + w - 32f - cw, y + 16f, cw, 32f, mine ? H.VpAl(H.get_VpAccent(), a) : Color.FromArgb((int)(200f * a), 70, 52, 88));
        hud.PmText(chip, x + w - 32f - cw * 0.5f, y + 25f, 13f, H.ViAl(white, a), Alignment.Center, 100, false);
        // portrait
        float px = x + 32f;
        float py = y + 88f;
        float ps = 196f;
        hud.PmStretch("I:white", px, py, ps, ps, Color.FromArgb((int)(170f * a), 16, 10, 24));
        string txd = null;
        string tex = null;
        if (mine)
        {
            txd = ViCaShotTxd();
            tex = txd;
        }
        else if (who == "MICHAEL" || who == "FRANKLIN" || who == "TREVOR")
        {
            txd = "CHAR_" + who;
            tex = txd;
            if (!Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, txd))
            {
                Function.Call(Hash.REQUEST_STREAMED_TEXTURE_DICT, txd, false);
                txd = null;
            }
        }
        if (!string.IsNullOrEmpty(txd)) H.ViTex(txd, tex, px, py, ps, ps, H.ViAl(white, a), 0f);
        else hud.PmText(who.Substring(0, 1), px + ps * 0.5f, py + ps * 0.5f - 34f, 68f, H.ViAl(white, a * 0.5f), Alignment.Center, 100, false);
        // criminal profile (yours) beside the portrait
        float sx = px + ps + 28f;
        float sw = x + w - 32f - sx;
        hud.PmText("CRIMINAL PROFILE", sx, py + 4f, 15f, H.ViAl(white, a * 0.75f), Alignment.Left, 100, false);
        H.VpHeaderLine(hud, sx, py + 30f, sw, a);
        string tier = mine ? H.ViProfileTier : null;
        if (string.IsNullOrEmpty(tier)) tier = "-";
        hud.PmText(tier, sx, py + 48f, 20f, H.ViAl(white, a), Alignment.Left, 100, false);
        string face = mine ? H.ViProfileFace : null;
        if (!string.IsNullOrEmpty(face) && Function.Call<bool>(Hash.HAS_STREAMED_TEXTURE_DICT_LOADED, "vix_temperament"))
            H.ViTex("vix_temperament", face, sx + sw - 40f, py + 40f, 40f, 40f, H.ViAl(white, a), 0f);
        string cash = mine ? ("$" + hud._pmCash.ToString("N0", CultureInfo.InvariantCulture))
            : ((_viCaMateCash >= 0) ? ("$" + _viCaMateCash.ToString("N0", CultureInfo.InvariantCulture)) : "-");
        hud.PmText("CASH", sx, py + 112f, 15f, H.ViAl(white, a * 0.75f), Alignment.Left, 100, false);
        H.VpHeaderLine(hud, sx, py + 138f, sw, a);
        hud.PmText(cash, sx, py + 156f, 20f, H.ViAl(white, a), Alignment.Left, 100, false);
        // skills and record side by side
        float cy = y + 312f;
        float colW = (w - 64f - 32f) * 0.5f;
        float kx = x + 32f;
        float rx = kx + colW + 32f;
        hud.PmText("SKILLS", kx, cy, 16f, H.ViAl(white, a), Alignment.Left, 100, false);
        H.VpHeaderLine(hud, kx, cy + 28f, colW, a);
        hud.PmText("RECORD", rx, cy, 16f, H.ViAl(white, a), Alignment.Left, 100, false);
        H.VpHeaderLine(hud, rx, cy + 28f, colW, a);
        float ry = cy + 40f;
        int n = Math.Min(H.PmSkillNames.Length, 8);
        for (int i = 0; i < n; i++)
        {
            int v = 0;
            if (mine && H._viSkCount > 0)
            {
                if (i >= H._viSkCount) break;
                ViCaRow(hud, kx, colW, ry + 38f * i, H._viSkNames[i], H._viSkVals[i] + "%", H._viSkFracs[i], a);
                continue;
            }
            if (mine) v = (i < hud._pmSkills.Length) ? hud._pmSkills[i] : 0;
            else v = _viCaSkills[i];
            ViCaRow(hud, kx, colW, ry + 38f * i, H.PmSkillNames[i], v + "%", v / 100f, a);
        }
        if (mine)
        {
            for (int k = 0; k < hud._pmGeneral.Count && k < 10; k++)
                ViCaRow(hud, rx, colW, ry + 38f * k, hud._pmGeneral[k].Item1, hud._pmGeneral[k].Item2, -1f, a);
        }
        else if (_viCaRecN == 0)
        {
            hud.PmText("No record yet.", rx, ry + 8f, 14f, H.ViAl(white, a * 0.6f), Alignment.Left, 100, false);
        }
        else
        {
            for (int k = 0; k < _viCaRecN; k++)
                ViCaRow(hud, rx, colW, ry + 38f * k, _viCaRecK[k], _viCaRecV[k], -1f, a);
        }
    }

    static void ViCaRow(H hud, float x, float w, float y, string k, string v, float frac, float a)
    {
        Color white = Color.FromArgb(255, 255, 255, 255);
        hud.PmText(k, x, y + 6f, 13.5f, H.ViAl(white, a * 0.9f), Alignment.Left, 100, false);
        hud.PmText(v, x + w, y + 6f, 13.5f, H.ViAl(white, a * 0.9f), Alignment.Right, 100, false);
        if (frac >= 0f)
        {
            hud.PmStretch("I:white", x, y + 27f, w, 4f, Color.FromArgb((int)(70f * a), 255, 255, 255));
            hud.PmStretch("I:white", x, y + 27f, w * Math.Max(0f, Math.Min(1f, frac)), 4f, H.VpAl(H.get_VpAccent(), a));
        }
        else H.VpDivider(hud, x, y + 34f, w, a);
    }

    // the bottom banner chip: the pair, then the balances
    static void ViCaChip(H hud, float W, string me, string mate, float a)
    {
        Color white = Color.FromArgb(255, 255, 255, 255);
        float cap = 16f;
        string pair = me + " & " + mate;
        string bank = HN.Ref.BuckMeEnabled ? ("$" + hud._wallet.DisplayBank.ToString("N0", CultureInfo.InvariantCulture)) : null;
        string cash = "$" + hud._pmCash.ToString("N0", CultureInfo.InvariantCulture);
        string prog = "GAME PROGRESS " + hud._pmProgress.ToString("0.0", CultureInfo.InvariantCulture) + "%";
        float wPair = hud.PmMeasure(pair, cap, 100);
        float total = wPair + 40f + ((bank != null) ? (38f + hud.PmMeasure(bank, cap, 100) + 40f) : 0f)
            + 38f + hud.PmMeasure(cash, cap, 100) + 40f + hud.PmMeasure(prog, cap, 100);
        float x = W * 0.5f - total * 0.5f;
        float y = 990f;
        hud.PmStretch("I:white", x - 24f, y, total + 48f, 62f, Color.FromArgb((int)(255f * a), 35, 31, 46));
        x += hud.PmText(pair, x, y + 23f, cap, H.VpAl(H.get_VpAccent(), a), Alignment.Left, 100, false) + 40f;
        if (bank != null)
        {
            hud.PmTex("hud_money_buckme", x, y + 16f, 30f, 30f, H.ViAl(white, a), 0f);
            x += 38f;
            x += hud.PmText(bank, x, y + 23f, cap, H.ViAl(white, a), Alignment.Left, 100, false) + 40f;
        }
        hud.PmTex("hud_money_wallet", x, y + 16f, 30f, 30f, H.ViAl(white, a), 0f);
        x += 38f;
        x += hud.PmText(cash, x, y + 23f, cap, H.ViAl(white, a), Alignment.Left, 100, false) + 40f;
        hud.PmText(prog, x, y + 23f, cap, H.ViAl(white, a), Alignment.Left, 100, false);
    }
}
