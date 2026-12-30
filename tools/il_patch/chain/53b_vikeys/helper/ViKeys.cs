// GTA6Hud chain step 53b (2026-12-03, on fbdc4d51 = step 53): keyboard controls for the slim jim and key cloner rings,
// the camera locked while a ring is up, and every hard-coded keyboard key rebindable.
//   [SlimJim] / [KeyCloner]: TurnLeft = A, TurnRight = D, Confirm = W (hold: work the spot; left mouse does the same),
//     Cancel = Back (Escape also cancels), MouseTurns = True. The pad stays the left stick + B, as before.
//   [KeyRemap]: <key GTA6Hud uses> = <key to use instead>, e.g. "E = F". Every keyboard read of GTA6Hud's (prompts,
//     menus, minigames) goes through it, and the prompts' key labels follow it. Key names: .NET Keys (A, F, Back, Return,
//     Space, Tab, ShiftKey, Left, ...); the labels BKSP / ENTER / SPACE / TAB / ESC are understood too.
// Bindings are read when GTA6Hud's settings object changes (load, F10, a runtime reload): nothing is written to the ini.
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using GTA;
using GTA.Native;
using H = GTA6Hud.GTA6Hud;

public static class ViKeys
{
    public static bool _viKeysDone;
    public static object _vkFrom;
    public static Dictionary<Keys, Keys> _vkMap;
    public static Keys _vkSjL, _vkSjR, _vkSjOk, _vkSjNo, _vkKcL, _vkKcR, _vkKcOk, _vkKcNo;
    public static bool _vkSjMouse, _vkKcMouse;

    static Keys K(ScriptSettings s, string sec, string key, Keys def)
    {
        string v = s == null ? null : s.GetValue<string>(sec, key, null);
        Keys k;
        return v != null && ViParse(v, out k) ? k : def;
    }

    public static bool ViParse(string v, out Keys k)
    {
        v = (v ?? "").Trim();
        string u = v.ToUpperInvariant();
        if (u == "BKSP" || u == "BACKSPACE") { k = Keys.Back; return true; }
        if (u == "ENTER") { k = Keys.Return; return true; }
        if (u == "ESC") { k = Keys.Escape; return true; }
        if (u == "SHIFT") { k = Keys.ShiftKey; return true; }
        if (u == "CTRL") { k = Keys.ControlKey; return true; }
        if (u.Length == 1 && u[0] >= '0' && u[0] <= '9') { k = Keys.D0 + (u[0] - '0'); return true; }
        return Enum.TryParse(v, true, out k) && k != Keys.None;
    }

    public static string ViLabel(Keys k)
    {
        if (k >= Keys.A && k <= Keys.Z) return k.ToString();
        if (k >= Keys.D0 && k <= Keys.D9) return ((int)(k - Keys.D0)).ToString();
        switch (k)
        {
            case Keys.Back: return "BKSP";
            case Keys.Return: return "ENTER";
            case Keys.Space: return "SPACE";
            case Keys.Escape: return "ESC";
            case Keys.Tab: return "TAB";
            case Keys.ShiftKey: case Keys.LShiftKey: return "SHIFT";
            case Keys.ControlKey: case Keys.LControlKey: return "CTRL";
        }
        return k.ToString().ToUpperInvariant();
    }

    public static void ViKeysCfg()
    {
        H hud = H._viTgHud;
        ScriptSettings s = hud == null ? null : hud.Settings;
        if (_vkMap != null && ReferenceEquals(s, _vkFrom)) return;
        _vkFrom = s;
        _vkMap = new Dictionary<Keys, Keys>();
        _vkSjL = K(s, "SlimJim", "TurnLeft", Keys.A);
        _vkSjR = K(s, "SlimJim", "TurnRight", Keys.D);
        _vkSjOk = K(s, "SlimJim", "Confirm", Keys.W);
        _vkSjNo = K(s, "SlimJim", "Cancel", Keys.Back);
        _vkSjMouse = s == null || H.ViK(s, "SlimJim", "MouseTurns", true);
        _vkKcL = K(s, "KeyCloner", "TurnLeft", Keys.A);
        _vkKcR = K(s, "KeyCloner", "TurnRight", Keys.D);
        _vkKcOk = K(s, "KeyCloner", "Confirm", Keys.W);
        _vkKcNo = K(s, "KeyCloner", "Cancel", Keys.Back);
        _vkKcMouse = s == null || H.ViK(s, "KeyCloner", "MouseTurns", true);
        if (s == null) return;
        try
        {
            foreach (string name in s.GetAllKeyNames("KeyRemap"))
            {
                Keys from, to;
                if (ViParse(name, out from) && ViParse(s.GetValue<string>("KeyRemap", name, ""), out to)) _vkMap[from] = to;
            }
        }
        catch { }
    }

