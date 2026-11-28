using HarmonyLib;
using nel;
using System.Reflection;

namespace AliceInCradleHack.module.modules.combat
{
    /// <summary>
    /// Prevents non-lethal hit-stun state transitions while leaving damage, effects,
    /// knockback physics, and the native death flow intact.
    /// </summary>
    public class ModuleAntiHitStun : Module
    {
        public ModuleAntiHitStun() : base("AntiHitStun", "Prevent non-lethal hit stun while preserving damage and death.", "Combat")
        {
        }

        private readonly Harmony _harmony = new("aliceincradlehack.modules.combat.antihitstun");

        private static readonly MethodInfo ChangeStateMethod = AccessTools.Method(
            typeof(PR),
            "changeState",
            new[] { AccessTools.Inner(typeof(PR), "STATE"), AccessTools.Inner(typeof(PR), "STATE") }
        );

        private static ModuleAntiHitStun _instance;

        public override void Enable()
        {
            _instance = this;
            if (ChangeStateMethod == null) return;

            _harmony.Patch(
                ChangeStateMethod,
                prefix: new HarmonyMethod(typeof(ModuleAntiHitStun), nameof(ChangeStatePrefix))
            );
        }

        public override void Disable()
        {
            _instance = null;
            _harmony.UnpatchAll(_harmony.Id);
        }

        private static bool ChangeStatePrefix(PR __instance, PR.STATE _state)
        {
            if (_instance == null || !__instance.is_alive) return true;
            return !IsHitStunState(_state);
        }

        private static bool IsHitStunState(PR.STATE state)
        {
            switch (state)
            {
                case PR.STATE.DAMAGE:
                case PR.STATE.DAMAGE_L:
                case PR.STATE.DAMAGE_L_HITWALL:
                case PR.STATE.DAMAGE_L_DOWN_ABSORBAFTER:
                case PR.STATE.DAMAGE_L_LAND:
                case PR.STATE.DAMAGE_LT:
                case PR.STATE.DAMAGE_LT_KIRIMOMI:
                case PR.STATE.DAMAGE_LT_LAND:
                    return true;
                default:
                    return false;
            }
        }
    }
}
