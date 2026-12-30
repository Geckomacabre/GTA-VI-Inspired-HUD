

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;
using C = GTA6Hud.Clothing;

public static class ViScrollMask
{
    static bool _viScrollMaskDone;   // the patcher's marker
    static bool _viLetScroll;        // this frame: the vehicle weapon scroll is the game's
    static int _viScrollMode;        // 0 not read yet, 1 GTA6Hud.ini [Wheel] Scroll on, 2 off
    static int _viArmedVeh;          // the vehicle _viArmed is for
    static bool _viArmed;
    static List<int> _viExtraMasks;  // [Masks] Extra: model, kind (0 component, 1 prop), slot, drawable, texture (-1 any)
    static List<int> _viLastModels;  // per character (model): the mask last taken off or seen on,
    static List<int[]> _viLastRecs;  // kind, slot, drawable, texture (lists, not a Dictionary: the copier can't take its out / enumerator)
    static int[] _viScratch;
    static C _viClothing;

    // ================================================================ 1. the scroll

    public static void ViCore__UpdateAndDrawWeaponWheel(H hud, Ped player) { }

    public static void GTA6Hud__UpdateAndDrawWeaponWheel(H hud, Ped player)
    {
        _viScrollMaskDone = true;
        if (_viScrollMode == 0) ViReadSettings(hud);
        _viLetScroll = !hud._wheelOpen && (_viScrollMode == 2 || ViArmed(player));
        ViCore__UpdateAndDrawWeaponWheel(hud, player);
    }

    // The four vehicle-scroll disables of UpdateAndDrawWeaponWheelCore come here (GateIdleDisables).
    static void ViIdleScrollOff(GTA.Control c)
    {
        if (!_viLetScroll) Game.DisableControlThisFrame(c);
    }

    static bool ViArmed(Ped player)
    {
        if (player == null || !player.IsInVehicle()) { _viArmedVeh = 0; return false; }
        Vehicle v = player.CurrentVehicle;
        if (v == null) return false;
        if (v.Handle != _viArmedVeh)
        {
            _viArmedVeh = v.Handle;
            _viArmed = Function.Call<bool>(Hash.DOES_VEHICLE_HAVE_WEAPONS, v.Handle);
            if (!_viArmed)
            {
                OutputArgument o = new OutputArgument();
                try { _viArmed = Function.Call<bool>(Hash.GET_CURRENT_PED_VEHICLE_WEAPON, player.Handle, o); }
                finally { o.Dispose(); }
            }
            ViLog("vehicle 0x" + ((uint)v.Model.Hash).ToString("X8") + ": weapons " + (_viArmed ? "yes: the weapon scroll is the game's" : "no")
                + (_viScrollMode == 2 ? " ([Wheel] Scroll = False: the scroll is always the game's)" : ""));
        }
        return _viArmed;
    }

    static void ViReadSettings(H hud)
    {
        _viScrollMode = 1;
        string extra = "";
        try { if (!hud.Settings.GetValue<bool>("Wheel", "Scroll", true)) _viScrollMode = 2; }
        catch (Exception) { }
        try { extra = hud.Settings.GetValue<string>("Masks", "Extra", ""); }
        catch (Exception) { }
        _viExtraMasks = ViParseExtras(extra);
        ViLog("settings: [Wheel] Scroll = " + (_viScrollMode == 2 ? "False" : "True") + ", [Masks] Extra: " + (_viExtraMasks.Count / 5) + " mask(s)");
    }

    // ViWheelCycle as it was, without the scroll when [Wheel] Scroll = False.
    public static void ViCore__ViWheelCycle(H hud, Ped player) { }

