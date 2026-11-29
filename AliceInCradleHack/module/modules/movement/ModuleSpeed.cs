using AliceInCradleHack.config;
using AliceInCradleHack.config.group;
using AliceInCradleHack.utils.client;
using HarmonyLib;
using m2d;
using nel;
using System;
using System.Reflection;
using GameNelM2DBase = AliceInCradleHack.utils.game.NelM2DBase;

namespace AliceInCradleHack.module.modules.movement
{
    /// <summary>
    /// Input-driven movement enhancements adapted from LiquidBounce Speed to the game's 2D physics.
    /// </summary>
    public class ModuleSpeed : Module
    {
        private abstract class SpeedMode : Mode
        {
            protected SpeedMode(string name, string description) : base(name, description) { }
        }

        private sealed class LegitHopMode : SpeedMode
        {
            public LegitHopMode() : base("LegitHop", "Automatically use the native jump while moving on the ground.") { }
        }

        private sealed class YPortMode : SpeedMode
        {
            public readonly RangedValue<float> PullDown;

            public YPortMode() : base("YPort", "Automatically jump and quickly pull down while airborne.")
            {
                PullDown = Float("PullDown", 0.35f, 0.05f, 1f, "", "Minimum downward velocity applied while moving airborne.");
            }
        }

        private sealed class HorizontalModificationGroup : ToggleableValueGroup
        {
            public readonly RangedValue<float> SpeedMultiplier;
            public readonly RangedValue<float> HorizontalJumpOff;
            public readonly RangedValue<int> TicksToBoostOff;

            public HorizontalModificationGroup() : base("HorizontalModification", true, "Horizontal walking and jump-off speed modifications.")
            {
                SpeedMultiplier = Float("SpeedMultiplier", 1f, 0.1f, 5f, "x", "Multiplier applied to native walking and running speed.");
                HorizontalJumpOff = Float("HorizontalJumpOff", 0f, -0.5f, 1f, "", "Additional horizontal speed multiplier applied after jumping off.");
                TicksToBoostOff = Int("TicksToBoostOff", 0, 0, 20, "ticks", "Ticks to wait before applying HorizontalJumpOff.");
            }
        }

        private sealed class VerticalModificationGroup : ToggleableValueGroup
        {
            public readonly RangedValue<float> JumpHeight;
            public readonly RangedValue<float> PullDown;
            public readonly RangedValue<float> PullDownDuringFall;

            public VerticalModificationGroup() : base("VerticalModification", true, "Jump height and airborne vertical velocity modifications.")
            {
                JumpHeight = Float("JumpHeight", 1f, 0f, 3f, "x", "Multiplier applied to native upward jump velocity.");
                PullDown = Float("PullDown", 0f, 0f, 0.25f, "", "Downward velocity added each tick while rising.");
                PullDownDuringFall = Float("PullDownDuringFall", 0f, 0f, 0.25f, "", "Downward velocity added each tick while falling.");
            }
        }

        private sealed class StrafeGroup : ToggleableValueGroup
        {
            public readonly RangedValue<float> Strength;
            public readonly Value<bool> CustomSpeed;
            public readonly RangedValue<float> Speed;

            public StrafeGroup() : base("Strafe", false, "Drive horizontal movement from left/right input.")
            {
                Strength = Float("Strength", 1f, 0.1f, 2f, "x", "Multiplier applied to strafe speed.");
                CustomSpeed = Boolean("CustomSpeed", false, "Use an absolute speed instead of the native walk/run speed.");
                Speed = Float("Speed", 0.08f, 0.01f, 0.5f, "", "Absolute horizontal speed used when CustomSpeed is enabled.");
            }
        }

        private sealed class CustomMode : SpeedMode
        {
            public readonly Value<bool> AutoJump;
            public readonly HorizontalModificationGroup Horizontal;
            public readonly VerticalModificationGroup Vertical;
            public readonly StrafeGroup Strafe;

            public CustomMode() : base("Custom", "Configurable auto-jump and horizontal, vertical, and strafe modifications.")
            {
                AutoJump = Boolean("AutoJump", true, "Automatically jump while moving on the ground. Disable for horizontal-only speed.");
                Horizontal = Tree(new HorizontalModificationGroup());
                Vertical = Tree(new VerticalModificationGroup());
                Strafe = Tree(new StrafeGroup());
            }
        }

        private sealed class SpeedModeGroup : ModeValueGroup<SpeedMode>
        {
            private readonly Action _onModeChanged;

            public SpeedModeGroup(Action onModeChanged, string name, string description, params SpeedMode[] modes)
                : base(name, description)
            {
                _onModeChanged = onModeChanged;
                foreach (var mode in modes) AddMode(mode);
            }