    // ---- the remap (the patcher points GTA6Hud's own Game.IsKeyPressed / Btn calls here) ----

    public static bool ViKeyDown(Keys k)
    {
        ViKeysCfg();
        Keys to;
        return Game.IsKeyPressed(_vkMap.TryGetValue(k, out to) ? to : k);
    }

    static string Relabel(string key)
    {
        ViKeysCfg();
        Keys k, to;
        if (_vkMap.Count == 0 || !ViParse(key, out k) || !_vkMap.TryGetValue(k, out to)) return key;
        return ViLabel(to);
    }

    public static string ViBtn2(string pad, string key) => H.Btn(pad, Relabel(key));
    public static string ViBtn3(string padA, string padB, string key) => H.Btn(padA, padB, Relabel(key));

    // ---- the rings ----

    // everything off while a ring is up: the camera can't turn, Escape can't pause; the sticks are still read (disabled)
    public static void ViRingLock()
    {
        Function.Call(Hash.DISABLE_ALL_CONTROL_ACTIONS, 0);
    }

    public static void ViCore__ViSlimRing(H hud) { }
    public static void GTA6Hud__ViSlimRing(H hud)
    {
        ViRingLock();
        ViCore__ViSlimRing(hud);
    }

    public static void ViCore__ViCloneRing(H hud, int now) { }
    public static void GTA6Hud__ViCloneRing(H hud, int now)
    {
        ViRingLock();
        ViCore__ViCloneRing(hud, now);
    }

