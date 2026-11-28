using AliceInCradleHack.events;
using AliceInCradleHack.utils.client;
using m2d;
using System;
using static AliceInCradleHack.events.DamageEvents;
using GameNelM2DBase = AliceInCradleHack.utils.game.NelM2DBase;

namespace AliceInCradleHack.utils.combat
{
    /// <summary>
    /// Publishes the latest combat target from target trackers and actual player hits.
    /// This is a client service, not a toggleable module.
    /// </summary>
    public sealed class CombatManager : IClientComponent
    {
        private static readonly Lazy<CombatManager> _lazyInstance = new(() => new CombatManager());
        public static CombatManager Instance => _lazyInstance.Value;

        private bool _initialized;

        private CombatManager() { }

        public static M2Mover CurrentTarget { get; private set; }

        public static event EventHandler<TargetChangedEventArgs> TargetChanged;

        public void Initialize()
        {
            if (_initialized) return;
            HpDamage.EventPostGetDamage += OnPostDamage;
            _initialized = true;
        }

        public void Dispose()
        {
            if (!_initialized) return;
            HpDamage.EventPostGetDamage -= OnPostDamage;
            _initialized = false;
            ReportTarget(null);
        }

        public static void ReportTarget(M2Mover target)
        {
            if (ReferenceEquals(target, GameNelM2DBase.PlayerNoel)) return;
            if (ReferenceEquals(CurrentTarget, target)) return;

            CurrentTarget = target;
            EventHandler<TargetChangedEventArgs> handlers = TargetChanged;
            if (handlers == null) return;

            var args = new TargetChangedEventArgs(target);
            foreach (EventHandler<TargetChangedEventArgs> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(null, args);
                }
                catch (Exception ex)
                {
                    Log.Error("CombatManager TargetChanged handler exception", ex);
                }
            }
        }

        private static void OnPostDamage(object sender, HpDamage.PostDamageEventArgs eventArgs)
        {
            if (!ReferenceEquals(eventArgs.AttackInfo?.AttackFrom, GameNelM2DBase.PlayerNoel)) return;
            if (sender is M2Mover target) ReportTarget(target);
        }
    }
}