            protected override void OnActiveModeChanged(SpeedMode mode) => _onModeChanged?.Invoke();
        }

        public ModuleSpeed() : base("Speed", "Auto-jump and modify horizontal or vertical movement speed.", "Movement")
        {
            _modes = new SpeedModeGroup(
                ResetTransientState,
                "Mode",
                "Speed handling mode.",
                _legitHop,
                _yPort,
                _custom);
        }

        private readonly Harmony _harmony = new("aliceincradlehack.modules.movement.speed");

        private readonly LegitHopMode _legitHop = new();
        private readonly YPortMode _yPort = new();
        private readonly CustomMode _custom = new();
        private readonly SpeedModeGroup _modes;

        private static readonly MethodInfo RunPreMethod = AccessTools.Method(typeof(PR), "runPre");
        private static readonly MethodInfo NativeRunPhysicsMethod = AccessTools.Method(typeof(M2MoverPr), "runPhysics", new[] { typeof(float) });
        private static readonly MethodInfo PhysRunPhysicsMethod = AccessTools.Method(typeof(M2Phys), "runPhysics");
        private static readonly MethodInfo CalcWalkSpeedMethod = AccessTools.Method(typeof(PR), "calcWalkSpeed", new[] { typeof(int) });
        private static readonly MethodInfo AddFocMethod = AccessTools.Method(typeof(M2Phys), "addFoc");
        private static readonly MethodInfo IsJumpOMethod = AccessTools.Method(typeof(M2MoverPr), "isJumpO", new[] { typeof(int) });
        private static readonly MethodInfo CanJumpInitMethod = AccessTools.Method(typeof(PR), "canJumpInit");
        private static readonly AccessTools.FieldRef<M2Mover, M2Phys> PhyAccessor = AccessTools.FieldRefAccess<M2Mover, M2Phys>("Phy");
        private static readonly AccessTools.FieldRef<M2MoverPr, float> JumpPushingAccessor = AccessTools.FieldRefAccess<M2MoverPr, float>("jump_pushing");
        private static readonly AccessTools.FieldRef<M2MoverPr, M2MoverPr.PR_MNP> ManipAccessor = AccessTools.FieldRefAccess<M2MoverPr, M2MoverPr.PR_MNP>("manip");

        private static ModuleSpeed _instance;

        /// <summary>
        /// Whether Speed is currently enabled and its patches are active.
        /// </summary>
        public static bool IsRunning => _instance != null;

        private bool _autoJumpActive;
        private bool _autoJumpAirborne;
        private bool _nativePhysicsActive;
        private bool _boostPending;
        private bool _boostReady;
        private int _boostTicks;

        public override void Enable()
        {
            try
            {
                _instance = this;
                ResetTransientState();
                InstallPatches();
            }
            catch
            {
                _harmony.UnpatchAll(_harmony.Id);
                ResetTransientState();
                _instance = null;
                throw;
            }
        }

        private void InstallPatches()
        {
            if (RunPreMethod != null)
            {
                _harmony.Patch(
                    RunPreMethod,
                    prefix: new HarmonyMethod(typeof(ModuleSpeed), nameof(RunPrePrefix)),
                    postfix: new HarmonyMethod(typeof(ModuleSpeed), nameof(RunPrePostfix)));
            }
            else
            {
                Log.Error("Speed patch target nel.PR.runPre was not found.");
            }

            if (NativeRunPhysicsMethod != null)
            {
                _harmony.Patch(
                    NativeRunPhysicsMethod,
                    prefix: new HarmonyMethod(typeof(ModuleSpeed), nameof(NativeRunPhysicsPrefix)),
                    postfix: new HarmonyMethod(typeof(ModuleSpeed), nameof(NativeRunPhysicsPostfix)));
            }
            else
            {
                Log.Error("Speed patch target m2d.M2MoverPr.runPhysics was not found.");
            }

            if (PhysRunPhysicsMethod != null)
            {
                _harmony.Patch(
                    PhysRunPhysicsMethod,
                    prefix: new HarmonyMethod(typeof(ModuleSpeed), nameof(PhysRunPhysicsPrefix)));
            }
            else
            {
                Log.Error("Speed patch target m2d.M2Phys.runPhysics was not found.");
            }

            if (AddFocMethod != null)
            {
                _harmony.Patch(
                    AddFocMethod,
                    prefix: new HarmonyMethod(typeof(ModuleSpeed), nameof(AddFocPrefix)));
            }
            else
            {
                Log.Error("Speed patch target m2d.M2Phys.addFoc was not found.");
            }

            if (IsJumpOMethod != null)
            {
                _harmony.Patch(
                    IsJumpOMethod,
                    prefix: new HarmonyMethod(typeof(ModuleSpeed), nameof(IsJumpOPrefix)));
            }
            else
            {
                Log.Error("Speed patch target m2d.M2MoverPr.isJumpO was not found.");
            }

            if (CalcWalkSpeedMethod == null)
                Log.Error("Speed speed target nel.PR.calcWalkSpeed was not found.");
            if (CanJumpInitMethod == null)
                Log.Error("Speed jump target nel.PR.canJumpInit was not found.");
        }

