// Stub of GTA6Hud's main class: only what the bound-key glyphs need, with the real DLL's names and signatures.
// The patcher adds ViBoundKey (and its cache fields) to the real GTA6Hud.dll, and at the five prompts whose action is
// one of GTA's own controls on a keyboard it wraps the printed key: "F" becomes ViBoundKey(23, "F").
using System;
using System.IO;
using GTA;
using GTA.Native;

namespace GTA6Hud
{
    public class GTA6Hud : Script
    {
        // ---- existing in GTA6Hud.dll ----
        private string _hudDir;

        // ---- NEW ----
        private string[] _vbkKey;   // per control: the key last found, and when
        private int[] _vbkAt;

        // The key a GTA control is on for the player now, as the name of its picture in Hud\Keys (key_vi_<name>.png):
        // what GTA's own help text would show. `fallback` (the key it's on by default) when GTA names none, or names one
        // there's no picture for. Asked again each second, so a change in the game's settings shows straight away.
        private string ViBoundKey(int control, string fallback)
        {
            if (control < 0 || control >= 360) return fallback;
            if (_vbkKey == null)
            {
                _vbkKey = new string[360];
                _vbkAt = new int[360];
            }
            int now = Environment.TickCount;
            if (_vbkKey[control] != null && now - _vbkAt[control] < 1000) return _vbkKey[control];
            string key = fallback;
            try
            {
                string name = KeyName(Function.Call<string>(Hash.GET_CONTROL_INSTRUCTIONAL_BUTTONS_STRING, 0, control, true));
                if (name != null && _hudDir != null && File.Exists(Path.Combine(_hudDir, "Keys", "key_vi_" + name + ".png"))) key = name;
            }
            catch
            {
            }
            _vbkKey[control] = key;
            _vbkAt[control] = now;
            return key;
        }

        // GTA's "t_E" (a key by its letter) or "b_1003" (a key by number), as client_glyphs.lua / ViExtras' Glyphs read
        // them, to a Hud\Keys name. Null for a pad button or a key there's no name for.
        private static string KeyName(string raw)
        {
            if (raw == null || raw.Length < 3) return null;
            int pct = raw.IndexOf('%');
            if (pct > 0) raw = raw.Substring(0, pct);
            string kind = raw.Substring(0, 2), body = raw.Substring(2);
            if (kind == "t_" || kind == "T_")
            {
                if (body.Length == 1)
                {
                    char c = char.ToUpperInvariant(body[0]);
                    if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) return c.ToString();
                    switch (c)
                    {
                        case '`': return "GRAVE";
                        case '-': return "MINUS";
                        case '=': return "EQUALS";
                        case '[': return "LBRACKET";
                        case ']': return "RBRACKET";
                        case '\\': return "BACKSLASH";
                        case ';': return "SEMICOLON";
                        case '\'': return "QUOTE";
                        case ',': return "COMMA";
                        case '.': return "PERIOD";
                        case '/': return "SLASH";
                    }
                }
                return null;
            }
            if (kind != "b_") return null;
            int n;
            if (!int.TryParse(body, out n)) return null;
            if (n >= 170 && n <= 181) return "F" + (n - 169);
            if (n >= 136 && n <= 145) return "NUM" + (n - 136);
            if (n >= 103 && n <= 107) return "MOUSE" + (n - 99);
            switch (n)
            {
                case 0: case 194: return "UP";
                case 1: case 195: return "DOWN";
                case 2: case 196: return "LEFT";
                case 3: case 197: return "RIGHT";
                case 100: return "LMB";
                case 101: return "RMB";
                case 102: return "MMB";
                case 115: case 116: return "WHEEL";
                case 130: return "NUMMINUS";
                case 131: return "NUMPLUS";
                case 198: case 210: return "DEL";
                case 199: return "ESC";
                case 200: case 211: return "INS";
                case 201: case 212: return "END";
                case 1000: case 1001: return "SHIFT";
                case 1002: return "TAB";
                case 1003: return "ENTER";
                case 1004: return "BKSP";
                case 1008: case 1055: return "HOME";
                case 1009: case 1056: return "PGUP";
                case 1010: return "PGDN";
                case 1012: return "CAPS";
                case 1013: case 1014: return "CTRL";
                case 1015: case 1016: return "ALT";
                case 2000: return "SPACE";
            }
            return null;
        }
    }
}
