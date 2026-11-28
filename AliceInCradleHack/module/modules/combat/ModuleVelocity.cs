using AliceInCradleHack.events;
using HarmonyLib;
using m2d;
using nel;
using System.Reflection;

namespace AliceInCradleHack.module.modules.combat
{
    public class ModuleVelocity : Module
    {
        public ModuleVelocity() : base("Velocity", "Remove knockback.", "Combat")
        {
        }

        private const FOCTYPE KnockbackTypes = FOCTYPE.HIT | FOCTYPE.KNOCKBACK | FOCTYPE.DAMAGE;

        private readonly Harmony _harmony = new("aliceincradlehack.modules.combat.velocity");

        private static readonly MethodInfo AddFocMethod = AccessTools.Method(typeof(M2Phys), "addFoc");
        private static readonly MethodInfo AddFocXyMethod = AccessTools.Method(typeof(M2Phys), "addFocXy");

        private static ModuleVelocity _instance;

        public override void Enable()
        {
            _instance = this;
            DamageEvents.Knockback.EventPreKnockback += OnPreKnockback;

            if (AddFocMethod != null)
            {
                _harmony.Patch(
                    AddFocMethod,
                    prefix: new HarmonyMethod(typeof(ModuleVelocity), nameof(AddFocPrefix))
                );
            }
            if (AddFocXyMethod != null)
            {
                _harmony.Patch(
                    AddFocXyMethod,
                    prefix: new HarmonyMethod(typeof(ModuleVelocity), nameof(AddFocPrefix))
                );
            }
        }

        public override void Disable()
        {
            DamageEvents.Knockback.EventPreKnockback -= OnPreKnockback;
            _instance = null;
            _harmony.UnpatchAll(_harmony.Id);
        }

        private static void OnPreKnockback(object sender, DamageEvents.Knockback.PreKnockbackEventArgs eventArgs)
        {
            eventArgs.Cancel = true;
        }

        private static bool AddFocPrefix(M2Phys __instance, FOCTYPE type, ref M2Phys __result)
        {
            if (_instance == null || __instance?.Mv is not PR) return true;
            if ((type & KnockbackTypes) == 0) return true;

            // Preserve the fluent API while skipping only hit/knockback velocity.
            __result = __instance;
            return false;
        }
    }
}
