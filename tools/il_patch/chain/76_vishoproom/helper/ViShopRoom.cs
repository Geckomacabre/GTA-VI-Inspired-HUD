

using System;
using GTA;
using GTA.Math;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViShopRoom
{
    public static bool _viShopRoomDone;
    static int _vsrAt, _vsrRoom;
    static bool _vsrClothes, _vsrHair, _vsrGun;

    static void VsrScan(Ped player)
    {
        int room = Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, player);
        int now = Environment.TickCount;
        if (room == _vsrRoom && now - _vsrAt < 500 && now - _vsrAt >= 0) return;
        _vsrAt = now;
        _vsrRoom = room;
        _vsrClothes = false;
        _vsrHair = false;
        _vsrGun = false;
        if (room == 0) return;
        Vector3 p = player.Position;
        for (int i = 0; i < H.ShopStands.Length; i++)
        {
            Vector3 rack = H.ShopStands[i].Rack;
            bool barber = H.ShopStands[i].Key == "BARBER";
            if (barber ? _vsrHair : _vsrClothes) continue;
            if (Vector3.Distance2D(p, rack) > 40f) continue;
            if (Function.Call<int>(Hash.GET_INTERIOR_AT_COORDS, rack.X, rack.Y, rack.Z) != room) continue;
            if (barber) _vsrHair = true;
            else _vsrClothes = true;
        }
        int clerkA = Game.GenerateHash(H.AmmuClerks[0]);
        int clerkB = H.AmmuClerks.Length > 1 ? Game.GenerateHash(H.AmmuClerks[1]) : clerkA;
        Ped[] near = World.GetNearbyPeds(p, 30f);
        for (int i = 0; i < near.Length; i++)
        {
            Ped c = near[i];
            if (c == null || !c.Exists() || c.IsDead) continue;
            int m = c.Model.Hash;
            if (m != clerkA && m != clerkB) continue;
            if (Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, c) != room) continue;
            _vsrGun = true;
            break;
        }
    }

    static bool VsrIn(Ped player, string which)
    {
        VsrScan(player);
        if (which == "gunclub_shop") return _vsrGun;
        if (which == "hairdo_shop_sp") return _vsrHair;
        return _vsrClothes;
    }

    public static string GTA6Hud__VshWhich(H hud, Ped player)
    {
        _viShopRoomDone = true;
        if (player == null || !player.Exists() || player.IsDead || player.IsInVehicle()) return null;
        if (hud.MissionNeedsVanillaShops()) return null;
        if (Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, player) == 0) return null;
        if (H._vshClothesHash == 0)
        {
            H._vshClothesHash = Game.GenerateHash("clothes_shop_sp");
            H._vshHairHash = Game.GenerateHash("hairdo_shop_sp");
            H._vshGunHash = Game.GenerateHash("gunclub_shop");
        }
        if (!H._viWardrobeOff)
        {
            bool clothes = H.VshRunning(H._vshClothesHash) && VsrIn(player, "clothes_shop_sp");
            bool hair = !clothes && H.VshRunning(H._vshHairHash) && VsrIn(player, "hairdo_shop_sp");
            if ((clothes || hair) && (hud._wPhase != 0 || H.VshServes(hud, player)))
                return clothes ? "clothes_shop_sp" : "hairdo_shop_sp";
        }
        if (!H._viGunStoreOff && !H.IsLucia(player) && H.VshRunning(H._vshGunHash) && VsrIn(player, "gunclub_shop")) return "gunclub_shop";
        return null;
    }

    public static bool GTA6Hud__VshStillIn(H hud, Ped player)
    {
        if (player == null || !player.Exists() || player.IsDead || player.IsInVehicle()) return false;
        if (hud.MissionNeedsVanillaShops()) return false;
        if (Function.Call<int>(Hash.GET_INTERIOR_FROM_ENTITY, player) == 0) return false;
        if (!H.VshRunning(H._vshLatchedHash)) return false;
        // our own wardrobe open / fading in this shop: keep the hold whatever the scan says
        if (H._vshLatched != "gunclub_shop" && hud._wPhase != 0) return !H._viWardrobeOff;
        if (!VsrIn(player, H._vshLatched)) return false;
        if (H._vshLatched == "gunclub_shop") return !H._viGunStoreOff;
        return !H._viWardrobeOff;
    }
}
