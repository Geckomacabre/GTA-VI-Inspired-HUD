

using System;
using System.Drawing;
using System.Windows.Forms;
using GTA;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;
using HN = GTA6Hud;
using GTA.Math;
using LemonUI.Tools;

public static class ViInventory
{
    static bool _viInventoryDone;   // the patcher's marker

    public static bool _viBagWorn;
    public static bool _viTrunkTabs;
    public static bool _viSparesToTrunk;
    public static bool _viBagTab;
    public static int _viBagTabAt;
    public static int _viTrunkTab;
    public static int _viTrunkTabAt;
    public static bool _viTrunkOwned;
    public static float _viTrunkPanelY;
    static bool _viTrunkTabDown;
    static bool _viBagClickDown;

    public static void ViInvMark() { _viInventoryDone = true; }

    // ---- the wheel's BAG tab ----

    static bool ViBagOffered(H hud)
    {
        return _viBagWorn && HN.Ref.ItemsTabEnabled && hud._wheelTab != H.WheelTab.Consumables;
    }

    public static void GTA6Hud__HandleWheelTabInput(H hud, Ped player)
    {
        if (_viBagTab && Game.GameTime - _viBagTabAt > 500) _viBagTab = false;   // the wheel was shut without CloseWheel
        if (!hud._wheelOpen || !ViBagOffered(hud))
        {
            _viBagTab = false;
            ViCore__HandleWheelTabInput(hud, player);
            return;
        }
        Game.DisableControlThisFrame(GTA.Control.FrontendRb);
        Game.DisableControlThisFrame(GTA.Control.Cover);
        bool down = H.UsingPad() ? Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 206) : Game.IsKeyPressed(Keys.Q);
        bool edge = down && !hud._rbWasDown;
        if (_viBagTab)
        {
            // BAG: ViExtras has the input; only the tab key is GTA6Hud's (back to WEAPONS)
            _viBagTabAt = Game.GameTime;
            hud._highlightIndex = -1;
            if (edge)
            {
                _viBagTab = false;
                hud._wheelTab = H.WheelTab.Items;   // so SwitchTab below resets the highlight
                hud.SwitchTab(H.WheelTab.Weapons);
            }
            hud._rbWasDown = down;
            return;
        }
        if (edge && hud._wheelTab == H.WheelTab.Items)
        {
            ViEnterBag(hud);
            hud._rbWasDown = down;
            return;
        }
        ViCore__HandleWheelTabInput(hud, player);
    }

    static void ViEnterBag(H hud)
    {
        _viBagTab = true;
        _viBagTabAt = Game.GameTime;
        hud._wheelTab = H.WheelTab.Items;   // the wheel underneath stays on ITEMS: nothing to equip on release
        hud._highlightIndex = -1;
        hud._pointerX = 0f;
        hud._pointerY = 0f;
    }

    public static void GTA6Hud__HandleWheelMouse(H hud, bool usingStick)
    {
        bool offered = hud._wheelOpen && ViBagOffered(hud) && HN.Ref.WheelMouseEnabled;
        bool click = offered && (Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 237) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 24));
        bool edge = click && !_viBagClickDown;
        _viBagClickDown = click;
        PointF p = new PointF(H.ViFromScreen(Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 239) * H.ViRealW()), Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 240) * 1080f);
        if (_viBagTab)
        {
            if (edge && (H.Contains(hud._tabRects[0], p) || H.Contains(hud._tabRects[1], p)))
            {
                bool weapons = H.Contains(hud._tabRects[0], p);
                _viBagTab = false;
                hud._wheelTab = weapons ? H.WheelTab.Items : H.WheelTab.Weapons;
                hud.SwitchTab(weapons ? H.WheelTab.Weapons : H.WheelTab.Items);
                hud._clickWasDown = true;
                return;
            }
            if (HN.Ref.WheelMouseEnabled) GameScreen.ShowCursorThisFrame();
            hud._clickWasDown = click;
            hud._highlightIndex = -1;
            return;
        }
        ViCore__HandleWheelMouse(hud, usingStick);
        if (edge && H.Contains(hud._tabRects[2], p))
        {
            ViEnterBag(hud);
        }
    }

    public static void GTA6Hud__CloseWheel(H hud, Ped player)
    {
        if (_viBagTab) hud._highlightIndex = -1;   // releasing on BAG equips nothing
        _viBagTab = false;
        ViCore__CloseWheel(hud, player);
    }

    public static void GTA6Hud__DrawWheelCore(H hud)
    {
        if (!_viBagTab)
        {
            ViCore__DrawWheelCore(hud);
            return;
        }
        // ViExtras draws the bag's page over the ring
        hud.DrawWheelRing();
        hud.DrawWheelTabs();
        hud._slotRects.Clear();
    }

    public static void GTA6Hud__DrawWheelTabs(H hud)
    {
        if (!ViBagOffered(hud) || !hud.KitReady())
        {
            hud._tabRects[2] = RectangleF.Empty;
            ViCore__DrawWheelTabs(hud);
            return;
        }
        // three tabs, centred on 960 like the two: WEAPONS 118.51 wide, ITEMS and BAG 89.48 (the ITEMS art)
        Color on = Color.White;
        Color off = hud.KitColor("tab_inactive", Color.FromArgb(243, 25, 32, 51));
        off = Color.FromArgb(255, off.R, off.G, off.B);
        int tab = _viBagTab ? 2 : (hud._wheelTab == H.WheelTab.Weapons ? 0 : 1);
        float x0 = 811.27f;
        float x1 = x0 + 118.51f;
        float x2 = x1 + 89.48f;
        hud.KitTex("hud_tab_w", x0, 92.22f, 118.51f, 34.23f, tab == 0 ? on : off, H.KitAnchor.Centre);
        hud.KitTex("hud_tab_i", x1, 92.22f, 89.48f, 34.23f, tab == 1 ? on : off, H.KitAnchor.Centre);
        hud.KitTex("hud_tab_i", x2, 92.22f, 89.48f, 34.23f, tab == 2 ? on : off, H.KitAnchor.Centre);
        float outline = hud._kitOutline;
        hud._kitOutline = 0f;
        hud.KitText("WEAPONS", 'C', 26f, x0 + 19.25f, 92.34f, 80f, 34f, tab == 0 ? Color.Black : Color.White, 1, H.KitAnchor.Centre);
        hud.KitText("ITEMS", 'C', 26f, x1 + 20.95f, 92.34f, 50f, 34f, tab == 1 ? Color.Black : Color.White, 1, H.KitAnchor.Centre);
        hud.KitText("BAG", 'C', 26f, x2 + 20.95f, 92.34f, 50f, 34f, tab == 2 ? Color.Black : Color.White, 1, H.KitAnchor.Centre);
        hud._kitOutline = outline;
        hud._tabRects[0] = new RectangleF(H.KX(x0, H.KitAnchor.Centre), 92.22f, 118.51f, 34.23f);
        hud._tabRects[1] = new RectangleF(H.KX(x1, H.KitAnchor.Centre), 92.22f, 89.48f, 34.23f);
        hud._tabRects[2] = new RectangleF(H.KX(x2, H.KitAnchor.Centre), 92.22f, 89.48f, 34.23f);
        if (HN.Ref.TabsGlyphEnabled)
        {
            CustomSprite s = H.UsingPad() ? hud.GetNamedIcon(HN.HudAssets.GlyphFileFor(HN.Ref.TabsGlyphId)) : hud.GetNamedIcon("Keys/key_vi_Q.png");
            if (s != null)
            {
                float n = 30f;
                s.Position = new PointF(H.ToSprite(H.KX(960f, H.KitAnchor.Centre) - n * 0.5f), H.ToSprite(66.3f - n * 0.5f));
                s.Size = new SizeF(H.ToSprite(n), H.ToSprite(n));
                s.Color = Color.White;
                HN.UiFx.Draw(s);
            }
        }
    }

    // ---- the trunk's tabs ----

    static bool ViTrunkTabShown(int tab)
    {
        if (tab == 0) return true;
        if (tab == 3) return true;
        return _viTrunkOwned;
    }

    static bool ViTrunkLeaving(H hud)
    {
        for (int i = 0; i < hud._trunkItems.Count; i++)
        {
            if (hud._trunkItems[i].Leaving) return true;
        }
        return false;
    }

    public static void GTA6Hud__RunOpenTrunk(H hud, Ped player)
    {
        Vehicle car = hud._trunkVehicle;
        if (!_viTrunkTabs || car == null || !car.Exists())
        {
            _viTrunkTab = 0;
            ViCore__RunOpenTrunk(hud, player);
            return;
        }
        _viTrunkOwned = HN.TrunkStorage.IsPersonal(car.Mods.LicensePlate);
        if (Game.GameTime - _viTrunkTabAt > 1000) _viTrunkTab = 0;   // a trunk opened anew starts on WEAPONS
        _viTrunkTabAt = Game.GameTime;
        _viTrunkPanelY = HN.Lay.U(H.ViTrunkY(128f));
        bool pad = H.UsingPad();
        bool next = pad ? Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 206) : Game.IsKeyPressed(Keys.Q);
        bool prev = pad && Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 205);
        bool any = next || prev;
        if (any && !_viTrunkTabDown && !ViTrunkLeaving(hud))
        {
            int t = _viTrunkTab;
            for (int i = 0; i < 4; i++)
            {
                t = (t + (prev ? 3 : 1)) % 4;
                if (ViTrunkTabShown(t)) break;
            }
            _viTrunkTab = t;
            hud._trunkConfirmWasDown = true;
            hud._trunkStoreWasDown = true;
        }
        _viTrunkTabDown = any;
        if (!ViTrunkTabShown(_viTrunkTab)) _viTrunkTab = 0;
        if (_viTrunkTab == 0)
        {
            ViCore__RunOpenTrunk(hud, player);
            if (hud._trunkOpen) ViTrunkStrip(hud);
            return;
        }
        // OUTFITS / ACCESSORIES / BAGS: ViExtras has the panel; GTA6Hud keeps the lid, the camera and the close key
        Function.Call(Hash.DISABLE_ALL_CONTROL_ACTIONS, 0);
        if (Function.Call<float>(Hash.GET_VEHICLE_DOOR_ANGLE_RATIO, car, 5) < 0.9f) H.OpenTrunkLid(car);
        bool cancel = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 202) || Game.IsKeyPressed(Keys.Back);
        if (cancel && !hud._trunkCancelWasDown)
        {
            hud.CloseTrunk();
            _viTrunkTab = 0;
            return;
        }
        hud._trunkCancelWasDown = cancel;
        hud._trunkConfirmWasDown = true;
        hud._trunkStoreWasDown = true;
        float x = HN.Lay.CanvasWidth - HN.Lay.U(24f);
        hud.DrawText("TRUNK", x, HN.Lay.U(H.ViTrunkY(44f)), 20f, Color.White, Alignment.Right, GTA.UI.Font.ChaletComprimeCologne, true);
        ViTrunkStrip(hud);
    }

    static string ViTrunkTabName(int tab)
    {
        if (tab == 1) return "OUTFITS";
        if (tab == 2) return "ACCESSORIES";
        if (tab == 3) return "BAGS";
        return "WEAPONS";
    }

    static void ViTrunkStrip(H hud)
    {
        float x = HN.Lay.CanvasWidth - HN.Lay.U(24f);
        float y = HN.Lay.U(H.ViTrunkY(98f));
        float gap = HN.Lay.U(16f);
        for (int t = 3; t >= 0; t--)
        {
            if (!ViTrunkTabShown(t)) continue;
            string name = ViTrunkTabName(t);
            bool on = t == _viTrunkTab;
            float w = hud.MeasureText(name, 13f);
            hud.DrawText(name, x, y, 13f, on ? Color.White : Color.FromArgb(150, 150, 155), Alignment.Right, GTA.UI.Font.ChaletComprimeCologne, true);
            if (on) hud.Rect(x - w, y + HN.Lay.U(19f), w, HN.Lay.U(2f), Color.White);
            x -= w + gap;
        }
        hud.DrawText(H.UsingPad() ? "LB / RB" : "Q", x, y, 13f, Color.FromArgb(200, 200, 205), Alignment.Right, GTA.UI.Font.ChaletComprimeCologne, true);
    }

    // ---- spares: the personal vehicle's trunk first, then the ground as before ----

    public static void GTA6Hud__EnforceWheelSlots(H hud, Ped player)
    {
        if (H.ViAllWeaponsOn(hud) || Game.GameTime < hud._slotCheckAt) return;
        hud._slotCheckAt = Game.GameTime + 750;
        if (player.IsDead || player.IsInVehicle() || Game.IsMissionActive || hud._wallet.InShop || hud._wheelOpen || hud._trunkOpen || hud.CarryingBody) return;
        Weapon current = player.Weapons.Current;
        System.Collections.Generic.List<Weapon>[] kinds = new System.Collections.Generic.List<Weapon>[H.WheelKindSlots.Length];
        for (int i = 0; i < kinds.Length; i++) kinds[i] = new System.Collections.Generic.List<Weapon>();
        System.Collections.Generic.List<Weapon> owned = HN.WeaponTransfer.Owned(player);
        for (int o = 0; o < owned.Count; o++)
        {
            Weapon w = owned[o];   // a for loop: List<T>.Enumerator through the copier trips Cecil's import
            if (H.OutsideWheel(w.Hash, w.Group)) continue;
            System.Collections.Generic.List<Weapon> list = kinds[H.WheelKind(w.Group)];
            if (current != null && w.Hash == current.Hash) list.Insert(0, w);
            else list.Add(w);
        }
        string plate = _viSparesToTrunk ? HN.TrunkStorage.PersonalPlate : null;
        float side = 0.7f;
        for (int j = 0; j < kinds.Length; j++)
        {
            for (int k = H.WheelKindSlots[j]; k < kinds[j].Count; k++)
            {
                Weapon weapon = kinds[j][k];
                if (!string.IsNullOrEmpty(plate) && HN.TrunkStorage.Store(plate, 0, weapon.Hash, weapon.Ammo))
                {
                    HN.WeaponTransfer.Remove(player, weapon);
                    hud.InventoryNotice(string.Format(H.ViTr("{0} sent to your trunk"), H.WeaponDisplayName(weapon.Hash)));
                    continue;
                }
                Vector3 pos = player.Position + player.RightVector * side + player.ForwardVector * 0.4f + new Vector3(0f, 0f, HN.Ref.DropUpOffset);
                side = 0f - side + ((side > 0f) ? (-0.35f) : 0.35f);
                if (hud.SpawnWeaponPickup(weapon.Hash, weapon.Ammo, pos))
                {
                    HN.WeaponTransfer.Remove(player, weapon);
                    hud.InventoryNotice(H.WeaponDisplayName(weapon.Hash) + " dropped — slot full");
                }
            }
        }
    }

    public static void ViCore__HandleWheelTabInput(H hud, Ped player) { }
    public static void ViCore__HandleWheelMouse(H hud, bool usingStick) { }
    public static void ViCore__CloseWheel(H hud, Ped player) { }
    public static void ViCore__DrawWheelCore(H hud) { }
    public static void ViCore__DrawWheelTabs(H hud) { }
    public static void ViCore__RunOpenTrunk(H hud, Ped player) { }
}
