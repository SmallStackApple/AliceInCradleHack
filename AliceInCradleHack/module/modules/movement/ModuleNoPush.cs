using AliceInCradleHack.config;
using AliceInCradleHack.utils.client;
using HarmonyLib;
using m2d;
using nel;
using System;
using System.Reflection;
using GameNelM2DBase = AliceInCradleHack.utils.game.NelM2DBase;

namespace AliceInCradleHack.module.modules.movement
{
    public enum NoPushBy
    {
        Entities,
        Blocks,
        Liquids,
        Wind,
        Sinking
    }

    /// <summary>
    /// Selectively disables external pushing sources without changing other entities' physics.
    /// Damage knockback remains handled by Velocity.
    /// </summary>
    public class ModuleNoPush : Module
    {
        public ModuleNoPush() : base("NoPush", "Disable pushing from entities, blocks, liquids, wind, or sinking.", "Movement")
        {
        }

        public readonly MultiChoiceValue<NoPushBy> PushBy = new(
            new[] { NoPushBy.Entities, NoPushBy.Liquids },
            "External push sources to disable.");

        private readonly Harmony _harmony = new("aliceincradlehack.modules.movement.nopush");

        private static readonly MethodInfo MoveByHitCheckMethod = AccessTools.Method(
            typeof(PR),
            "moveByHitCheck",
            new[] { typeof(M2Phys), typeof(FOCTYPE), typeof(float), typeof(float) });
        private static readonly MethodInfo CheckStuckInWallMethod = AccessTools.Method(
            typeof(M2Phys),
            "checkStuckInWall",
            new[] { typeof(float), typeof(float), typeof(float).MakeByRefType(), typeof(bool) });
        private static readonly MethodInfo AddFocFallWaterVelocityMethod = AccessTools.Method(
            typeof(M2Mover),
            "addFocFallWaterVelocity",
            new[] { typeof(float), typeof(int) });
        private static readonly MethodInfo ApplyWindFocMethod = AccessTools.Method(
            typeof(PR),
            "applyWindFoc",
            new[] { typeof(IWindListener), typeof(float), typeof(float) });
        private static readonly MethodInfo RunPhysicsMethod = AccessTools.Method(
            typeof(PR), "runPhysics", new[] { typeof(float) });
        private static readonly AccessTools.FieldRef<M2Mover, M2Phys> PhyAccessor =
            AccessTools.FieldRefAccess<M2Mover, M2Phys>("Phy");
        private static readonly AccessTools.FieldRef<M2Phys, float> VGravityAccessor =
            AccessTools.FieldRefAccess<M2Phys, float>("v_gravity");
        private static readonly AccessTools.FieldRef<M2Phys, byte> FrameGravityLockAccessor =
            AccessTools.FieldRefAccess<M2Phys, byte>("frame_gravity_lock");

        private static ModuleNoPush _instance;

        private PR _trackedPlayer;
        private float _lastPhysicsVelocityY;
        private bool _hasLastPhysicsVelocity;

        public override void Enable()
        {
            try
            {
                _instance = this;
                ResetVelocityTracking();
                InstallPatches();
            }
            catch
            {
                _harmony.UnpatchAll(_harmony.Id);
                ResetVelocityTracking();
                _instance = null;
                throw;
            }
        }

        private void InstallPatches()
        {
            if (MoveByHitCheckMethod != null)
            {
                _harmony.Patch(
                    MoveByHitCheckMethod,
                    prefix: new HarmonyMethod(typeof(ModuleNoPush), nameof(MoveByHitCheckPrefix)));
            }
            else
            {
                Log.Error("NoPush patch target nel.PR.moveByHitCheck was not found.");
            }

            if (CheckStuckInWallMethod != null)
            {
                _harmony.Patch(
                    CheckStuckInWallMethod,
                    prefix: new HarmonyMethod(typeof(ModuleNoPush), nameof(CheckStuckInWallPrefix)));
            }
            else
            {
                Log.Error("NoPush patch target m2d.M2Phys.checkStuckInWall was not found.");
            }

            if (AddFocFallWaterVelocityMethod != null)
            {
                _harmony.Patch(
                    AddFocFallWaterVelocityMethod,
                    prefix: new HarmonyMethod(typeof(ModuleNoPush), nameof(AddFocFallWaterVelocityPrefix)));
            }
            else
            {
                Log.Error("NoPush patch target m2d.M2Mover.addFocFallWaterVelocity was not found.");
            }

            if (ApplyWindFocMethod != null)
            {
                _harmony.Patch(
                    ApplyWindFocMethod,
                    prefix: new HarmonyMethod(typeof(ModuleNoPush), nameof(ApplyWindFocPrefix)));
            }
            else
            {
                Log.Error("NoPush patch target nel.PR.applyWindFoc was not found.");
            }

            if (RunPhysicsMethod != null)
            {
                _harmony.Patch(
                    RunPhysicsMethod,
                    prefix: new HarmonyMethod(typeof(ModuleNoPush), nameof(RunPhysicsPrefix)),
                    postfix: new HarmonyMethod(typeof(ModuleNoPush), nameof(RunPhysicsPostfix)));
            }
            else
            {
                Log.Error("NoPush patch target nel.PR.runPhysics was not found.");
            }
        }

