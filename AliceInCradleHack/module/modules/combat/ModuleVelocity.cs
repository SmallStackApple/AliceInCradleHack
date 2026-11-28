using AliceInCradleHack.config;
using AliceInCradleHack.config.group;
using AliceInCradleHack.events;
using AliceInCradleHack.utils.client;
using HarmonyLib;
using m2d;
using nel;
using System;
using System.Collections;
using System.Reflection;
using GameNelM2DBase = AliceInCradleHack.utils.game.NelM2DBase;

namespace AliceInCradleHack.module.modules.combat
{
    public enum VelocityTriggerFilter
    {
        Always,
        OnGround,
        InAir
    }

    public class ModuleVelocity : Module
    {
        private abstract class VelocityMode : Mode
        {
            protected VelocityMode(string name, string description) : base(name, description) { }
        }

        private sealed class ModifyMode : VelocityMode
        {
            public readonly RangedValue<float> Horizontal;
            public readonly RangedValue<float> Vertical;
            public readonly RangedValue<float> Chance;
            public readonly EnumChoiceValue<VelocityTriggerFilter> Filter;
            public readonly Value<bool> OnlyMove;

            public ModifyMode() : base("Modify", "Scale incoming knockback on each axis.")
            {
                Horizontal = Float("Horizontal", 0f, -1f, 1f, "", "Horizontal knockback multiplier. Zero removes it.");
                Vertical = Float("Vertical", 0f, -1f, 1f, "", "Vertical knockback multiplier. Zero removes it.");
                Chance = Float("Chance", 100f, 0f, 100f, "%", "Chance to modify each knockback.");
                Filter = EnumChoice("Filter", VelocityTriggerFilter.Always, "Only modify knockback in the selected movement state.");
                OnlyMove = Boolean("OnlyMove", false, "Only modify knockback while horizontal movement input is held.");
            }
        }

        private sealed class ReversalMode : VelocityMode
        {
            public readonly RangedValue<int> Delay;
            public readonly RangedValue<float> Horizontal;
            public readonly RangedValue<float> Vertical;
            public readonly Value<bool> OnlyMoving;

            public ReversalMode() : base("Reversal", "Reverse and scale velocity after receiving knockback.")
            {
                Delay = Int("Delay", 2, 1, 5, "ticks", "Ticks to wait before reversing velocity.");
                Horizontal = Float("Horizontal", 0.5f, 0f, 1f, "", "Horizontal reversal multiplier.");
                Vertical = Float("Vertical", 0.5f, 0f, 1f, "", "Vertical reversal multiplier.");
                OnlyMoving = Boolean("OnlyMoving", false, "Only reverse knockback while horizontal movement input is held.");
            }
        }

        private sealed class StrafeMode : VelocityMode
        {
            public readonly RangedValue<int> Delay;
            public readonly RangedValue<float> Strength;
            public readonly Value<bool> UntilGround;

            public StrafeMode() : base("Strafe", "Redirect horizontal velocity using movement input after knockback.")
            {
                Delay = Int("Delay", 2, 0, 10, "ticks", "Ticks to wait before applying strafe velocity.");
                Strength = Float("Strength", 1f, 0.1f, 2f, "", "Horizontal speed multiplier.");
                UntilGround = Boolean("UntilGround", false, "Keep applying strafe velocity until landing.");
            }
        }

        private sealed class JumpResetMode : VelocityMode
        {
            public readonly RangedValue<float> Chance;
            public readonly RangedValue<int> Delay;

            public JumpResetMode() : base("JumpReset", "Use the native jump after receiving knockback.")
            {
                Chance = Float("Chance", 100f, 0f, 100f, "%", "Chance to schedule a jump reset.");
                Delay = Int("Delay", 2, 0, 20, "ticks", "Ticks to wait before attempting the jump.");
            }
        }

        private sealed class ReduceMode : VelocityMode
        {
            public readonly RangedValue<float> Reduce;

            public ReduceMode() : base("Reduce", "Continuously reduce horizontal speed while airborne during damage invulnerability.")
            {
                Reduce = Float("Reduce", 0.62f, 0f, 1f, "", "Horizontal speed retained each physics update.");
            }
        }

        private sealed class VelocityModeGroup : ModeValueGroup<VelocityMode>
        {
            private readonly Action _onModeChanged;

