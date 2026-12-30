

using System;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using GTA;
using GTA.UI;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViAlpha11
{
    static bool _viAlpha11Done;             // the patcher's "already patched" marker

    // ---------------------------------------------------------------- the character tab
    static string _viCharTab;               // MICHAEL / FRANKLIN / TREVOR / LUCIA / JASON, or null
    static string[] _viSkNames;
    static int[] _viSkVals;
    static float[] _viSkFracs;
    static int _viSkCount;
    static bool _viSkLooked;
    static FieldInfo _viSkIds, _viSkLevels, _viSkFr;

    public static void ViCore__RefreshPauseData(H hud, Ped p) { }

    public static void GTA6Hud__RefreshPauseData(H hud, Ped p)
    {
        ViCore__RefreshPauseData(hud, p);
        if (hud._pmChar == null && H.ViIsJason(p)) hud._pmChar = "JASON";
        _viCharTab = hud._pmChar;
        ViPullSkills(hud, p);
    }

    static bool ViIsStory(Ped p)
    {
        if (p == null || !p.Exists()) return false;
        int m = p.Model.Hash;
        return m == Game.GenerateHash("player_zero") || m == Game.GenerateHash("player_one") || m == Game.GenerateHash("player_two");
    }

    static string ViSkLabel(string id)
    {
        switch (id)
        {
            case "stamina": return "STAMINA";
            case "strength": return "STRENGTH";
            case "health": return "HEALTH";
            case "lung": return "LUNG CAPACITY";
            case "shooting": return "SHOOTING";
            case "stealth": return "STEALTH";
            case "driving": return "DRIVING";
            case "flying": return "FLYING";
            case "wheelie": return "WHEELIE";
            default: return id == null ? "" : id.ToUpperInvariant();
        }
    }

    static void ViSkAdd(string name, int val, float frac)
    {
        if (_viSkCount >= _viSkNames.Length) return;
        _viSkNames[_viSkCount] = name;
        _viSkVals[_viSkCount] = Math.Max(0, Math.Min(100, val));
        _viSkFracs[_viSkCount] = Math.Max(0f, Math.Min(1f, frac));
        _viSkCount++;
    }

    // ViExtras' SkillsApi snapshot (Ids / Levels / Fracs), found by reflection: the same numbers K's panel showed
    static void ViPullSkills(H hud, Ped p)
    {
        if (_viSkNames == null)
        {
            _viSkNames = new string[16];
            _viSkVals = new int[16];
            _viSkFracs = new float[16];
        }
        _viSkCount = 0;
        bool story = ViIsStory(p);
        if (story && hud._pmSkills.Length > 0) ViSkAdd(H.PmSkillNames[0], hud._pmSkills[0], hud._pmSkills[0] / 100f);   // SPECIAL
        string[] ids = null;
        int[] levels = null;
        float[] fracs = null;
        try
        {
            if (!_viSkLooked)
            {
                _viSkLooked = true;
                Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
                for (int k = 0; k < all.Length; k++)
                {
                    Type t = all[k].GetType("ViExtras.SkillsApi", false);
                    if (t == null) continue;
                    BindingFlags b = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                    _viSkIds = t.GetField("Ids", b);
                    _viSkLevels = t.GetField("Levels", b);
                    _viSkFr = t.GetField("Fracs", b);
                    break;
                }
            }
            if (_viSkIds != null && _viSkLevels != null && _viSkFr != null)
            {
                ids = _viSkIds.GetValue(null) as string[];
                levels = _viSkLevels.GetValue(null) as int[];
                fracs = _viSkFr.GetValue(null) as float[];
            }
        }
        catch { ids = null; }
        if (ids != null && levels != null && fracs != null && ids.Length > 0 && levels.Length == ids.Length && fracs.Length == ids.Length)
        {
            for (int i = 0; i < ids.Length; i++) ViSkAdd(ViSkLabel(ids[i]), levels[i], fracs[i]);
            return;
        }
        // no ViExtras: the game's own stats, as the tab showed before
        for (int s = story ? 1 : 0; s < H.PmSkillNames.Length && s < hud._pmSkills.Length; s++)
            ViSkAdd(H.PmSkillNames[s], hud._pmSkills[s], hud._pmSkills[s] / 100f);
    }

    public static string GTA6Hud__VpTabLabel(int i)
    {
        switch (i)
        {
            case 0: return string.IsNullOrEmpty(_viCharTab) ? "JASON & LUCIA" : _viCharTab;
            case 1: return "MAP";
            case 2: return "BRIEF";
            default: return "PROGRESS";
        }
    }

    static Color ViAl(Color c, float a) { return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(c.A * a))), c.R, c.G, c.B); }

    public static void GTA6Hud__VpDrawStats(H hud, float W, float a)
    {
        // pausevi's sheets, line for line, with the skills from ViPullSkills
        Color white = Color.FromArgb(255, 255, 255, 255);
        Color band = Color.FromArgb(255, 35, 31, 46);
        float sw = 560f;
        hud.PmText("SKILLS", 40f, 120f, 22f, ViAl(white, a), Alignment.Left, 100, false);
        H.VpHeaderLine(hud, 40f, 156f, sw, a);
        float y = 176f;
        if (_viSkCount > 0)
        {
            for (int s = 0; s < _viSkCount; s++)
            {
                H.VpStatRow(hud, 40f, sw, y, _viSkNames[s], _viSkVals[s] + "%", _viSkFracs[s], a);
                y += 56.5f;
            }
        }
        else
        {
            for (int s = 0; s < H.PmSkillNames.Length && s < hud._pmSkills.Length; s++)
            {
                H.VpStatRow(hud, 40f, sw, y, H.PmSkillNames[s], hud._pmSkills[s] + "%", hud._pmSkills[s] / 100f, a);
                y += 56.5f;
            }
        }
        float rx = W - 40f - sw;
        hud.PmText("RECORD", rx, 120f, 22f, ViAl(white, a), Alignment.Left, 100, false);
        H.VpHeaderLine(hud, rx, 156f, sw, a);
        y = 176f;
        for (int g = 0; g < hud._pmGeneral.Count && y < 1080f - 160f; g++)
        {
            H.VpStatRow(hud, rx, sw, y, hud._pmGeneral[g].Item1, hud._pmGeneral[g].Item2, -1f, a);
            y += 56.5f;
        }
        string name = hud._pmChar ?? "";
        if (name.Length > 0)
            hud.PmText(name.Split(' ')[0], W * 0.5f, 1080f - 28f - 62f - 30f - 52f, 52f, ViAl(white, a), Alignment.Center, 100, true);
        string bank = GTA6Hud.Ref.BuckMeEnabled ? "$" + hud._wallet.DisplayBank.ToString("N0", CultureInfo.InvariantCulture) : null;
        string cash = "$" + hud._pmCash.ToString("N0", CultureInfo.InvariantCulture);
        string prog = "GAME PROGRESS " + hud._pmProgress.ToString("0.0", CultureInfo.InvariantCulture) + "%";
        float cap = 16f;
        float w = (bank != null ? 38f + hud.PmMeasure(bank, cap, 100) + 40f : 0f) + 38f + hud.PmMeasure(cash, cap, 100) + 40f + hud.PmMeasure(prog, cap, 100);
        float x = W * 0.5f - w * 0.5f;
        float top = 1080f - 28f - 62f;
        hud.PmStretch("I:white", x - 24f, top, w + 48f, 62f, ViAl(band, a));
        if (bank != null)
        {
            hud.PmTex("hud_money_buckme", x, top + 16f, 30f, 30f, ViAl(white, a));
            x += 38f;
            x += hud.PmText(bank, x, top + 23f, cap, ViAl(white, a), Alignment.Left, 100, false) + 40f;
        }
        hud.PmTex("hud_money_wallet", x, top + 16f, 30f, 30f, ViAl(white, a));
        x += 38f;
        x += hud.PmText(cash, x, top + 23f, cap, ViAl(white, a), Alignment.Left, 100, false) + 40f;
        hud.PmText(prog, x, top + 23f, cap, ViAl(white, a), Alignment.Left, 100, false);
    }

    // ---------------------------------------------------------------- GTA's own vehicle name
    // Getting in, GTA wrote "Pfister Comet, Sports" at the bottom right (HUD_VEHICLE_NAME / HUD_VEHICLE_CLASS) while
    // the VI vehicle card showed the same car at the bottom left; on a 21:9 screen it sat at the 16:9 frame's edge
    // (the 2.8.2 screenshots). GTA VI shows the card only: GTA's two lines go while the card is on.
    public static void ViCore__HideVanillaHudNow(H hud, Ped player) { }

    public static void GTA6Hud__HideVanillaHudNow(H hud, Ped player)
    {
        ViCore__HideVanillaHudNow(hud, player);
        if (hud._assetsReady && GTA6Hud.Ref.VehicleCardEnabled)
        {
            Hud.HideComponentThisFrame(HudComponent.VehicleName);
            Hud.HideComponentThisFrame((HudComponent)8);   // HUD_VEHICLE_CLASS (SHVDN calls it Unused)
        }
    }

    // ---------------------------------------------------------------- the waypoint during WASTED
    // The pin and "1,894 ft" stayed over the WASTED screen (DrawFootWaypoint checked the car, the wheel and the pause
    // menu, not death).
    public static void ViCore__DrawFootWaypoint(H hud, Ped player) { }

    public static void GTA6Hud__DrawFootWaypoint(H hud, Ped player)
    {
        if (player == null || !player.Exists() || player.IsDead || Game.Player.IsDead) return;
        ViCore__DrawFootWaypoint(hud, player);
    }

    // ---------------------------------------------------------------- robbery blips at the minimap's edge
    // The Fleeca, Pacific Standard and Vangelico blips (and the port's) were long-range, so ViMinimap pinned every one
    // of them to its frame, stacked on one spot (the dive shop shot: six bills, the diamond and the N on top of each
    // other). Short-range, as GTA has its shops: on the minimap when near, on the pause map always.
    public static void ViCore__UpdateRobBlips(H hud) { }

    public static void GTA6Hud__UpdateRobBlips(H hud)
    {
        ViCore__UpdateRobBlips(hud);
        System.Collections.IList sites = hud._robSites;
        int n = sites == null ? 0 : sites.Count;
        for (int i = 0; i < n; i++)
        {
            H.RobSite site = sites[i] as H.RobSite;
            if (site == null) continue;
            if (!hud._robBlips.ContainsKey(site.Id)) continue;   // (no TryGetValue: the patcher can't import its out T)
            Blip b = hud._robBlips[site.Id];
            if (b != null && b.Exists() && !b.IsShortRange) b.IsShortRange = true;
        }
        if (hud._portBlip != null && hud._portBlip.Exists() && !hud._portBlip.IsShortRange) hud._portBlip.IsShortRange = true;
    }

    // ---------------------------------------------------------------- the weapon wheel's ammo
    // Every gun but the one in hand read "0 250" (the game keeps a clip only for the gun in hand), and the
    // extinguisher "0 2000". Now a gun not in hand shows what it would have: a full clip (or what's left) and the
    // rest; guns without a real magazine (clip of one, or a clip as big as the tank) show the total alone.
    public static void GTA6Hud__DrawWheelSlotContents(H hud, H.WheelSlot slot, float x, float y, float tw, float th)
    {
        if (slot.IsConsumable) { hud.DrawConsumableSlot(slot, x, y, tw, th); return; }
        if (slot.IsEquipment) { hud.DrawEquipmentSlot(slot, x, y, tw, th); return; }
        if (slot.Wearable != null || slot.IsOutfit || slot.IsHelmet) { hud.DrawWearableSlot(slot, x, y, tw, th); return; }
        if (slot.IsSmokes) { hud.DrawSmokesSlot(slot, x, y, tw, th); return; }
        if (slot.Weapon == null && !slot.IsUnarmed)
        {
            if (hud._wheelTab == H.WheelTab.Weapons) hud.DrawKitBox(x + tw * 0.5f, y + th * 0.5f, "empty", false, false, true);
            return;
        }
        WeaponHash hash = slot.IsUnarmed ? WeaponHash.Unarmed : slot.Weapon.Hash;
        if (hud._police.KnowsWeapon(hash))
        {
            CustomSprite police = hud.GetNamedIcon("police_weapon.png");
            if (police != null)
            {
                float s = GTA6Hud.Lay.U(18f);
                police.Position = new PointF(H.ToSprite(x + tw - s - GTA6Hud.Lay.U(3f)), H.ToSprite(y + GTA6Hud.Lay.U(3f)));
                police.Size = new SizeF(H.ToSprite(s), H.ToSprite(s));
                police.Color = Color.White;
                GTA6Hud.UiFx.Draw(police);
            }
        }
        bool ammo = !slot.IsUnarmed && hud._wheelTab == H.WheelTab.Weapons && H.SlotUsesAmmo(slot);
        float strip = 0f;
        if (!slot.IsUnarmed && (ammo || H.KitRoundsFor(slot, hud._wheelTab == H.WheelTab.Weapons) == "inf")) strip = th * 34f / 120f;
        CustomSprite icon = hud.GetWheelIcon(hash);
        if (icon != null)
        {
            float aspect = hud._wheelIconAspects.ContainsKey(hash) ? hud._wheelIconAspects[hash] : 1f;
            float insetX = GTA6Hud.Lay.U(GTA6Hud.Ref.WheelIconInsetX * 0.35f);
            float top = y + GTA6Hud.Lay.U(GTA6Hud.Ref.WheelIconInsetTop * 0.5f);
            float maxH = th - GTA6Hud.Lay.U(GTA6Hud.Ref.WheelIconInsetTop * 0.5f) - strip - GTA6Hud.Lay.U(GTA6Hud.Ref.WheelIconGapAboveStrip * 0.6f);
            float maxW = tw - insetX * 2f;
            if (maxH > 1f && maxW > 1f)
            {
                float w, h;
                H.WeaponPictureSize(hash, aspect, maxW, maxH, out w, out h);
                icon.Position = new PointF(H.ToSprite(x + (tw - w) / 2f), H.ToSprite(top + (maxH - h) / 2f));
                icon.Size = new SizeF(H.ToSprite(w), H.ToSprite(h));
                icon.Color = Color.White;
                GTA6Hud.UiFx.Draw(icon);
            }
        }
        if (!ammo) return;
        float k = th / 120f;
        float boxTop = y + 86f * k;
        float boxH = 34f * k;
        float cx = x + tw * 0.5f;
        int total = Math.Max(0, slot.Weapon.Ammo);
        int clipSize = Math.Max(0, slot.Weapon.MaxAmmoInClip);
        Weapon current = Game.Player.Character.Weapons.Current;
        bool inHand = current != null && current.Hash == hash;
        bool noMag = H.KitRoundsFor(slot, true) == "nomag" || clipSize <= 1 || clipSize >= 500;
        if (noMag)
        {
            hud.KitText(total.ToString(CultureInfo.InvariantCulture), 'C', 26f * k, cx - 50f, boxTop, 100f, boxH, Color.White, 1);
            return;
        }
        int clip = inHand ? Math.Max(0, Math.Min(total, slot.Weapon.AmmoInClip)) : Math.Min(total, clipSize);
        int rest = Math.Max(0, total - clip);
        string a = clip.ToString(CultureInfo.InvariantCulture);
        string b2 = rest.ToString(CultureInfo.InvariantCulture);
        float wa = hud.KitMeasure(a, 'C', 26f * k);
        float wb = hud.KitMeasure(b2, 'C', 26f * k);
        float gap = 7f * k;
        float left = cx - (wa + gap + wb) * 0.5f;
        hud.KitText(a, 'C', 26f * k, left, boxTop, wa, boxH, Color.White, 0);
        hud.KitText(b2, 'C', 26f * k, left + wa + gap, boxTop, wb, boxH, Color.FromArgb(255, 217, 217, 217), 0);
    }

    // ViExtras' K: the pause menu, opened on a tab (0 the character's skills, 1 map, 2 brief, 3 progress)
    static bool ViOpenPauseTab(H hud, int tab)
    {
        if (hud == null) return false;
        if (hud._pmState == 0) hud.OpenPauseMenu(Game.Player.Character, false);
        if (hud._pmState == 0) return false;
        H._viFromSystem = false;
        H.VpGo(hud, H.VpTabPage(Math.Max(0, Math.Min(3, tab))));
        return true;
    }
}