        public override void Disable()
        {
            _harmony.UnpatchAll(_harmony.Id);
            ResetVelocityTracking();
            _instance = null;
        }

        /// <summary>
        /// Returns whether a push source remains enabled. Selected PushBy sources are blocked.
        /// </summary>
        public static bool CanPush(NoPushBy by) => _instance == null || !_instance.PushBy.Contains(by);

        private static bool MoveByHitCheckPrefix(PR __instance, FOCTYPE foctype)
        {
            if (CanPush(NoPushBy.Entities) || (foctype & FOCTYPE.HIT) == 0 || !IsPlayer(__instance)) return true;

            // PR overrides the airborne response without calling its base method. Skip the complete
            // player-side response so walk clipping, enemy sinking, and hard-hit effects are excluded too.
            return false;
        }

        private static bool CheckStuckInWallPrefix(M2Phys __instance)
        {
            return CanPush(NoPushBy.Blocks) || !IsPlayer(__instance?.Mv);
        }

        private static bool AddFocFallWaterVelocityPrefix(M2Mover __instance)
        {
            return CanPush(NoPushBy.Liquids) || !IsPlayer(__instance);
        }

        private static bool ApplyWindFocPrefix(PR __instance)
        {
            return CanPush(NoPushBy.Wind) || !IsPlayer(__instance);
        }

        private static void RunPhysicsPrefix(PR __instance)
        {
            var module = _instance;
            if (module == null || CanPush(NoPushBy.Sinking) || !IsPlayer(__instance)) return;

            try
            {
                PR pr = __instance;
                M2Phys phys = PhyAccessor(pr);
                if (phys == null || !pr.is_alive || pr.hasFoot() || !phys.isin_water) return;
                if (pr.isJumpO(0) || pr.isBO(0)) return;
                if (!ReferenceEquals(module._trackedPlayer, pr)) module.ResetVelocityTracking();

                // Subtract the previous gravity component only if no runPre handler has rewritten
                // vy since the last physics update. Otherwise preserve that module's exact velocity.
                float gravity = VGravityAccessor(phys);
                if (gravity > 0f)
                {
                    if (module._hasLastPhysicsVelocity && pr.vy == module._lastPhysicsVelocityY)
                        pr.setVelocityForce(pr.vx, pr.vy - gravity);
                    VGravityAccessor(phys) = 0f;
                }

                // runPhysicsInner consumes one lock frame before considering gravity. Keep one
                // frame left so no new water gravity is added during this physics update.
                if (FrameGravityLockAccessor(phys) < 2) FrameGravityLockAccessor(phys) = 2;
            }
            catch (Exception ex)
            {
                Log.Error("[NoPush] error while preventing water sinking", ex);
            }
        }

        private static void RunPhysicsPostfix(PR __instance)
        {
            var module = _instance;
            if (module == null || !IsPlayer(__instance)) return;

            module._trackedPlayer = __instance;
            module._lastPhysicsVelocityY = __instance.vy;
            module._hasLastPhysicsVelocity = true;
        }

        private void ResetVelocityTracking()
        {
            _trackedPlayer = null;
            _lastPhysicsVelocityY = 0f;
            _hasLastPhysicsVelocity = false;
        }

        private static bool IsPlayer(M2Mover mover) => mover != null && ReferenceEquals(mover, GameNelM2DBase.PlayerNoel);
    }
}
