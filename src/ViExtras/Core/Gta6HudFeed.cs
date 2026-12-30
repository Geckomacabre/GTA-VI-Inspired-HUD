using System;
using System.Collections.Generic;
using System.Reflection;
using GTA;

namespace ViExtras
{
    /// <summary>
    /// GTA6Hud's notifications ("Not enough money.", "Lose the cops first.", "Registered. It is
    /// yours now." ...) on a Script Hook V .NET without the call GTA6Hud posts them with:
    /// Notification.PostTicker(string, bool, bool) returning FeedPost. Enhanced doesn't have it,
    /// and neither does Legacy's 3.9.0, so the method that posts them can't run there: none ever
    /// showed, and GTA6Hud logged the error every 10 s.
    ///
    /// Where that call is missing, GTA6Hud's "Notifications" system is kept paused (the pause it
    /// gives itself for 10 s after an error, made to last) and its queue is posted here through the
    /// game's feed natives, the way PostTicker posts it (Feed.Post). Where it's there and GTA6Hud
    /// posts them itself, this does nothing.
    /// </summary>
    public sealed class Gta6HudFeed : Script
    {
        private const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Stat = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const string SystemName = "Notifications";   // GTA6Hud's Safely(..., "Notifications")

        private bool _looked;
        private FieldInfo _paused;        // GTA6Hud._systemPaused: Dictionary<string, int>, game time to resume at
        private Queue<string> _pending;   // GTA6Hud._pending (static), filled by GTA6Hud.Notify
        private object _lock;             // GTA6Hud._pendingLock (static)
        private MethodInfo _viTr;         // GTA6Hud.ViTr(string): its translation, as it posts them
        private MethodInfo _sfx;          // GTA6Hud.WavSfx.Play(string): its notification sound
        private FieldInfo _sfxOn;         // GTA6Hud.Ref.SfxOnNotification (GTA6Hud.ini [Sfx] NotificationSound)

        public Gta6HudFeed()
        {
            Paths.Init(this);
            // GTA6Hud posts them itself where it can; with the feed cards' senders on (Hud\Data\senders.txt, [Notes]
            // Senders) they always come through here, so they get one too
            if (HasPostTicker() && !Config.Get("Notes", "Senders", true)) return;
            Tick += OnTick;
        }

        private static bool HasPostTicker()
        {
            try
            {
                MethodInfo m = typeof(GTA.UI.Notification).GetMethod("PostTicker", BindingFlags.Public | BindingFlags.Static, null,
                    new[] { typeof(string), typeof(bool), typeof(bool) }, null);
                return m != null && m.ReturnType.FullName == "GTA.UI.FeedPost";
            }
            catch { return true; }
        }

        private bool Look(object hud)
        {
            if (_looked) return _pending != null;
            _looked = true;
            Type t = hud.GetType();
            _paused = t.GetField("_systemPaused", Own);
            _pending = t.GetField("_pending", Stat)?.GetValue(null) as Queue<string>;
            _lock = t.GetField("_pendingLock", Stat)?.GetValue(null);
            _viTr = t.GetMethod("ViTr", Stat, null, new[] { typeof(string) }, null);
            _sfx = t.Assembly.GetType("GTA6Hud.WavSfx")?.GetMethod("Play", Stat, null, new[] { typeof(string) }, null);
            _sfxOn = t.Assembly.GetType("GTA6Hud.Ref")?.GetField("SfxOnNotification", Stat);
            if (_paused == null || _pending == null || _lock == null)
            {
                Log.Write("Feed", "GTA6Hud's notification queue was not found; its notifications stay off: this Script Hook V .NET has no Notification.PostTicker(string, bool, bool)");
                _pending = null;
                return false;
            }
            Log.Write("Feed", "GTA6Hud's notifications go through the game's feed here: this Script Hook V .NET has no Notification.PostTicker(string, bool, bool)");
            return true;
        }

        private void OnTick(object sender, EventArgs e)
        {
            object hud = HudBridge.Gta6Hud();
            if (hud == null || !Look(hud)) return;
            try
            {
                // its own pause after an error, kept up: it never tries the missing call, so nothing to log
                if (_paused.GetValue(hud) is Dictionary<string, int> paused) paused[SystemName] = int.MaxValue;
                if (!GameReady.Now) return;   // they wait in the queue until the game is back
                List<string> batch = null;
                lock (_lock)
                {
                    while (_pending.Count > 0)
                    {
                        string text = _pending.Dequeue();
                        if (!string.IsNullOrEmpty(text)) (batch ?? (batch = new List<string>())).Add(text);
                    }
                }
                if (batch == null) return;
                // as GTA6Hud posts them: its own translation, and its sound once for the lot
                int posted = 0;
                foreach (string text in batch)
                {
                    string shown = null;
                    try { shown = _viTr?.Invoke(null, new object[] { text }) as string; } catch { _viTr = null; }
                    if (Feed.Post(text, string.IsNullOrEmpty(shown) ? null : shown)) posted++;
                }
                if (posted > 0 && _sfx != null && _sfxOn?.GetValue(null) is bool on && on)
                {
                    try { _sfx.Invoke(null, new object[] { "SFX_UI.wav" }); } catch { _sfx = null; }
                }
            }
            catch (Exception ex)
            {
                Log.Write("Feed", "GTA6Hud's notifications: " + ex.Message);
                _pending = null;   // stops here; GTA6Hud's own pause runs out and it goes back to its 10 s errors
            }
        }
    }
}
