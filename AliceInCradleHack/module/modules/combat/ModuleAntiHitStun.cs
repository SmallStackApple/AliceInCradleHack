using AliceInCradleHack.config;
using AliceInCradleHack.config.group;
using HarmonyLib;
using nel;
using System;
using System.Reflection;
using GameNelM2DBase = AliceInCradleHack.utils.game.NelM2DBase;

namespace AliceInCradleHack.module.modules.combat
{
    public enum AntiHitStunTriggerFilter
    {
        Always,
        OnGround,
        InAir
    }

    /// <summary>
    /// Prevents non-lethal hit-stun state transitions or accelerates the native
    /// damage-state timer while leaving damage, effects, knockback, and death intact.
    /// </summary>
    public class ModuleAntiHitStun : Module
    {
        private abstract class AntiHitStunMode : Mode
        {
            protected AntiHitStunMode(string name, string description) : base(name, description) { }
        }

        private sealed class CancelMode : AntiHitStunMode
        {
            public CancelMode() : base("Cancel", "Prevent non-lethal hit-stun state transitions.") { }
        }

        private sealed class ReduceMode : AntiHitStunMode
        {
            public readonly RangedValue<float> DurationMultiplier;

            public ReduceMode() : base("Reduce", "Shorten hit stun by accelerating the native damage-state timer.")
            {
                DurationMultiplier = Float(
                    "DurationMultiplier",
                    0.5f,
                    0.1f,
                    1f,
                    "x",
                    "Fraction of the native hit-stun duration. Lower values recover faster.");
            }
        }

        public ModuleAntiHitStun() : base("AntiHitStun", "Prevent or shorten non-lethal hit stun while preserving damage and death.", "Combat")
        {
            _modes = new ModeValueGroup<AntiHitStunMode>("Mode", _cancel, _reduce)
            {
                Description = "Hit-stun handling mode."
            };
        }

        public readonly RangedValue<float> Chance = new(100f, 0f, 100f, "%", "Chance to affect each hit-stun sequence.");
        public readonly EnumChoiceValue<AntiHitStunTriggerFilter> Filter = new(AntiHitStunTriggerFilter.Always, "Only affect hit stun in the selected movement state.");
        public readonly Value<bool> OnlyMove = new(false, "Only affect hit stun while horizontal movement input is held.");

        private readonly Harmony _harmony = new("aliceincradlehack.modules.combat.antihitstun");
        private readonly Random _random = new();

        private readonly CancelMode _cancel = new();
        private readonly ReduceMode _reduce = new();
        private readonly ModeValueGroup<AntiHitStunMode> _modes;

        private static readonly MethodInfo ChangeStateMethod = AccessTools.Method(
            typeof(PR),
            "changeState",
            new[] { AccessTools.Inner(typeof(PR), "STATE"), AccessTools.Inner(typeof(PR), "STATE") }
        );

        private static readonly MethodInfo RunDamagingMethod = AccessTools.Method(typeof(M2PrADmg), "runDamaging");

        private static ModuleAntiHitStun _instance;
        private bool _applyCurrentHit;

        public override void Enable()
        {
            _instance = this;
            _applyCurrentHit = false;

            if (ChangeStateMethod != null)
            {
                _harmony.Patch(
                    ChangeStateMethod,
                    prefix: new HarmonyMethod(typeof(ModuleAntiHitStun), nameof(ChangeStatePrefix))
                );
            }
            if (RunDamagingMethod != null)
            {
                _harmony.Patch(
                    RunDamagingMethod,
                    postfix: new HarmonyMethod(typeof(ModuleAntiHitStun), nameof(RunDamagingPostfix))
                );
            }
        }

        public override void Disable()
        {
            _applyCurrentHit = false;
            _instance = null;
            _harmony.UnpatchAll(_harmony.Id);
        }

        private static bool ChangeStatePrefix(PR __instance, PR.STATE _state)
        {
            var module = _instance;
            if (module == null) return true;

            if (!IsPlayer(__instance)) return true;
            if (!__instance.is_alive)
            {
                module._applyCurrentHit = false;
                return true;
            }

            bool enteringHitStun = IsHitStunState(_state);
            bool currentlyInHitStun = IsHitStunState(__instance.get_current_state());

            if (enteringHitStun)
            {
                if (!currentlyInHitStun)
                    module._applyCurrentHit = module.ShouldApply(__instance);

                return !ReferenceEquals(module._modes.ActiveMode, module._cancel) || !module._applyCurrentHit;
            }

            if (currentlyInHitStun) module._applyCurrentHit = false;
            return true;
        }

        private static void RunDamagingPostfix(M2PrADmg __instance, ref float t_state)
        {
            var module = _instance;
            if (module == null || !module._applyCurrentHit || !ReferenceEquals(module._modes.ActiveMode, module._reduce)) return;

            PR pr = __instance?.Pr;
            if (!IsPlayer(pr) || !pr.is_alive || !IsHitStunState(pr.get_current_state())) return;

            float duration = module._reduce.DurationMultiplier.Get();
            if (duration >= 1f || pr.TS <= 0f) return;

            // PR.runPre adds TS after runDamaging. Adding the complementary amount here
            // produces the requested total time scale while preserving native transitions.
            t_state += pr.TS * (1f / duration - 1f);
        }

        private bool ShouldApply(PR pr)
        {
            if (OnlyMove.Get() && !pr.isRO(0, false) && !pr.isLO(0, false)) return false;

            switch (Filter.Get())
            {
                case AntiHitStunTriggerFilter.OnGround:
                    if (!pr.hasFoot()) return false;
                    break;
                case AntiHitStunTriggerFilter.InAir:
                    if (pr.hasFoot()) return false;
                    break;
            }

            float chance = Chance.Get();
            return chance >= 100f || chance > 0f && _random.NextDouble() * 100.0 < chance;
        }

        private static bool IsPlayer(PR pr) => pr != null && ReferenceEquals(pr, GameNelM2DBase.PlayerNoel);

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
