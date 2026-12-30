

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;
using C = GTA6Hud.Clothing;

public static class ViOutfit
{
    public static bool _viOutfitDone;
    public static bool _voLoaded;
    public static Dictionary<int, int[]> _voSaved;
    public static Dictionary<int, int[]> _voOther;
    public static Dictionary<int, bool> _voWearing;
    public static List<int> _voModels;   // every model with a line

    static string VoFile(C c)
    {
        return GTA6Hud.HudPaths.Save(c._hudDir, "outfits.txt");
    }

    static void VoLoad(C c)
    {
        if (_voLoaded) return;
        _voLoaded = true;
        _voSaved = new Dictionary<int, int[]>();
        _voOther = new Dictionary<int, int[]>();
        _voWearing = new Dictionary<int, bool>();
        _voModels = new List<int>();
        try
        {
            string f = VoFile(c);
            if (!File.Exists(f)) return;
            string[] lines = File.ReadAllLines(f);
            for (int i = 0; i < lines.Length; i++)
            {
                // <model> | <saved> | <other> | <wearing 0/1>
                string[] p = lines[i].Split('|');
                if (p.Length < 4) continue;
                int model;
                if (!int.TryParse(p[0].Trim(), out model)) continue;
                int[] s = p[1].Trim().Length > 0 ? C.ParseList(p[1].Trim()) : null;
                int[] o = p[2].Trim().Length > 0 ? C.ParseList(p[2].Trim()) : null;
                if (s != null) _voSaved[model] = s;
                if (o != null) _voOther[model] = o;
                _voWearing[model] = p[3].Trim() == "1";
                if (!_voModels.Contains(model)) _voModels.Add(model);
            }
        }
        catch { }
    }

    static void VoWrite(C c)
    {
        try
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < _voModels.Count; i++)
            {
                int m = _voModels[i];
                int[] s, o;
                bool w;
                _voSaved.TryGetValue(m, out s);
                _voOther.TryGetValue(m, out o);
                _voWearing.TryGetValue(m, out w);
                sb.Append(m).Append(" | ").Append(s != null ? C.Join(s) : "").Append(" | ")
                  .Append(o != null ? C.Join(o) : "").Append(" | ").Append(w ? "1" : "0").Append("\r\n");
            }
            File.WriteAllText(VoFile(c), sb.ToString());
        }
        catch { }
    }

    // the Clothing object shows this model's entry (HasSavedOutfit, WearingSavedOutfit)
    static void VoSync(C c, int model)
    {
        int[] s, o;
        bool w;
        c._savedOutfit = _voSaved.TryGetValue(model, out s) ? s : null;
        c._otherOutfit = _voOther.TryGetValue(model, out o) ? o : null;
        c._wearingSaved = _voWearing.TryGetValue(model, out w) && w && c._savedOutfit != null;
    }

    static void VoStore(C c, int model)
    {
        if (c._savedOutfit != null) _voSaved[model] = c._savedOutfit; else _voSaved.Remove(model);
        if (c._otherOutfit != null) _voOther[model] = c._otherOutfit; else _voOther.Remove(model);
        _voWearing[model] = c._wearingSaved;
        if (!_voModels.Contains(model)) _voModels.Add(model);
        VoWrite(c);
    }

    // Clothing.Apply, every value checked against this ped's model first
    static void VoApply(Ped ped, int[] v)
    {
        int n = (C.OutfitComponents.Length + C.OutfitProps.Length) * 2;
        if (ped == null || !ped.Exists() || v == null || v.Length < n) return;
        int h = ped.Handle;
        int k = 0;
        for (int i = 0; i < C.OutfitComponents.Length; i++)
        {
            int comp = C.OutfitComponents[i];
            int d = v[k], t = v[k + 1];
            k += 2;
            if (d < 0 || t < 0) continue;
            if (d >= Function.Call<int>(Hash.GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS, h, comp)) continue;
            if (t >= Function.Call<int>(Hash.GET_NUMBER_OF_PED_TEXTURE_VARIATIONS, h, comp, d)) continue;
            if (!Function.Call<bool>(Hash.IS_PED_COMPONENT_VARIATION_VALID, h, comp, d, t)) continue;
            Function.Call(Hash.SET_PED_COMPONENT_VARIATION, h, comp, d, t, 0);
        }
        for (int i = 0; i < C.OutfitProps.Length; i++)
        {
            int prop = C.OutfitProps[i];
            int d = v[k], t = v[k + 1];
            k += 2;
            if (d < 0)
            {
                Function.Call(Hash.CLEAR_PED_PROP, h, prop);
                continue;
            }
            if (d >= Function.Call<int>(Hash.GET_NUMBER_OF_PED_PROP_DRAWABLE_VARIATIONS, h, prop)) continue;
            if (t < 0 || t >= Function.Call<int>(Hash.GET_NUMBER_OF_PED_PROP_TEXTURE_VARIATIONS, h, prop, d)) continue;
            Function.Call(Hash.SET_PED_PROP_INDEX, h, prop, d, t, true);
        }
    }

    public static void Clothing__ToggleOutfit(C c, Ped ped)
    {
        if (ped == null || !ped.Exists()) return;
        VoLoad(c);
        int model = ped.Model.Hash;
        VoSync(c, model);
        if (c._savedOutfit == null)
        {
            c._savedOutfit = C.Snapshot(ped);
            c._wearingSaved = true;
        }
        else if (c._wearingSaved)
        {
            if (c._otherOutfit != null) VoApply(ped, c._otherOutfit);
            c._wearingSaved = false;
        }
        else
        {
            c._otherOutfit = C.Snapshot(ped);
            VoApply(ped, c._savedOutfit);
            c._wearingSaved = true;
        }
        VoStore(c, model);
        c.Save();
    }

    public static void Clothing__SaveCurrentOutfit(C c, Ped ped)
    {
        if (ped == null || !ped.Exists()) return;
        VoLoad(c);
        int model = ped.Model.Hash;
        VoSync(c, model);
        c._savedOutfit = C.Snapshot(ped);
        c._wearingSaved = true;
        VoStore(c, model);
        c.Save();
    }

    public static void ViCore__BuildClothingSlots(H hud, Ped player) { }
    public static void GTA6Hud__BuildClothingSlots(H hud, Ped player)
    {
        try
        {
            if (player != null && player.Exists())
            {
                C c = hud._clothing;
                VoLoad(c);
                VoSync(c, player.Model.Hash);
            }
        }
        catch { }
        ViCore__BuildClothingSlots(hud, player);
    }
}