            public VelocityModeGroup(Action onModeChanged, string name, string description, params VelocityMode[] modes)
                : base(name, description)
            {
                _onModeChanged = onModeChanged;
                foreach (var mode in modes) AddMode(mode);
            }

            protected override void OnActiveModeChanged(VelocityMode mode) => _onModeChanged?.Invoke();
        }

        public ModuleVelocity() : base("Velocity", "Modify, reverse, redirect, reset, or reduce knockback.", "Combat")
        {
            _modes = new VelocityModeGroup(
                ResetPendingActions,
                "Mode",
                "Knockback handling mode.",
                _modify,
                _reversal,
                _strafe,
                _jumpReset,
                _reduce);
        }

        private const FOCTYPE KnockbackTypes = FOCTYPE.HIT | FOCTYPE.KNOCKBACK | FOCTYPE.DAMAGE;

        private readonly Harmony _harmony = new("aliceincradlehack.modules.combat.velocity");
        private readonly Random _random = new();

        private readonly ModifyMode _modify = new();
        private readonly ReversalMode _reversal = new();
        private readonly StrafeMode _strafe = new();
        private readonly JumpResetMode _jumpReset = new();
        private readonly ReduceMode _reduce = new();
        private readonly VelocityModeGroup _modes;

        private static readonly MethodInfo AddFocMethod = AccessTools.Method(typeof(M2Phys), "addFoc");
        private static readonly MethodInfo AddFocXyMethod = AccessTools.Method(typeof(M2Phys), "addFocXy");
        private static readonly MethodInfo RunPreMethod = AccessTools.Method(typeof(PR), "runPre");
        private static readonly MethodInfo CanJumpInitMethod = AccessTools.Method(typeof(M2MoverPr), "canJumpInit");
        private static readonly AccessTools.FieldRef<M2Mover, M2Phys> PhyAccessor = AccessTools.FieldRefAccess<M2Mover, M2Phys>("Phy");
        private static readonly FieldInfo AFocField = AccessTools.Field(typeof(M2Phys), "AFoc");
        private static readonly Type P2FocType = AccessTools.Inner(typeof(M2Phys), "P2Foc");
        private static readonly FieldInfo FocTypeField = AccessTools.Field(P2FocType, "foctype");
        private static readonly FieldInfo FocVelocityXField = AccessTools.Field(P2FocType, "velocity_x");
        private static readonly FieldInfo FocVelocityYField = AccessTools.Field(P2FocType, "velocity_y");
        private static readonly AccessTools.FieldRef<M2MoverPr, float> JumpPushingAccessor = AccessTools.FieldRefAccess<M2MoverPr, float>("jump_pushing");
        private static readonly AccessTools.FieldRef<M2MoverPr, M2MoverPr.PR_MNP> ManipAccessor = AccessTools.FieldRefAccess<M2MoverPr, M2MoverPr.PR_MNP>("manip");

        private static ModuleVelocity _instance;

        private VelocityMode _pendingMode;
        private int _pendingTicks;
        private bool _strafeActive;
        private int _addFocDepth;
        private bool _hasKnockbackDecision;
        private bool _knockbackDecision;

        public override void Enable()
        {
            _instance = this;
            ResetPendingActions();
            DamageEvents.Knockback.EventPreKnockback += OnPreKnockback;

            if (AddFocMethod != null)
            {
                _harmony.Patch(
                    AddFocMethod,
                    prefix: new HarmonyMethod(typeof(ModuleVelocity), nameof(AddFocPrefix)),
                    postfix: new HarmonyMethod(typeof(ModuleVelocity), nameof(AddFocPostfix))
                );
            }
            if (AddFocXyMethod != null)
            {
                _harmony.Patch(
                    AddFocXyMethod,
                    prefix: new HarmonyMethod(typeof(ModuleVelocity), nameof(AddFocXyPrefix))
                );
            }
            if (RunPreMethod != null)
            {
                _harmony.Patch(
                    RunPreMethod,
                    postfix: new HarmonyMethod(typeof(ModuleVelocity), nameof(RunPrePostfix))
                );
            }
        }

        public override void Disable()
        {
            DamageEvents.Knockback.EventPreKnockback -= OnPreKnockback;
            ResetPendingActions();
            _instance = null;
            _harmony.UnpatchAll(_harmony.Id);
        }

