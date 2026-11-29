using AliceInCradleHack.config;
using AliceInCradleHack.module.modules.combat;
using AliceInCradleHack.utils.client;
using AliceInCradleHack.utils.combat;
using HarmonyLib;
using m2d;
using nel;
using System;
using System.Reflection;
using GameNelM2DBase = AliceInCradleHack.utils.game.NelM2DBase;

namespace AliceInCradleHack.module.modules.movement
{
    /// <summary>
    /// Input-driven horizontal target strafing adapted to the game's 2D movement.
    /// </summary>
    public class ModuleTargetStrafe : Module
    {
        public ModuleTargetStrafe() : base("TargetStrafe", "Strafe around the current combat target while holding a movement key.", "Movement")
        {
        }

        public readonly RangedValue<float> Range = new(2f, 0.25f, 8f, "", "Gap between the player and the target hitbox at each turning point.");
        public readonly RangedValue<float> FollowRange = new(6f, 0.5f, 16f, "", "Maximum target distance at which strafing starts.");
        public readonly RangedValue<float> VerticalRange = new(2f, 0f, 8f, "", "Maximum vertical difference from the target.");
        public readonly Value<bool> ControlDirection = new(true, "Left/right input selects the initial strafe direction.");
        public readonly Value<bool> RequireSpeed = new(true, "Only strafe while Speed is enabled.");
        public readonly Value<bool> RequireKillAura = new(false, "Only strafe while KillAura is enabled.");
        public readonly Value<bool> EdgeCheck = new(true, "Reject movement toward unsafe edges.");

        [SettingGroup("EdgeCheck")]
        public readonly RangedValue<float> MaxFallHeight = new(1.2f, 0.1f, 4f, "", "Maximum safe drop used by EdgeCheck.");

        private const float BoundaryEpsilon = 0.06f;

        private readonly Harmony _harmony = new("aliceincradlehack.modules.movement.targetstrafe");

        private static readonly MethodInfo RefineMoveKeyMethod = AccessTools.Method(typeof(M2MoverPr), "refineMoveKey", new[] { typeof(bool) });
        private static readonly MethodInfo PhysRunPhysicsMethod = AccessTools.Method(typeof(M2Phys), "runPhysics");
        private static readonly MethodInfo CalcWalkSpeedMethod = AccessTools.Method(typeof(PR), "calcWalkSpeed", new[] { typeof(int) });
        private static readonly AccessTools.FieldRef<M2Mover, M2Phys> PhyAccessor = AccessTools.FieldRefAccess<M2Mover, M2Phys>("Phy");

        private static ModuleTargetStrafe _instance;

        private M2Mover _trackedTarget;
        private bool _strafing;
        private int _direction = 1;
        private int _lastInputDirection;
        private float _pendingVelocity;
        private bool _hasPendingVelocity;

        /// <summary>
        /// Whether TargetStrafe currently owns the player's horizontal direction.
        /// Speed uses this to apply its multiplier without overriding the orbit direction.
        /// </summary>
        public static bool IsStrafing => _instance?._strafing == true;

        public override void Enable()
        {
            _instance = this;
            ResetTracking();
            if (RefineMoveKeyMethod == null)
            {
                Log.Error("TargetStrafe patch target m2d.M2MoverPr.refineMoveKey was not found.");
                return;
            }

            _harmony.Patch(RefineMoveKeyMethod,
                postfix: new HarmonyMethod(typeof(ModuleTargetStrafe), nameof(RefineMoveKeyPostfix)));

            if (PhysRunPhysicsMethod != null)
            {
                _harmony.Patch(PhysRunPhysicsMethod,
                    prefix: new HarmonyMethod(typeof(ModuleTargetStrafe), nameof(PhysRunPhysicsPrefix)));
            }
            else
            {
                Log.Error("TargetStrafe patch target m2d.M2Phys.runPhysics was not found.");
            }
        }

        public override void Disable()
        {
            _harmony.UnpatchAll(_harmony.Id);
            _instance = null;
            ResetTracking();
        }

        private static void RefineMoveKeyPostfix(M2MoverPr __instance)
        {
            ModuleTargetStrafe module = _instance;
            if (module == null) return;

            try
            {
                module.Process(__instance);
            }
            catch (Exception ex)
            {
                Log.Error("[TargetStrafe] error in refineMoveKey postfix", ex);
            }
        }

        [HarmonyPriority(Priority.High)]
        private static void PhysRunPhysicsPrefix(M2Phys __instance)
        {
            ModuleTargetStrafe module = _instance;
            if (module == null || __instance?.Mv is not PR pr || !ReferenceEquals(pr, GameNelM2DBase.PlayerNoel)) return;

            // Native running-jump setup can restore input-directed runSpeed after refineMoveKey.
            // Reapply the already validated plan before Speed's normal-priority multiplier runs.
            module.ApplyPendingVelocity(__instance, pr);
        }

        private void ApplyPendingVelocity(M2Phys phys, PR pr)
        {
            if (!_hasPendingVelocity) return;

            _hasPendingVelocity = false;
            if ((RequireSpeed.Get() && !ModuleSpeed.IsRunning) || !pr.is_alive || !pr.isNormalState() || pr.isMoveScriptActive(false)) return;
            phys.walk_xspeed = _pendingVelocity;
        }

