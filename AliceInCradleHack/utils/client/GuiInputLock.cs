using System;
using System.Collections.Generic;
using UnityEngine;

namespace AliceInCradleHack.utils.client
{
    /// <summary>
    /// Shared cursor management and game mouse-input blocking for interactive overlay
    /// GUIs (ClickGUI, HUD designer, ...). Each consumer acquires a lock under its own
    /// key; while at least one lock is held, game mouse queries are suppressed by
    /// <see cref="patch.patches.PatchXxIN"/> and the cursor stays visible.
    /// </summary>
    public static class GuiInputLock
    {
        private sealed class LockState
        {
            public bool CursorFlagAdded;
            public bool ForcedOsCursor;
            public bool PrevCursorVisible = true;
            public CursorLockMode PrevLockState = CursorLockMode.None;
            public bool LockStateSaved;
        }

        private static readonly Dictionary<string, LockState> _locks = new();

        /// <summary>True while any overlay GUI holds a lock; game mouse input must be blocked.</summary>
        public static bool IsBlocked => _locks.Count > 0;

        /// <summary>
        /// Acquires the lock for <paramref name="key"/> and shows a cursor, preferring the
        /// game's own cursor (refcounted flagger) over the OS cursor. Idempotent per key.
        /// </summary>
        public static void Acquire(string key)
        {
            if (_locks.ContainsKey(key)) return;
            var state = new LockState();
            _locks[key] = state;
            try
            {
                state.PrevLockState = Cursor.lockState;
                state.LockStateSaved = true;
                Cursor.lockState = CursorLockMode.None;
                if (XX.CURS.Active != null)
                {
                    XX.CURS.Active.Add(key);
                    state.CursorFlagAdded = true;
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"Failed to activate game cursor for '{key}', falling back to OS cursor: {ex.Message}");
                ForceOsCursor(key, state);
            }
        }

        /// <summary>
        /// Call every rendered frame while the lock is held: the game cursor flag can take
        /// a frame to apply or drop mid-session, so fall back to (or restore from) the OS cursor.
        /// </summary>
        public static void Maintain(string key)
        {
            if (!_locks.TryGetValue(key, out var state)) return;
            bool gameCursorActive = false;
            if (state.CursorFlagAdded)
            {
                try { gameCursorActive = XX.CURS.isActive(); } catch { }
            }
            if (!gameCursorActive)
            {
                ForceOsCursor(key, state);
            }
            else if (state.ForcedOsCursor)
            {
                try { Cursor.visible = state.PrevCursorVisible; } catch { }
                state.ForcedOsCursor = false;
            }
        }

        /// <summary>Releases the lock and restores the previous cursor state.</summary>
        public static void Release(string key)
        {
            if (!_locks.TryGetValue(key, out var state)) return;
            _locks.Remove(key);
            if (state.CursorFlagAdded)
            {
                try { XX.CURS.Active?.Rem(key); } catch { }
                state.CursorFlagAdded = false;
            }
            if (state.ForcedOsCursor)
            {
                try { Cursor.visible = state.PrevCursorVisible; } catch { }
                state.ForcedOsCursor = false;
            }
            if (state.LockStateSaved)
            {
                try { Cursor.lockState = state.PrevLockState; } catch { }
                state.LockStateSaved = false;
            }
        }

        private static void ForceOsCursor(string key, LockState state)
        {
            if (state.ForcedOsCursor) return;
            try
            {
                state.PrevCursorVisible = Cursor.visible;
                Cursor.visible = true;
                state.ForcedOsCursor = true;
            }
            catch { }
        }
    }
}