        public override void Disable()
        {
            _harmony.UnpatchAll(_harmony.Id);
            ResetTransientState();
            _instance = null;
        }

        private static void RunPrePrefix(PR __instance)
        {
            var module = _instance;
            if (module == null || !IsPlayer(__instance)) return;

            try
            {
                module.BeforeTick(__instance);
            }
            catch (Exception ex)
            {
                module.ResetTransientState();
                Log.Error("[Speed] error before movement update", ex);
            }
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
                module.ResetTransientState();
                Log.Error("[Speed] error while processing movement", ex);
            }
        }

        private static void NativeRunPhysicsPrefix(M2MoverPr __instance)
        {
            var module = _instance;
            if (module != null && __instance is PR pr && IsPlayer(pr)) module._nativePhysicsActive = true;
        }

        private static void NativeRunPhysicsPostfix(M2MoverPr __instance)
        {
            var module = _instance;
            if (module != null && __instance is PR pr && IsPlayer(pr)) module._nativePhysicsActive = false;
        }

        private static void PhysRunPhysicsPrefix(M2Phys __instance)
        {
            var module = _instance;
            if (module == null || __instance?.Mv is not PR pr || !IsPlayer(pr)) return;

            try
            {
                module.BeforePhysics(pr);
            }
            catch (Exception ex)
            {
                module.ResetTransientState();
                Log.Error("[Speed] error before applying physical velocity", ex);
            }
        }

        private static void AddFocPrefix(M2Phys __instance, FOCTYPE type, ref float velocity_y)
        {
            var module = _instance;
            if (module == null || (type & FOCTYPE.JUMP) == 0 || velocity_y >= 0f) return;
            if (__instance?.Mv is not PR pr || !IsPlayer(pr) || !pr.is_alive) return;
            if (!ReferenceEquals(module._modes.ActiveMode, module._custom) || !module._custom.Vertical.Enabled) return;

            velocity_y *= module._custom.Vertical.JumpHeight.Get();
        }

        private static bool IsJumpOPrefix(M2MoverPr __instance, ref bool __result)
        {
            var module = _instance;
            if (module == null || !module._autoJumpActive || !module._nativePhysicsActive
                || __instance is not PR pr || !IsPlayer(pr)) return true;
            if (JumpPushingAccessor(pr) <= 0f || pr.vy >= 0f) return true;

            // Restrict synthetic jump-held input to the native raising-jump physics path.
            // Other input consumers outside M2MoverPr.runPhysics still see the real key state.
            __result = true;
            return false;
        }

        private void BeforeTick(PR pr)
        {
            if (!IsAutoJumpEnabled()) ResetAutoJump();

            if (!CanControl(pr))
            {
                ResetTransientState();
                return;
            }

            if (pr.hasFoot())
            {
                if (_autoJumpActive && _autoJumpAirborne) ResetAutoJump();
                ResetBoost();
            }
        }

        private void Tick(PR pr)
        {
            if (!pr.is_alive)
            {
                ResetTransientState();
                return;
            }

            if (!CanControl(pr))
            {
                ResetTransientState();
                return;
            }

            bool autoJump = IsAutoJumpEnabled();
            if (_autoJumpActive && !pr.hasFoot()) _autoJumpAirborne = true;
            if (autoJump && pr.hasFoot()) TryStartAutoJump(pr);

            if (ReferenceEquals(_modes.ActiveMode, _custom))
            {
                ProcessJumpOffBoost(pr);
                ApplyCustomVertical(pr);
            }
            else
            {
                ResetBoost();

                if (ReferenceEquals(_modes.ActiveMode, _yPort) && !pr.hasFoot())
                    pr.setVelocityForce(pr.vx, Math.Max(pr.vy, _yPort.PullDown.Get()));
            }
        }

