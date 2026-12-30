

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using GTA;
using GTA.Native;
using GTA.UI;
using H = GTA6Hud.GTA6Hud;

public static class ViMapSnap
{
    public static bool _viMapSnapDone;         // the patcher's marker

    const float WaypointReach = 40f;           // canvas px round the waypoint's point or its pin
    const float PinLift = 18f;                 // DrawPauseMap draws the pin this far above the point

    static bool _vmsCfg, _vmsOn;
    static int _vmsTick;

    static void ViMsCfg(H hud)
    {
        if (_vmsCfg) return;
        _vmsCfg = true;
        _vmsOn = true;
        try
        {
            _vmsOn = hud.Settings.GetValue("PauseMenu", "SnapToBlips", true);
        }
        catch
        {
        }
    }

    // DrawPauseMap's blip size at this zoom, and how near the cursor has to be for a blip to take it.
    static float ViMsBlipSize(H hud)
    {
        return Math.Max(22f, Math.Min(34f, 18f + hud._mapZoom * 3f));
    }

    static float ViMsReach(H hud)
    {
        return ViMsBlipSize(hud) * 0.5f + 16f;
    }

    // What the cursor at sx, sy (canvas px) is on: 1 the waypoint (its point or its pin, within 40 px), 2 a blip (within
    // reach), 0 nothing; whichever is nearer, the waypoint on a tie (it sits on the blip it was put on, and the next
    // press takes it off). wx, wy: its world position; sprite: the blip's.
    static int ViMsFind(H hud, float sx, float sy, out float wx, out float wy, out int sprite)
    {
        wx = 0f;
        wy = 0f;
        sprite = 0;
        ViMsCfg(hud);
        if (!_vmsOn) return 0;
        int kind = ViMsNearestBlip(hud, sx, sy, out wx, out wy, out sprite);
        float bd = kind == 2 ? ViMsScreenDist(hud, wx, wy, sx, sy, 0f) : float.MaxValue;
        float x, y;
        if (hud.WaypointWorld(out x, out y))
        {
            float d = Math.Min(ViMsScreenDist(hud, x, y, sx, sy, 0f), ViMsScreenDist(hud, x, y, sx, sy, PinLift));
            if (d < WaypointReach && d <= bd + 4f)
            {
                wx = x;
                wy = y;
                sprite = 0;
                return 1;
            }
        }
        return kind;
    }

    // Canvas px from sx, sy to the world point x, y on the map, lifted by `lift` px.
    static float ViMsScreenDist(H hud, float x, float y, float sx, float sy, float lift)
    {
        float px = hud.MapScreenX(H.WorldToMapX(x)) - sx;
        float py = hud.MapScreenY(H.WorldToMapY(y)) - lift - sy;
        return (float)Math.Sqrt(px * px + py * py);
    }

    static int ViMsNearestBlip(H hud, float sx, float sy, out float wx, out float wy, out int sprite)
    {
        wx = 0f;
        wy = 0f;
        sprite = 0;
        float reach = ViMsReach(hud);
        float best = reach * reach;
        bool found = false;
        List<H.MapBlip> blips = hud._mapBlips;
        for (int k = 0; k < blips.Count; k++)
        {
            H.MapBlip b = blips[k];
            float bx = hud.MapScreenX(H.WorldToMapX(b.X)) - sx;
            float by = hud.MapScreenY(H.WorldToMapY(b.Y)) - sy;
            float d = bx * bx + by * by;
            if (d < best)
            {
                best = d;
                found = true;
                wx = b.X;
                wy = b.Y;
                sprite = b.Sprite;
            }
        }
        return found ? 2 : 0;
    }

    // The mouse over the map itself, not the tabs, the INDEX list or the prompts.
    static bool ViMsMouseOnMap(H hud, float sx, float sy)
    {
        float w = GTA6Hud.Lay.CanvasWidth;
        if (sx < 0f || sy < 100f) return false;
        // The INDEX panel as DrawLegend draws it (and LegendInput takes the mouse in): 32, 104, 384 wide, 52 + 44 a row
        // (+ 8), whenever there's anything in it.
        int rows = Math.Min(15, hud._legend.Count - hud._legendScroll);
        if (hud._legend.Count > 0 && sx >= 24f && sx <= 424f && sy >= 96f && sy <= 104f + 52f + 44f * rows + 16f) return false;
        if (sx > w - 440f && sy > 860f) return false;
        if (sx < 640f && sy > 950f) return false;
        return true;
    }