        private void Process(M2MoverPr mover)
        {
            if (mover is not PR pr || !ReferenceEquals(pr, GameNelM2DBase.PlayerNoel)) return;
            if (!pr.is_alive || pr.isMoveScriptActive(false) || !pr.isNormalState())
            {
                ResetTracking();
                return;
            }

            _hasPendingVelocity = false;
            if (RequireSpeed.Get() && !ModuleSpeed.IsRunning)
            {
                ResetTracking();
                return;
            }

            if (RequireKillAura.Get() && ModuleKillAura.Instance == null)
            {
                ResetTracking();
                return;
            }

            bool left = pr.isLO(0, false);
            bool right = pr.isRO(0, false);
            if (!left && !right)
            {
                ResetTracking();
                return;
            }

            M2Mover target = GetTarget(pr);
            if (!TargetSelector.ShouldBeAttacked(target))
            {
                ResetTracking();
                return;
            }

            float dx = target.x - pr.x;
            float dy = target.y - pr.y;
            if (Math.Abs(dy) > VerticalRange.Get() || dx * dx + dy * dy > FollowRange.Get() * FollowRange.Get())
            {
                ResetTracking();
                return;
            }

            if (!ReferenceEquals(_trackedTarget, target))
            {
                _trackedTarget = target;
                _strafing = false;
            }

            int inputDirection = left == right ? 0 : right ? 1 : -1;
            if (ControlDirection.Get() && inputDirection != 0 &&
                (!_strafing || inputDirection != _lastInputDirection))
            {
                _direction = inputDirection;
            }
            _lastInputDirection = inputDirection;

            GetTurningPoints(pr, target, out float leftPoint, out float rightPoint);
            UpdateDirection(pr.x, leftPoint, rightPoint, target.x);

            if (pr.wallHittedVX(_direction))
                _direction = -_direction;

            int speedDirection = inputDirection != 0 ? inputDirection : _direction;
            float speed = Math.Abs((float)CalcWalkSpeedMethod.Invoke(pr, new object[] { speedDirection }));
            if (speed <= 0f) return;

            float velocity = _direction * speed;
            if (!ValidatePoint(pr, pr.x + velocity))
            {
                _direction = -_direction;
                velocity = _direction * speed;
                if (!ValidatePoint(pr, pr.x + velocity))
                    velocity = 0f;
            }

            _strafing = true;
            _pendingVelocity = velocity;
            _hasPendingVelocity = true;
            PhyAccessor(pr).walk_xspeed = velocity;
        }

        private M2Mover GetTarget(PR pr)
        {
            M2Mover tracked = ModuleKillAura.TargetTracker.CurrentTarget;
            if (TargetSelector.ShouldBeAttacked(tracked)) return tracked;

            return TargetSelector.SelectTarget(pr, FollowRange.Get(), TargetPriority.Distance);
        }

        private void GetTurningPoints(PR pr, M2Mover target, out float leftPoint, out float rightPoint)
        {
            float playerRightWidth = Math.Max(0f, pr.mright - pr.x);
            float playerLeftWidth = Math.Max(0f, pr.x - pr.mleft);
            float gap = Range.Get();

            // Place the player's hitbox, rather than its center, outside the target hitbox.
            leftPoint = target.mleft - gap - playerRightWidth;
            rightPoint = target.mright + gap + playerLeftWidth;
        }

        private void UpdateDirection(float playerX, float leftPoint, float rightPoint, float targetX)
        {
            if (!_strafing)
            {
                if (playerX < leftPoint) _direction = 1;
                else if (playerX > rightPoint) _direction = -1;
                else if (!ControlDirection.Get() || _lastInputDirection == 0)
                    _direction = targetX >= playerX ? 1 : -1;
            }

            // Approach from outside, then ping-pong between the two hitbox boundaries.
            if (playerX < leftPoint - BoundaryEpsilon)
            {
                _direction = 1;
            }
            else if (playerX > rightPoint + BoundaryEpsilon)
            {
                _direction = -1;
            }
            else if (_direction < 0 && playerX <= leftPoint + BoundaryEpsilon)
            {
                _direction = 1;
            }
            else if (_direction > 0 && playerX >= rightPoint - BoundaryEpsilon)
            {
                _direction = -1;
            }
        }

        private void ResetTracking()
        {
            _trackedTarget = null;
            _strafing = false;
            _lastInputDirection = 0;
            _pendingVelocity = 0f;
            _hasPendingVelocity = false;
        }

        private bool ValidatePoint(PR pr, float nextX)
        {
            if (pr.Mp == null) return false;
            if (Math.Abs(nextX - pr.x) > 0.0001f && pr.wallHittedVX(nextX - pr.x)) return false;

            int x = (int)Math.Floor(nextX);
            int bodyY = (int)Math.Floor(pr.y);
            if (CCON.isDangerous(pr.Mp.getConfig(x, bodyY))) return false;

            if (!EdgeCheck.Get() || !pr.hasFoot()) return true;

            int startY = (int)Math.Floor(pr.mbottom + 0.1f);
            int steps = Math.Max(1, (int)Math.Ceiling(MaxFallHeight.Get()));
            for (int i = 0; i <= steps; i++)
            {
                int config = pr.Mp.getConfig(x, startY - i);
                if (CCON.isDangerous(config)) return false;
                if (CCON.isFloor(config) || CCON.isLift(config) || CCON.isSlope(config)) return true;
            }

            return false;
        }
    }
}
