using System;
using GTA;

namespace ViExtras
{
    /// <summary>
    /// Works out the saves folder once the world is up (Paths.SaveRoot), and when Documents can't be written this
    /// session says so once in the feed: the progress then stays in the game folder. Only when it was worked out here:
    /// with GTA6Hud's own (step 59) GTA6Hud says it. ViExtras only (ViCustoms and ViCrouch log it).
    /// </summary>
    public sealed class SavesNote : Script
    {
        private bool _done;

        public SavesNote()
        {
            Paths.Init(this);
            Interval = 1000;
            Tick += OnTick;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_done || !GameReady.Now) return;
            _done = true;
            if (Paths.SaveRoot == null && Paths.SaveRootFailed != null && Paths.SaveRootFrom == "ViExtras")
                Feed.Post("Saves stay in the game folder this session: Documents can't be written (" + Paths.SaveRootFailed + ")");
        }
    }
}
