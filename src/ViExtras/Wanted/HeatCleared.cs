using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using GTA;

namespace ViExtras
{

    public sealed class HeatCleared : Script
    {
        private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private const int CheckMs = 250, LifeMs = 3000;
        // GTA6Hud's DrawInventoryNotices, canvas pixels: the text's right edge 38 px in, lines 410 + 40 i, 34 high
        private const float NoteRight = 38f, NoteTop = 410f, NotePitch = 40f, NoteH = 34f;
        private const float Badge = 28f, BadgeGap = 6f, TellDisc = 24.95f;

        private readonly bool _on;
        private object _hud;
        private bool _looked, _broken;
        private MethodInfo _notice;
        private FieldInfo _lines, _lineText, _lineAt;
        private long _nextCheck;
        private bool _wasActive;
        private readonly HashSet<string> _prev = new HashSet<string>();
        private readonly List<Note> _notes = new List<Note>();

        private sealed class Note
        {
            public string Text, Tell;
            public int At;
        }

        public HeatCleared()
        {
            Paths.Init(this);
            _on = Config.Get("WantedStars", "ClearedNotes", true);
            Tick += OnTick;
        }

        private bool Look()
        {
            if (_hud != null) return true;
            if (_looked) return false;
            object hud = HudBridge.Gta6Hud();
            if (hud == null) return false;
            _looked = true;
            Type t = hud.GetType();
            _notice = t.GetMethod("InventoryNotice", Own, null, new[] { typeof(string) }, null);
            _lines = t.GetField("_invLines", Own);
            if (_notice == null || _lines == null)
            {
                Log.Write("HeatCleared", "GTA6Hud's notices could not be found");
                return false;
            }
            _hud = hud;
            return true;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!_on || _broken || !GameReady.Now) return;
            try
            {
                long now = RealTime.Ms;
                if (now >= _nextCheck)
                {
                    _nextCheck = now + CheckMs;
                    Check();
                }
                DrawBadges();
            }
            catch (Exception ex)
            {
                _broken = true;
                Log.Write("HeatCleared", "off: " + ex.Message);
            }
        }

        // the face (person / people: the same face), the outfit and the car, as GTA VI names them
        private static string Key(string tell)
        {
            switch (tell)
            {
                case "person":
                case "people": return "face";
                case "hanger": return "outfit";
                case "vehicle": return "vehicle";
                default: return null;
            }
        }

        private static string Words(string key)
        {
            switch (key)
            {
                case "face": return "Appearance heat cleared";
                case "outfit": return "Outfit heat cleared";
                default: return "Vehicle heat cleared";
            }
        }

        private static string Art_(string key)
        {
            switch (key)
            {
                case "face": return "person";
                case "outfit": return "hanger";
                default: return "vehicle";
            }
        }

        private void Check()
        {
            bool active = Game.Player.WantedLevel > 0 || WantedStars.State == "heat";
            var now = new HashSet<string>();
            foreach (string t in WantedTells.Now)
            {
                string k = Key(t);
                if (k != null) now.Add(k);
            }
            if (active && _wasActive && Look())
            {
                foreach (string k in _prev)
                {
                    if (now.Contains(k)) continue;
                    string text = Words(k);
                    _notice.Invoke(_hud, new object[] { text });
                    _notes.Add(new Note { Text = text, Tell = Art_(k), At = Game.GameTime });
                }
            }
            _prev.Clear();
            if (active) foreach (string k in now) _prev.Add(k);
            _wasActive = active;
        }

        // each of our notes still on GTA6Hud's list gets its icon just right of its line, fading with it
        private void DrawBadges()
        {
            if (_notes.Count == 0 || _hud == null) return;
            int game = Game.GameTime;
            _notes.RemoveAll(n => game - n.At >= LifeMs || game < n.At);
            if (_notes.Count == 0) return;
            if (HudBridge.Paused || ScreenCover.Covered || HudBridge.Busy || HudBridge.HudMenuOpen) return;
            IList lines = _lines.GetValue(_hud) as IList;
            if (lines == null) return;
            for (int i = 0; i < lines.Count; i++)
            {
                object line = lines[i];
                if (line == null) continue;
                if (_lineText == null)
                {
                    _lineText = line.GetType().GetField("Text", Own);
                    _lineAt = line.GetType().GetField("At", Own);
                    if (_lineText == null || _lineAt == null) { _broken = true; return; }
                }
                string text = _lineText.GetValue(line) as string;
                int at = (int)_lineAt.GetValue(line);
                Note note = null;
                foreach (Note n in _notes) if (n.Text == text && Math.Abs(n.At - at) <= 2) { note = n; break; }
                if (note == null) continue;
                int age = game - at;
                float fade = Math.Min(1f, age / 180f) * Math.Min(1f, (LifeMs - age) / 450f);
                if (fade <= 0.01f) continue;
                Art.Entry disc = Art.Get("wanted_tell_" + note.Tell);
                if (disc == null) continue;
                float x = Canvas.W - NoteRight + BadgeGap;
                float y = NoteTop + i * NotePitch + (NoteH - Badge) * 0.5f;
                Art.Draw(disc, x, y, Color.FromArgb((int)(255 * fade), 255, 255, 255), Badge / TellDisc);
            }
        }
    }
}
