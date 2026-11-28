using AliceInCradleHack.utils.client;
using m2d;
using nel;
using System;

namespace AliceInCradleHack.utils.combat
{
    /// <summary>
    /// Holds a module's current target and notifies listeners when it changes.
    /// </summary>
    public class TargetTracker
    {
        public M2Mover CurrentTarget { get; private set; }

        public event EventHandler<TargetChangedEventArgs> TargetChanged;

        /// <summary>
        /// Explicitly assigns a valid mover as the current target. A later automatic
        /// update may replace it according to the owning module's selection rules.
        /// </summary>
        public bool AddTarget(M2Mover target)
        {
            if (!TargetSelector.IsValidTarget(target)) return false;
            SetTarget(target);
            return true;
        }

        public M2Mover Update(PR pr, float scanRange, TargetPriority priority,
            Func<M2Mover, bool> targetFilter = null)
        {
            M2Mover selected = TargetSelector.SelectTarget(pr, scanRange, priority, targetFilter);
            SetTarget(selected);
            return selected;
        }

        public void ClearTarget()
        {
            SetTarget(null);
        }

        private void SetTarget(M2Mover target)
        {
            if (ReferenceEquals(CurrentTarget, target)) return;
            CurrentTarget = target;

            EventHandler<TargetChangedEventArgs> handlers = TargetChanged;
            if (handlers == null) return;

            var args = new TargetChangedEventArgs(target);
            foreach (EventHandler<TargetChangedEventArgs> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(this, args);
                }
                catch (Exception ex)
                {
                    Log.Error("TargetTracker TargetChanged handler exception", ex);
                }
            }
        }
    }

    public sealed class TargetChangedEventArgs : EventArgs
    {
        public TargetChangedEventArgs(M2Mover target)
        {
            Target = target;
        }

        public M2Mover Target { get; }
    }
}