    // both rings' back-out: pad B as before; keyboard the ring's Cancel key or Escape
    public static bool GTA6Hud__ViSlimBackOut(H hud)
    {
        ViKeysCfg();
        Keys no = H._kcCar != null ? _vkKcNo : _vkSjNo;
        if (hud.InteractionPressed(GTA.Control.FrontendCancel, no)) return true;
        if (H.UsingPad()) return Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, 202);
        if (!Game.IsKeyPressed(Keys.Escape)) return false;
        _vkEscHeld = true;   // (the ring closes this frame; the same Escape press mustn't open the pause menu next frame)
        return true;
    }

    public static bool _vkEscHeld;

    // every tick (SlimJimAnim): while the Escape that cancelled a ring is still down, the pause controls stay off
    public static void ViCore__ViSlimTick(H hud, Ped player) { }
    public static void GTA6Hud__ViSlimTick(H hud, Ped player)
    {
        if (_vkEscHeld)
        {
            if (Game.IsKeyPressed(Keys.Escape))
            {
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 199, true);
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 200, true);
                Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 202, true);
            }
            else _vkEscHeld = false;
        }
        ViCore__ViSlimTick(hud, player);
    }

    // the slim jim meter (0..180 degrees; 0 = right): as before, plus TurnLeft / TurnRight held, Confirm or left mouse
    // held working the spot without having to keep moving, MouseTurns
    public static int GTA6Hud__ViSlimStep()
    {
        H._viRecFixDone = true;
        float dt = Math.Min(Game.LastFrameTime, 0.1f);
        if (!H._vmCfgRead)
        {
            H._vmSpotDeg = 30f;
            H._vmSeconds = 3f;
        }
        ViRingLock();
        ViKeysCfg();
        bool pad = H.UsingPad();
        bool moved = false;
        bool held = false;
        if (pad)
        {
            float x = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 220);
            float y = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 221);
            if (x * x + y * y > 0.12f)
            {
                float a = (float)(Math.Atan2(y, x) * 180.0 / Math.PI);
                if (a < 0f) a = x < 0f ? 180f : 0f;
                H._vmTheta = Math.Max(0f, Math.Min(180f, a));
                moved = Math.Abs(H._vmTheta - H._rfLast) > 0.6f;
            }
            H._rfLast = H._vmTheta;
        }
        else
        {
            float before = H._vmTheta;
            float t = H._vmTheta;
            if (_vkSjMouse) t -= Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 1) * 90f;
            if (Game.IsKeyPressed(_vkSjL)) t += 100f * dt;
            if (Game.IsKeyPressed(_vkSjR)) t -= 100f * dt;
            H._vmTheta = Math.Max(0f, Math.Min(180f, t));
            moved = Math.Abs(H._vmTheta - before) > 0.0005f;
            held = Game.IsKeyPressed(_vkSjOk) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 24);
            H._rfLast = H._vmTheta;
        }
        H._rfIdle = moved ? 0f : H._rfIdle + dt;
        bool working = H._rfIdle < 0.12f || held;
        float half = H._vmSpotDeg * 0.5f;
        float off = Math.Abs(H._vmTheta - H._vmSpot);
        H._rfOn = off <= half;
        H._vmGood = H._rfOn ? 1f : 0f;
        if (H._rfOn)
        {
            if (working) H._vmProg = Math.Min(1f, H._vmProg + dt / 0.35f);
            H._rfSliver = 0f;
            if (pad) Function.Call(Hash.SET_CONTROL_SHAKE, 0, 40, 60);
        }
        else
        {
            H._vmProg = Math.Max(0f, H._vmProg - dt / 0.3f);
            float near = Math.Max(0f, Math.Min(1f, 1f - (off - half) / (half * 2.5f)));
            if (working) H._rfSliver = Math.Min(0.1f * (0.4f + 0.6f * near), H._rfSliver + dt * 0.8f);
            else H._rfSliver = Math.Max(0f, H._rfSliver - dt * 0.1f / 0.15f);
        }
        H._sjDir = -1;
        H._sjPct = H._vmProg * 100f;
        if (H._vmProg >= 1f) return 1;
        if (H._vmAlarm && working && !H._rfOn)
        {
            H._vmOff += dt;
            if (H._vmOff > 10f) return 2;
        }
        return 0;
    }

    // the key cloner ring (0..360 degrees, clockwise): as before, plus the keys; Confirm, left mouse or a turn key held
    // counts as holding on the spot (the pad's held stick did; the mouse had to keep moving)
    public static bool GTA6Hud__RfCloneStep(int now)
    {
        float dt = Math.Min(Game.LastFrameTime, 0.1f);
        ViRingLock();
        ViKeysCfg();
        bool pad = H.UsingPad();
        bool moved = false;
        H._kfHeld = false;
        if (pad)
        {
            float x = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 220);
            float y = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 221);
            if (x * x + y * y > 0.12f)
            {
                H._kfHeld = true;
                H._kfDeg = H.RfWrap((float)(Math.Atan2(x, -y) * 180.0 / Math.PI));
                moved = Math.Abs(H.SdDiff(H._kfDeg, H._kfLast)) > 0.6f;
            }
        }
        else
        {
            float d = 0f;
            if (_vkKcMouse) d += Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, 1) * 180f;
            bool l = Game.IsKeyPressed(_vkKcL), r = Game.IsKeyPressed(_vkKcR);
            if (l) d -= 150f * dt;
            if (r) d += 150f * dt;
            H._kfDeg = H.RfWrap(H._kfDeg + d);
            moved = Math.Abs(d) > 0.0005f;
            H._kfHeld = l || r || Game.IsKeyPressed(_vkKcOk) || Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, 24);
        }
        H._kfLast = H._kfDeg;
        H._kfIdle = moved ? 0f : H._kfIdle + dt;
        H._kfOn = Math.Abs(H.SdDiff(H._kfDeg, H._kfSpot)) <= 20f;
        if (!H._kfOn && now >= H._kfMoveAt)
        {
            float spot = H._kfSpot;
            for (int i = 0; i < 20; i++)
            {
                spot = (float)H._kcRng.NextDouble() * 360f;
                if (Math.Abs(H.SdDiff(spot, H._kfDeg)) >= 90f && Math.Abs(H.SdDiff(spot, H._kfSpot)) >= 60f) break;
            }
            H._kfSpot = spot;
            H._kfMoveAt = now + 2500 + H._kcRng.Next(1000);
            H._kfDrain = H._kfProg > 0f;
        }
        if (H._kfDrain)
        {
            H._kfProg = Math.Max(0f, H._kfProg - dt / 0.25f);
            if (H._kfProg <= 0f) H._kfDrain = false;
            return false;
        }
        if (H._kfOn)
        {
            if (H._kfIdle < 0.12f || H._kfHeld) H._kfProg = Math.Min(1f, H._kfProg + dt * (2f / 3f));
            H._kfMoveAt = Math.Max(H._kfMoveAt, now + 600);
            if (pad) Function.Call(Hash.SET_CONTROL_SHAKE, 0, 40, 60);
        }
        else if (H._kfIdle < 0.12f)
        {
            H._kfProg = Math.Min(1f, H._kfProg + dt * 0.11f);
        }
        return H._kfProg >= 1f;
    }
}