        private void TryStartAutoJump(PR pr)
        {
            if (JumpPushingAccessor(pr) > 0f || pr.jump_hold_lock || pr.is_crouch) return;
            if ((ManipAccessor(pr) & M2MoverPr.PR_MNP.NO_JUMP) != 0) return;
            if (CanJumpInitMethod == null || !(bool)CanJumpInitMethod.Invoke(pr, null)) return;

            JumpPushingAccessor(pr) = 20000f;
            _autoJumpActive = true;
            _autoJumpAirborne = false;
        }

        private void BeforePhysics(PR pr)
        {
            if (!CanControl(pr)) return;
            if (!ReferenceEquals(_modes.ActiveMode, _custom)) return;

            // Native running-jump setup may restore raw runSpeed after runPre. Apply horizontal
            // modifications here, immediately before M2Phys queues its walking force.
            ApplyHorizontal(pr);
            ApplyPendingBoost(pr);
        }

        private void ApplyHorizontal(PR pr)
        {
            M2Phys phys = PhyAccessor(pr);
            if (phys == null) return;

            HorizontalModificationGroup horizontal = _custom.Horizontal;
            float multiplier = horizontal.Enabled ? horizontal.SpeedMultiplier.Get() : 1f;
            StrafeGroup strafe = _custom.Strafe;
            int direction = GetMoveDirection(pr);

            if (strafe.Enabled && direction != 0 && !ModuleTargetStrafe.IsStrafing)
            {
                float speed;
                if (strafe.CustomSpeed.Get())
                {
                    speed = strafe.Speed.Get();
                }
                else
                {
                    speed = Math.Abs((float)CalcWalkSpeedMethod.Invoke(pr, new object[] { direction }));
                    speed *= multiplier;
                }

                phys.walk_xspeed = direction * speed * strafe.Strength.Get();
                return;
            }

            if (horizontal.Enabled) phys.walk_xspeed *= multiplier;
        }

        private void ApplyPendingBoost(PR pr)
        {
            if (!_boostPending || !_boostReady) return;

            HorizontalModificationGroup horizontal = _custom.Horizontal;
            if (horizontal.Enabled)
            {
                M2Phys phys = PhyAccessor(pr);
                if (phys != null) phys.walk_xspeed *= 1f + horizontal.HorizontalJumpOff.Get();
            }
            ResetBoost();
        }

        private void ProcessJumpOffBoost(PR pr)
        {
            HorizontalModificationGroup horizontal = _custom.Horizontal;
            if (!horizontal.Enabled || horizontal.HorizontalJumpOff.Get() == 0f)
            {
                ResetBoost();
                return;
            }

            if (!_boostPending)
            {
                float jumpPushing = JumpPushingAccessor(pr);
                if (jumpPushing != 20000f && jumpPushing != 20001f) return;

                _boostPending = true;
                _boostTicks = horizontal.TicksToBoostOff.Get();
                if (_boostTicks == 0) _boostReady = true;
                return;
            }

            if (_boostReady || _boostTicks <= 0) return;
            _boostTicks--;
            if (_boostTicks == 0) _boostReady = true;
        }

        private void ApplyCustomVertical(PR pr)
        {
            VerticalModificationGroup vertical = _custom.Vertical;
            if (!vertical.Enabled || pr.hasFoot()) return;

            float pullDown = pr.vy <= 0f ? vertical.PullDown.Get() : vertical.PullDownDuringFall.Get();
            if (pullDown > 0f) pr.setVelocityForce(pr.vx, pr.vy + pullDown);
        }

        private bool CanControl(PR pr)
        {
            return pr.is_alive
                && pr.isNormalState()
                && !pr.isMoveScriptActive(false)
                && HasMoveInput(pr);
        }

        private bool IsAutoJumpEnabled()
        {
            return !ReferenceEquals(_modes.ActiveMode, _custom) || _custom.AutoJump.Get();
        }

        private void ResetAutoJump()
        {
            _autoJumpActive = false;
            _autoJumpAirborne = false;
        }

        private void ResetBoost()
        {
            _boostPending = false;
            _boostReady = false;
            _boostTicks = 0;
        }

        private void ResetTransientState()
        {
            ResetAutoJump();
            ResetBoost();
            _nativePhysicsActive = false;
        }

        private static bool HasMoveInput(PR pr) => pr.isRO(0, false) || pr.isLO(0, false);

        private static int GetMoveDirection(PR pr)
        {
            bool right = pr.isRO(0, false);
            bool left = pr.isLO(0, false);
            if (right == left) return 0;
            return right ? 1 : -1;
        }

        private static bool IsPlayer(PR pr) => pr != null && ReferenceEquals(pr, GameNelM2DBase.PlayerNoel);
    }
}
