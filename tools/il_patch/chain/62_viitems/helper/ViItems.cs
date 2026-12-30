

using System.Collections.Generic;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;
using C = GTA6Hud.Clothing;

public static class ViItems
{
    public static bool _viItemsDone;

    // prop 0 drawable d (texture t, or int.MinValue: any) is a mask for this ped's model, not a hat
    public static bool ViHatIsMask(int model, int d, int t)
    {
        if (d < 0) return false;
        if (H.ViMaskProp(model, d)) return true;
        List<int> x = H._viExtraMasks;
        if (x == null) return false;
        for (int i = 0; i + 4 < x.Count; i += 5)
        {
            if (x[i] != model || x[i + 1] != 1 || x[i + 2] != 0 || x[i + 3] != d) continue;
            // an extra tied to one texture: only a known texture can match it, so a hat sharing the drawable stays
            if (x[i + 4] < 0 || (t != int.MinValue && t == x[i + 4])) return true;
        }
        return false;
    }

    static bool IsHatSlot(C.Slot s) => s != null && s.IsProp && s.Index == 0;

    public static SortedSet<int> Clothing__OwnedList(Ped ped, C.Slot s)
    {
        string key = C.OwnedKey(ped, s);
        if (!C._ownedProps.TryGetValue(key, out SortedSet<int> value))
        {
            value = new SortedSet<int>();
            C._ownedProps[key] = value;
        }
        if (IsHatSlot(s) && value.Count != 0)
        {
            // index loops, not foreach: the step-25 copier can't import SortedSet<int>.Enumerator / List<int>.Enumerator
            int model = ped.Model.Hash;
            int lo = value.Min, hi = value.Max;
            for (int d = lo; d <= hi; d++)
                if (value.Contains(d) && ViHatIsMask(model, d, int.MinValue)) value.Remove(d);
        }
        return value;
    }

    public static void Clothing__NoteWornProps(Ped ped)
    {
        bool changed = false;
        int model = ped.Model.Hash;
        foreach (C.Slot slot in C.Slots)
        {
            if (!slot.IsProp || slot.Index < 0) continue;
            int d = Function.Call<int>(Hash.GET_PED_PROP_INDEX, ped.Handle, slot.Index);
            if (d < 0) continue;
            if (slot.Index == 0 && ViHatIsMask(model, d, Function.Call<int>(Hash.GET_PED_PROP_TEXTURE_INDEX, ped.Handle, 0))) continue;
            if (C.OwnedList(ped, slot).Add(d)) changed = true;
        }
        if (changed) C.SaveOwned();
    }

    public static int Clothing__CurrentIndex(Ped ped, C.Slot s)
    {
        int m = H.ViMaskCurrent(ped, s);
        if (m != int.MinValue) return m;
        if (s.Index < 0) return -1;
        if (s.IsProp)
        {
            int d = Function.Call<int>(Hash.GET_PED_PROP_INDEX, ped.Handle, s.Index);
            if (d >= 0 && s.Index == 0 && ViHatIsMask(ped.Model.Hash, d, Function.Call<int>(Hash.GET_PED_PROP_TEXTURE_INDEX, ped.Handle, 0))) return -1;
            return d;
        }
        return Function.Call<int>(Hash.GET_PED_DRAWABLE_VARIATION, ped.Handle, s.Index) - 1;
    }

    public static List<int> GTA6Hud__EquipmentOwned(H hud)
    {
        var list = new List<int>();
        Ped p = Game.Player.Character;
        if (p != null && p.Exists() && p.Weapons.HasWeapon(WeaponHash.Flashlight)) list.Add(0);
        return list;
    }

    public static H.WheelSlot GTA6Hud__EquipmentSlot(H hud)
    {
        List<int> list = hud.EquipmentOwned();
        if (list.Count == 0) return new H.WheelSlot { Ring = 5, Label = "EQUIPMENT" };
        int n = list.IndexOf(hud._equipIndex);
        if (n < 0) { n = 0; hud._equipIndex = list[0]; }
        return new H.WheelSlot
        {
            Ring = 5,
            Label = H.EquipmentNames[hud._equipIndex],
            IsEquipment = true,
            Available = true,
            On = hud._equipActive == hud._equipIndex,
            VariationIndex = n,
            VariationCount = list.Count
        };
    }
}