        private void OnPreKnockback(object sender, DamageEvents.Knockback.PreKnockbackEventArgs eventArgs)
        {
            if (!ReferenceEquals(_modes.ActiveMode, _modify)) return;
            if (eventArgs.Instance is not PR pr || !IsPlayer(pr) || !pr.is_alive) return;

            bool applies = ShouldApplyModify(pr);
            _hasKnockbackDecision = true;
            _knockbackDecision = applies;

            if (applies && _modify.Horizontal.Get() == 0f && _modify.Vertical.Get() == 0f)
            {
                eventArgs.Cancel = true;
                _hasKnockbackDecision = false;
            }
        }

        private static void AddFocPrefix(M2Phys __instance, FOCTYPE type, ref float velocity_x, ref float velocity_y)
        {
            var module = _instance;
            if (module == null) return;

            module._addFocDepth++;
            module.ProcessVelocity(__instance, type, ref velocity_x, ref velocity_y);
        }

        private static void AddFocPostfix()
        {
            var module = _instance;
            if (module != null && module._addFocDepth > 0) module._addFocDepth--;
        }

        private static void AddFocXyPrefix(M2Phys __instance, FOCTYPE type, ref float velocity_x, ref float velocity_y)
        {
            var module = _instance;
            if (module == null || module._addFocDepth > 0) return;
            module.ProcessVelocity(__instance, type, ref velocity_x, ref velocity_y);
        }

        private void ProcessVelocity(M2Phys phys, FOCTYPE type, ref float velocityX, ref float velocityY)
        {
            if ((type & KnockbackTypes) == 0 || phys?.Mv is not PR pr || !IsPlayer(pr) || !pr.is_alive) return;

            var mode = _modes.ActiveMode;
            if (ReferenceEquals(mode, _modify))
            {
                bool applies;
                if (_hasKnockbackDecision)
                {
                    applies = _knockbackDecision;
                    _hasKnockbackDecision = false;
                }
                else
                {
                    applies = ShouldApplyModify(pr);
                }

                if (!applies) return;
                velocityX *= _modify.Horizontal.Get();
                velocityY *= _modify.Vertical.Get();
                return;
            }

            if (ReferenceEquals(mode, _reversal))
            {
                if (!_reversal.OnlyMoving.Get() || HasMoveInput(pr))
                    QueueAction(_reversal, _reversal.Delay.Get());
                return;
            }

            if (ReferenceEquals(mode, _strafe))
            {
                QueueAction(_strafe, _strafe.Delay.Get());
                return;
            }

            if (ReferenceEquals(mode, _jumpReset) && RollChance(_jumpReset.Chance.Get()))
                QueueAction(_jumpReset, _jumpReset.Delay.Get());
        }

        private static void RunPrePostfix(PR __instance)
        {
            var module = _instance;
            if (module == null || !IsPlayer(__instance)) return;

            try
            {
                module.Tick(__instance);
            }
            catch (Exception ex)
            {
                module.ResetPendingActions();
                Log.Error("[Velocity] error while processing knockback mode", ex);
            }
        }

        private void Tick(PR pr)
        {
            if (!pr.is_alive)
            {
                ResetPendingActions();
                return;
            }

            if (ReferenceEquals(_modes.ActiveMode, _reduce))
            {
                if (pr.isNoDamageActive() && !pr.hasFoot())
                {
                    float reduce = _reduce.Reduce.Get();
                    ModifyKnockbackFoc(pr, reduce, 1f);
                    pr.setVelocityForce(pr.vx * reduce, pr.vy);
                }
                return;
            }

            if (_pendingMode != null)
            {
                if (!ReferenceEquals(_pendingMode, _modes.ActiveMode))
                {
                    ResetPendingActions();
                    return;
                }

                if (ReferenceEquals(_pendingMode, _reversal))
                {
                    if (pr.vx == 0f && pr.vy == 0f)
                    {
                        _pendingMode = null;
                        return;
                    }

                    if (AdvancePendingDelay())
                    {
                        float horizontal = _reversal.Horizontal.Get();
                        float vertical = _reversal.Vertical.Get();
                        ModifyKnockbackFoc(pr, -horizontal, -vertical);
                        pr.setVelocityForce(-pr.vx * horizontal, -pr.vy * vertical);
                        _pendingMode = null;
                    }
                    return;
                }

                if (ReferenceEquals(_pendingMode, _strafe))
                {
                    if (AdvancePendingDelay())
                    {
                        ApplyStrafe(pr);
                        _pendingMode = null;
                        _strafeActive = _strafe.UntilGround.Get();
                    }
                    return;
                }

                if (ReferenceEquals(_pendingMode, _jumpReset))
                {
                    if (AdvancePendingDelay())
                    {
                        if (pr.hasFoot()) TryJump(pr);
                        _pendingMode = null;
                    }
                    return;
                }
            }

            if (ReferenceEquals(_modes.ActiveMode, _strafe) && _strafeActive)
            {
                if (pr.hasFoot()) _strafeActive = false;
                else ApplyStrafe(pr);
            }
        }