    public static void GTA6Hud__ViWheelCycle(H hud, Ped player)
    {
        if (_viScrollMode != 2) { ViCore__ViWheelCycle(hud, player); return; }
        bool left = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 189) || Game.IsKeyPressed(System.Windows.Forms.Keys.Left);
        bool right = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 190) || Game.IsKeyPressed(System.Windows.Forms.Keys.Right);
        bool held = left || right;
        if (!H.ViAllWeaponsOn(hud) || !hud._wheelOpen || hud._wheelTab != H.WheelTab.Weapons)
        {
            H._viCycleHeld = held;
            return;
        }
        int step = 0;
        if (held && !H._viCycleHeld) step = right ? 1 : -1;
        H._viCycleHeld = held;
        if (held) hud._weaponPageDown = true;
        if (step == 0) return;
        List<H.WheelSlot> slots = hud._slots;
        int hi = hud._highlightIndex;
        if (hi < 0 || hi >= slots.Count || H._viPick == null) return;
        H.WheelSlot slot = slots[hi];
        int kind = H.ViRingKind(slot.Ring);
        if (kind < 0 || slot.IsUnarmed) return;
        int count = H.ViKinds(player)[kind].Count;
        int partner = H.ViPartner(slot.Ring);
        if (count <= (partner < 0 ? 1 : 2)) return;
        int taken = partner >= 0 ? H._viPick[partner] : -1;
        int pick = H._viPick[slot.Ring] >= 0 ? H._viPick[slot.Ring] : 0;
        for (int i = 0; i < count; i++)
        {
            pick = H.ViMod(pick + step, count);
            if (pick != taken) break;
        }
        H._viPick[slot.Ring] = pick;
        hud.BuildSlots(player);
        hud._highlightIndex = hi;
        GTA6Hud.GameSfx.Frontend2("NAV_LEFT_RIGHT");
    }

    // UpdateEquipmentScroll as it was, the mouse buttons only when [Wheel] Scroll = False.
    public static void ViCore__UpdateEquipmentScroll(H hud) { }

    public static void GTA6Hud__UpdateEquipmentScroll(H hud)
    {
        if (_viScrollMode != 2) { ViCore__UpdateEquipmentScroll(hud); return; }
        int hi = hud._highlightIndex;
        if (hi < 0 || hi >= hud._clothingSlots.Count || !hud._clothingSlots[hi].IsEquipment) return;
        bool back = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 25);
        bool next = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 24);
        Game.DisableControlThisFrame(GTA.Control.Attack);
        Game.DisableControlThisFrame(GTA.Control.Aim);
        if (back) hud.CycleEquipment(-1);
        else if (next) hud.CycleEquipment(1);
    }

    // ================================================================ 2. masks

    const int Michael = 0x0D7114C9, Franklin = unchecked((int)0x9B22DBAF), Trevor = unchecked((int)0x9B810FA2);
    const int FreemodeM = 0x705E61F2, FreemodeF = unchecked((int)0x9C9EFFD8);

    // Component 9: the story masks (every texture).
    static bool ViStoryMask9(int model, int d)
    {
        if (model == Michael) return d == 8;
        if (model == Franklin) return d == 5;
        if (model == Trevor) return d >= 5 && d <= 7;
        return false;
    }

    // Prop 0 (head): the masks among the hats and helmets (every texture).
    static bool ViMaskProp(int model, int i)
    {
        if (model == Franklin) return i == 0 || (i >= 8 && i <= 14);
        if (model == Michael || model == Trevor) return i == 2 || (i >= 14 && i <= 20);
        return false;
    }

    // What makes `p` masked, into rec (kind 0 component / 1 prop, slot, drawable, texture): 0 nothing, 1 online character's
    // component 1, 2 a story mask (component 9), 3 a mask prop (prop 0), 4 GTA6Hud.ini [Masks] Extra.
    static int ViMaskFind(Ped p, int[] rec)
    {
        if (p == null || !p.Exists()) return 0;
        int h = p.Handle, model = p.Model.Hash;
        if (model == FreemodeM || model == FreemodeF)
        {
            int d1 = Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, h, 1);
            if (d1 > 0) { ViRec(rec, 0, 1, d1, Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, h, 1)); return 1; }
        }
        else
        {
            int d9 = Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, h, 9);
            if (ViStoryMask9(model, d9)) { ViRec(rec, 0, 9, d9, Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, h, 9)); return 2; }
            int p0 = Function.Call<int>(Hash.GET_PED_PROP_INDEX, h, 0);
            if (p0 >= 0 && ViMaskProp(model, p0)) { ViRec(rec, 1, 0, p0, Function.Call<int>(Hash.GET_PED_PROP_TEXTURE_INDEX, h, 0)); return 3; }
        }
        List<int> x = _viExtraMasks;
        if (x != null)
        {
            for (int i = 0; i + 4 < x.Count; i += 5)
            {
                if (x[i] != model) continue;
                int kind = x[i + 1], slot = x[i + 2];
                int d = kind == 0 ? Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, h, slot) : Function.Call<int>(Hash.GET_PED_PROP_INDEX, h, slot);
                if (d < 0 || d != x[i + 3]) continue;
                int t = kind == 0 ? Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, h, slot) : Function.Call<int>(Hash.GET_PED_PROP_TEXTURE_INDEX, h, slot);
                if (x[i + 4] >= 0 && t != x[i + 4]) continue;
                ViRec(rec, kind, slot, d, t);
                return 4;
            }
        }
        return 0;
    }

    static void ViRec(int[] rec, int kind, int slot, int d, int t)
    {
        rec[0] = kind; rec[1] = slot; rec[2] = d; rec[3] = t;
    }

    static int[] ViScratch()
    {
        if (_viScratch == null) _viScratch = new int[4];
        return _viScratch;
    }

    /// <summary>The one "is this ped masked" check: GTA6Hud's police and store clerk, the wheel, ViExtras (by reflection).</summary>
    public static bool ViIsMasked(Ped p)
    {
        return ViMaskFind(p, ViScratch()) != 0;
    }

    /// <summary>For logs: the ped's face slots and whether, and why, it counts as masked.</summary>
    public static string ViMaskWhy(Ped p)
    {
        if (p == null || !p.Exists()) return "no ped";
        int h = p.Handle;
        int[] rec = new int[4];
        int why = ViMaskFind(p, rec);
        string s = "model 0x" + ((uint)p.Model.Hash).ToString("X8")
            + ", comp 1 " + Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, h, 1) + "." + Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, h, 1)
            + ", comp 9 " + Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, h, 9) + "." + Function.Call<int>(Hash.GET_PED_TEXTURE_VARIATION, h, 9)
            + ", prop 0 " + Function.Call<int>(Hash.GET_PED_PROP_INDEX, h, 0) + "." + Function.Call<int>(Hash.GET_PED_PROP_TEXTURE_INDEX, h, 0)
            + ", prop 1 " + Function.Call<int>(Hash.GET_PED_PROP_INDEX, h, 1) + "." + Function.Call<int>(Hash.GET_PED_PROP_TEXTURE_INDEX, h, 1);
        if (why == 0) return s + ": masked no (no mask the HUD knows; add an add-on one to GTA6Hud.ini [Masks] Extra)";
        string kind = why == 1 ? "online character, component 1" : why == 2 ? "story mask, component 9" : why == 3 ? "mask prop, prop 0" : "[Masks] Extra";
        return s + ": masked yes (" + kind + " " + rec[2] + "." + rec[3] + ")";
    }

    // GTA6Hud's police (PoliceMemory.FaceHidden), robberies and CCTV: a mask, or a hat and glasses together (as before).
    public static bool GTA6Hud__ViFaceHidden(Ped player)
    {
        if (player == null || !player.Exists()) return false;
        if (ViIsMasked(player)) return true;
        return Function.Call<int>(Hash.GET_PED_PROP_INDEX, player.Handle, 0) >= 0 && Function.Call<int>(Hash.GET_PED_PROP_INDEX, player.Handle, 1) >= 0;
    }

    // The mask tile's "worn": a story mask from the list (its position) as before, or any other mask (one past the list), so
    // the tile shows it on and takes it off. Whatever mask is on is remembered for this character.
    public static int ViCore__ViMaskCurrent(Ped ped, C.Slot s) { return 0; }

    public static int GTA6Hud__ViMaskCurrent(Ped ped, C.Slot s)
    {
        int r = ViCore__ViMaskCurrent(ped, s);
        if (r == int.MinValue) return r;
        int[] rec = ViScratch();
        if (ViMaskFind(ped, rec) == 0) return r;
        ViRemember(ped, rec, false);
        return r >= 0 ? r : Math.Max(0, H.ViMaskCount(ped, s) - 1);
    }

    // The tile's left / right through the story masks: a mask that isn't one of them (a mask prop, an extra) comes off first,
    // remembered, so the cycle doesn't leave it on under the story mask.
    public static bool ViCore__ViMaskSet(Ped ped, C.Slot s, int logical) { return false; }

    public static bool GTA6Hud__ViMaskSet(Ped ped, C.Slot s, int logical)
    {
        if (H.ViMaskStory(ped, s))
        {
            int[] rec = new int[4];
            if (ViMaskFind(ped, rec) != 0 && !(rec[0] == 0 && rec[1] == s.Index))
            {
                if (rec[0] == 0) Function.Call(Hash.SET_PED_COMPONENT_VARIATION, ped.Handle, rec[1], 0, 0, 0);
                else Function.Call(Hash.CLEAR_PED_PROP, ped.Handle, rec[1]);
                ViRemember(ped, rec, true);
            }
        }
        return ViCore__ViMaskSet(ped, s, logical);
    }

    static void ViRemember(Ped ped, int[] rec, bool save)
    {
        int model = ped.Model.Hash;
        int[] had = ViLast(model);
        if (had != null && had[0] == rec[0] && had[1] == rec[1] && had[2] == rec[2] && had[3] == rec[3])
        {
            if (save && _viClothing != null) _viClothing.Save();
            return;
        }
        int[] copy = new int[4];
        copy[0] = rec[0]; copy[1] = rec[1]; copy[2] = rec[2]; copy[3] = rec[3];
        ViSetLast(model, copy);
        if (_viClothing != null) _viClothing.Save();
    }

    public static void Clothing__Toggle(C c, Ped ped, C.Slot s)
    {
        _viClothing = c;
        if (s.Id == "mask" && s.Index >= 0 && !H.IsLucia(ped) && ViMaskToggle(c, ped, s)) return;
        // Clothing.Toggle as it was
        if (C.IsWorn(ped, s))
        {
            s.Texture = C.CurrentTexture(ped, s);
            s.Drawable = C.CurrentIndex(ped, s);
            c.SetIndex(ped, s, -1);
            c.Save();
        }
        else if (s.IsProp)
        {
            SortedSet<int> owned = C.OwnedList(ped, s);
            if (owned.Count != 0) c.SetIndex(ped, s, owned.Contains(s.Drawable) ? s.Drawable : owned.Min);
        }
        else
        {
            c.SetIndex(ped, s, (s.Drawable >= 0 && s.Drawable < C.VariationCount(ped, s)) ? s.Drawable : 0);
        }
    }

    // Off: whatever mask is on, remembered exactly. On: the one last remembered for this character; false (nothing
    // remembered, or it's gone from the game) leaves it to Toggle as it was: the story mask in its saved colour.
    static bool ViMaskToggle(C c, Ped ped, C.Slot s)
    {
        int[] rec = new int[4];
        int why = ViMaskFind(ped, rec);
        int h = ped.Handle;
        if (why != 0)
        {
            if (rec[0] == 0 && rec[1] == s.Index)
            {
                s.Texture = rec[3];
                int at = C.CurrentIndex(ped, s);
                if (at >= 0) s.Drawable = at;
            }
            if (rec[0] == 0) Function.Call(Hash.SET_PED_COMPONENT_VARIATION, h, rec[1], 0, 0, 0);
            else Function.Call(Hash.CLEAR_PED_PROP, h, rec[1]);
            ViRemember(ped, rec, true);
            ViLog("mask tile: off " + ViRecText(rec) + " (0x" + ((uint)ped.Model.Hash).ToString("X8") + ")");
            return true;
        }
        int[] last = ViLast(ped.Model.Hash);
        if (last == null) return false;
        int kind = last[0], slot = last[1], d = last[2], t = last[3];
        int n = kind == 0 ? Function.Call<int>(Hash.GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS, h, slot) : Function.Call<int>(Hash.GET_NUMBER_OF_PED_PROP_DRAWABLE_VARIATIONS, h, slot);
        if (d < 0 || d >= n) { ViLog("mask tile: remembered " + ViRecText(last) + " isn't in the game now, the story mask instead"); return false; }
        int nt = kind == 0 ? Function.Call<int>(Hash.GET_NUMBER_OF_PED_TEXTURE_VARIATIONS, h, slot, d) : Function.Call<int>(Hash.GET_NUMBER_OF_PED_PROP_TEXTURE_VARIATIONS, h, slot, d);
        if (t < 0 || t >= nt) t = 0;
        if (kind == 0) Function.Call(Hash.SET_PED_COMPONENT_VARIATION, h, slot, d, t, 0);
        else Function.Call(Hash.SET_PED_PROP_INDEX, h, slot, d, t, true);
        ViLog("mask tile: on " + ViRecText(last) + " (0x" + ((uint)ped.Model.Hash).ToString("X8") + ")");
        return true;
    }

    static int[] ViLast(int model)
    {
        if (_viLastModels == null) return null;
        for (int i = 0; i < _viLastModels.Count; i++) if (_viLastModels[i] == model) return _viLastRecs[i];
        return null;
    }

    static void ViSetLast(int model, int[] rec)
    {
        if (_viLastModels == null) { _viLastModels = new List<int>(); _viLastRecs = new List<int[]>(); }
        for (int i = 0; i < _viLastModels.Count; i++)
            if (_viLastModels[i] == model) { _viLastRecs[i] = rec; return; }
        _viLastModels.Add(model);
        _viLastRecs.Add(rec);
    }

    static string ViRecText(int[] r)
    {
        return (r[0] == 0 ? "component " : "prop ") + r[1] + " drawable " + r[2] + " texture " + r[3];
    }

    // clothing.txt as before, plus mask_last_<model hash> = kind,slot,drawable,texture (older versions skip those lines).
    public static void Clothing__Save(C c)
    {
        _viClothing = c;
        try
        {
            StringBuilder sb = new StringBuilder();
            C.Slot[] slots = C.Slots;
            for (int i = 0; i < slots.Length; i++)
            {
                C.Slot slot = slots[i];
                sb.AppendLine(slot.Id + " = " + slot.Texture.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine(slot.Id + "_drawable = " + slot.Drawable.ToString(CultureInfo.InvariantCulture));
            }
            if (c._savedOutfit != null) sb.AppendLine("outfit = " + C.Join(c._savedOutfit));
            if (c._otherOutfit != null) sb.AppendLine("other = " + C.Join(c._otherOutfit));
            sb.AppendLine("wearing = " + (c._wearingSaved ? "1" : "0"));
            if (_viLastModels != null)
            {
                for (int k = 0; k < _viLastModels.Count; k++)
                {
                    int[] r = _viLastRecs[k];
                    sb.AppendLine("mask_last_" + _viLastModels[k].ToString(CultureInfo.InvariantCulture) + " = " + r[0].ToString(CultureInfo.InvariantCulture) + ","
                        + r[1].ToString(CultureInfo.InvariantCulture) + "," + r[2].ToString(CultureInfo.InvariantCulture) + "," + r[3].ToString(CultureInfo.InvariantCulture));
                }
            }
            File.WriteAllText(c.FilePath, sb.ToString());
        }
        catch (Exception) { }
    }

    public static void Clothing__Load(C c)
    {
        _viClothing = c;
        try
        {
            if (!File.Exists(c.FilePath)) return;
            string[] lines = File.ReadAllLines(c.FilePath);
            for (int i = 0; i < lines.Length; i++)
            {
                string[] kv = lines[i].Split('=');
                if (kv.Length != 2) continue;
                string key = kv[0].Trim(), value = kv[1].Trim();
                if (key == "outfit") { c._savedOutfit = C.ParseList(value); continue; }
                if (key == "other") { c._otherOutfit = C.ParseList(value); continue; }
                if (key == "wearing") { c._wearingSaved = value == "1"; continue; }
                if (key.StartsWith("mask_last_", StringComparison.Ordinal))
                {
                    int model;
                    int[] r = C.ParseList(value);
                    if (r != null && r.Length == 4 && int.TryParse(key.Substring(10), NumberStyles.Integer, CultureInfo.InvariantCulture, out model))
                    {
                        ViSetLast(model, r);
                    }
                    continue;
                }
                C.Slot[] slots = C.Slots;
                for (int j = 0; j < slots.Length; j++)
                {
                    C.Slot slot = slots[j];
                    int n;
                    if (slot.Id + "_drawable" == key && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) slot.Drawable = n;
                    if (slot.Id == key && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) slot.Texture = n;
                }
            }
        }
        catch (Exception) { }
    }

    static List<int> ViParseExtras(string s)
    {
        List<int> list = new List<int>();
        if (string.IsNullOrEmpty(s)) return list;
        string[] entries = s.Split(';');
        for (int i = 0; i < entries.Length; i++)
        {
            string e = entries[i].Trim();
            if (e.Length == 0) continue;
            string[] f = e.Replace('\t', ' ').Replace(',', ' ').Split(" ".ToCharArray(), StringSplitOptions.RemoveEmptyEntries);
            int model, slot, d, t = -1;
            bool ok = f.Length >= 3 && f.Length <= 4 && f[1].Length >= 2 && (f[1][0] == 'c' || f[1][0] == 'C' || f[1][0] == 'p' || f[1][0] == 'P')
                && int.TryParse(f[1].Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out slot)
                && int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out d)
                && (f.Length == 3 || int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out t));
            if (!ok) { ViLog("[Masks] Extra: skipped \"" + e + "\""); continue; }
            if (f[0].StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                uint u;
                if (!uint.TryParse(f[0].Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out u)) { ViLog("[Masks] Extra: skipped \"" + e + "\""); continue; }
                model = unchecked((int)u);
            }
            else model = Game.GenerateHash(f[0]);
            int.TryParse(f[1].Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out slot);
            int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out d);
            list.Add(model);
            list.Add(f[1][0] == 'c' || f[1][0] == 'C' ? 0 : 1);
            list.Add(slot);
            list.Add(d);
            list.Add(t);
        }
        return list;
    }

    static void ViLog(string s)
    {
        try { File.AppendAllText(Path.Combine(Path.GetDirectoryName(typeof(H).Assembly.Location), "GTA6Hud.wheel.log"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + Environment.NewLine); }
        catch (Exception) { }
    }
}