    // The legend's name for a blip's icon (BANKS, AMMU-NATION...), or null.
    static string ViMsName(int sprite)
    {
        var kinds = H.LegendKinds;
        if (kinds == null) return null;
        for (int k = 0; k < kinds.Length; k++)
            if (kinds[k].Item1 == sprite) return kinds[k].Item2;
        return null;
    }

    static void ViCore__PauseMapInput(H hud, H.PmInput i, GTA6Hud.PauseLayout.Frame f) { }

    // Controller: the reticle in the middle snaps to what's under it.
    static void GTA6Hud__PauseMapInput(H hud, H.PmInput i, GTA6Hud.PauseLayout.Frame f)
    {
        float cx0 = hud._mapCX, cy0 = hud._mapCY;
        int now = Environment.TickCount;
        float dt = Math.Min(0.05f, Math.Max(0.001f, (now - _vmsTick) / 1000f));
        _vmsTick = now;
        ViCore__PauseMapInput(hud, i, f);
        ViMsCfg(hud);
        if (!_vmsOn || hud._pmPage != 0 || !H.UsingPad() || i.LB || i.RB || i.Back) return;
        float stx = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 30);
        float sty = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 31);
        bool moving = Math.Abs(stx) > 0.15f || Math.Abs(sty) > 0.15f
            || Game.IsKeyPressed(Keys.Left) || Game.IsKeyPressed(Keys.Right) || Game.IsKeyPressed(Keys.Up) || Game.IsKeyPressed(Keys.Down);
        float cx = GTA6Hud.Lay.CanvasWidth * 0.5f, cy = 540f;
        float wx, wy;
        int sprite;
        if (ViMsFind(hud, cx, cy, out wx, out wy, out sprite) == 0) return;
        float tmx = H.WorldToMapX(wx), tmy = H.WorldToMapY(wy);
        if (moving)
        {
            // A little drag over a blip: half speed within 60% of its reach. Only for a stick's pan, not a jump
            // (RECENTER, the INDEX list).
            float dx = hud._mapCX - cx0, dy = hud._mapCY - cy0;
            float pan = 820f * dt / hud._mapZoom * 1.5f;
            float ox = (tmx - hud._mapCX) * hud._mapZoom, oy = (tmy - hud._mapCY) * hud._mapZoom;
            float near = ViMsReach(hud) * 0.6f;
            if (Math.Abs(dx) + Math.Abs(dy) <= pan && ox * ox + oy * oy < near * near)
            {
                hud._mapCX = cx0 + dx * 0.5f;
                hud._mapCY = cy0 + dy * 0.5f;
            }
            return;
        }
        float k = Math.Min(1f, dt * 12f);
        // Inside the bounds PauseMapInput keeps the map in, so a blip past the edge doesn't make it shake.
        hud._mapCX = Math.Max(0f, Math.Min(H.ViPicW(1024f), hud._mapCX + (tmx - hud._mapCX) * k));
        hud._mapCY = Math.Max(0f, Math.Min(H.ViPicH(1536f), hud._mapCY + (tmy - hud._mapCY) * k));
    }

    static void ViCore__ToggleWaypoint(H hud, float sx, float sy) { }

    // Set or take off the waypoint where the cursor is: on the waypoint (or its pin) it comes off, on a blip it goes on
    // the blip itself (and the mouse pointer moves onto it), elsewhere GTA6Hud's own.
    static void GTA6Hud__ToggleWaypoint(H hud, float sx, float sy)
    {
        bool pad = H.UsingPad();
        float wx = 0f, wy = 0f;
        int sprite = 0;
        int kind = pad || ViMsMouseOnMap(hud, sx, sy) ? ViMsFind(hud, sx, sy, out wx, out wy, out sprite) : 0;
        if (kind == 0)
        {
            ViCore__ToggleWaypoint(hud, sx, sy);
            return;
        }
        if (kind == 1)
        {
            Function.Call(Hash.SET_WAYPOINT_OFF);
            H.PmSound("BACK");
            return;
        }
        float px = hud.MapScreenX(H.WorldToMapX(wx));
        float py = hud.MapScreenY(H.WorldToMapY(wy));
        Function.Call(Hash.SET_NEW_WAYPOINT, wx, wy);
        Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "WAYPOINT_SET", "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
        if (!pad) Function.Call(Hash.SET_CURSOR_POSITION, px / GTA6Hud.Lay.CanvasWidth, py / 1080f);
    }

    static void ViCore__DrawPauseMap(H hud, GTA6Hud.PauseLayout.Frame f, float master) { }

    // The ring on the blip the mouse is on and its name over the place name; while the pointer is on the waypoint,
    // DrawPauseMap is given the waypoint's point as the pointer, so its prompt says REMOVE DESTINATION.
    static void GTA6Hud__DrawPauseMap(H hud, GTA6Hud.PauseLayout.Frame f, float master)
    {
        bool pad = H.UsingPad();
        float sx = pad ? GTA6Hud.Lay.CanvasWidth * 0.5f : hud._pmMouseX;
        float sy = pad ? 540f : hud._pmMouseY;
        float wx = 0f, wy = 0f;
        int sprite = 0;
        int kind = 0;
        if (!hud._mapDragging && (pad || ViMsMouseOnMap(hud, sx, sy))) kind = ViMsFind(hud, sx, sy, out wx, out wy, out sprite);
        float px = kind == 0 ? 0f : hud.MapScreenX(H.WorldToMapX(wx));
        float py = kind == 0 ? 0f : hud.MapScreenY(H.WorldToMapY(wy));
        float mx0 = hud._pmMouseX, my0 = hud._pmMouseY;
        if (kind == 1 && !pad)
        {
            hud._pmMouseX = px;
            hud._pmMouseY = py;
        }
        try
        {
            ViCore__DrawPauseMap(hud, f, master);
        }
        finally
        {
            hud._pmMouseX = mx0;
            hud._pmMouseY = my0;
        }
        if (kind == 0) return;
        float ring = ViMsBlipSize(hud) + 14f;
        if (kind == 2 && !pad)
        {
            float pulse = 1f + 0.06f * (float)Math.Sin(Environment.TickCount / 160.0);
            hud.PmIcon("I:target_ring", px, py, ring * pulse, Color.FromArgb((int)(230f * master), 255, 255, 255), 0f);
        }
        string name = kind == 1 ? "DESTINATION" : ViMsName(sprite);
        if (name == null) return;
        // GTA VI's map cursor is the middle of the screen, and its tooltip card sits in the right part of the centre
        // panel, about 70 px right of the middle at 1080p: a controller's card goes there, the mouse's beside the blip.
        ViMsCard(hud, kind == 1 ? "I:waypoint" : "B:" + sprite, name, ViMsDistance(wx, wy), px, kind == 1 ? py - PinLift : py,
            pad ? 70f : ring * 0.5f + 8f, master);
    }

    // How far the player is from x, y, as GTA6Hud writes distances: feet to 1,000, then miles.
    static string ViMsDistance(float x, float y)
    {
        GTA.Math.Vector3 me = Game.Player.Character.Position;
        float dx = x - me.X, dy = y - me.Y;
        float feet = (float)Math.Sqrt(dx * dx + dy * dy) * 3.28084f;
        if (feet < 1000f) return ((int)Math.Round(feet / 10f) * 10).ToString(System.Globalization.CultureInfo.InvariantCulture) + " ft";
        return (feet / 5280f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " mi";
    }

    // A card beside what the cursor is on, laid out like GTA VI's map tooltip card (map_scripted/controls/tooltip_card:
    // 20 px margins, a header row of a 48 px icon box and the title): the blip's icon, its name, and how far it is under
    // the name. Right of it, or left near the right edge; in the place-name box's colours.
    static void ViMsCard(H hud, string icon, string name, string distance, float px, float py, float gap, float master)
    {
        const float pad = 20f, box = 48f, inner = 12f;
        float nameW = hud.PmMeasure(name, 17f, 101);
        float distW = hud.PmMeasure(distance, 14f, 101);
        float w = pad + box + inner + Math.Max(nameW, distW) + pad;
        float h = pad + box + pad;
        float x = px + gap;
        if (x + w > GTA6Hud.Lay.CanvasWidth - 24f) x = px - gap - w;
        float y = Math.Max(110f, Math.Min(1080f - 130f - h, py - h * 0.5f));
        hud.PmStretch("I:white", x, y, w, h, Color.FromArgb((int)(215f * master), 24, 22, 36));
        hud.PmStretch("I:white", x + pad, y + pad, box, box, Color.FromArgb((int)(230f * master), 44, 41, 62));
        hud.PmIcon(icon, x + pad + box * 0.5f, y + pad + box * 0.5f, 40f, Color.FromArgb((int)(255f * master), 255, 255, 255), 0f);
        float tx = x + pad + box + inner;
        H.VpText(hud, name, tx, y + pad + 5f, 17f, Color.FromArgb((int)(255f * master), 255, 255, 255), Alignment.Left, 101);
        H.VpText(hud, distance, tx, y + pad + 29f, 14f, Color.FromArgb((int)(200f * master), 190, 186, 204), Alignment.Left, 101);
    }
}