        private bool AdvancePendingDelay()
        {
            if (_pendingTicks > 0) _pendingTicks--;
            return _pendingTicks <= 0;
        }

        private void ApplyStrafe(PR pr)
        {
            int direction = GetMoveDirection(pr);
            if (direction == 0) return;

            float strength = _strafe.Strength.Get();
            float speed = Math.Abs(pr.vx) * strength;
            ModifyKnockbackFoc(pr, strength, 1f, direction);
            pr.setVelocityForce(direction * speed, pr.vy);
        }

        private static void ModifyKnockbackFoc(PR pr, float horizontal, float vertical, int direction = 0)
        {
            M2Phys phys = PhyAccessor(pr);
            if (phys == null || AFocField == null || FocTypeField == null) return;
            if (AFocField.GetValue(phys) is not IEnumerable foci) return;

            foreach (object foc in foci)
            {
                if (foc == null || FocTypeField.GetValue(foc) is not FOCTYPE type) continue;
                if ((type & KnockbackTypes) == 0) continue;

                if (FocVelocityXField != null)
                {
                    float velocityX = (float)FocVelocityXField.GetValue(foc);
                    velocityX = direction == 0
                        ? velocityX * horizontal
                        : direction * Math.Abs(velocityX) * horizontal;
                    FocVelocityXField.SetValue(foc, velocityX);
                }
                if (FocVelocityYField != null)
                {
                    float velocityY = (float)FocVelocityYField.GetValue(foc);
                    FocVelocityYField.SetValue(foc, velocityY * vertical);
                }
            }
        }

        private static void TryJump(PR pr)
        {
            if (CanJumpInitMethod == null || pr.jump_hold_lock || pr.is_crouch) return;

            ManipAccessor(pr) &= ~M2MoverPr.PR_MNP.NO_JUMP;
            if (!(bool)CanJumpInitMethod.Invoke(pr, null)) return;
            JumpPushingAccessor(pr) = 20000f;
        }

        private void QueueAction(VelocityMode mode, int delay)
        {
            _pendingMode = mode;
            _pendingTicks = delay;
            _strafeActive = false;
        }

        private void ResetPendingActions()
        {
            _pendingMode = null;
            _pendingTicks = 0;
            _strafeActive = false;
            _addFocDepth = 0;
            _hasKnockbackDecision = false;
            _knockbackDecision = false;
        }

        private bool ShouldApplyModify(PR pr)
        {
            if (_modify.OnlyMove.Get() && !HasMoveInput(pr)) return false;

            switch (_modify.Filter.Get())
            {
                case VelocityTriggerFilter.OnGround:
                    if (!pr.hasFoot()) return false;
                    break;
                case VelocityTriggerFilter.InAir:
                    if (pr.hasFoot()) return false;
                    break;
            }

            return RollChance(_modify.Chance.Get());
        }

        private bool RollChance(float chance) => chance >= 100f || chance > 0f && _random.NextDouble() * 100.0 < chance;

        private static bool HasMoveInput(PR pr) => pr.isRO(0, false) || pr.isLO(0, false);

        private static int GetMoveDirection(PR pr)
        {
            if (pr.isRO(0, false)) return 1;
            if (pr.isLO(0, false)) return -1;
            return 0;
        }

        private static bool IsPlayer(PR pr) => pr != null && ReferenceEquals(pr, GameNelM2DBase.PlayerNoel);
    }
}
