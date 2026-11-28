using AliceInCradleHack.config;
using AliceInCradleHack.utils.client;
using AliceInCradleHack.utils.combat;
using AliceInCradleHack.utils.game;
using HarmonyLib;
using m2d;
using nel;
using System;
using System.Diagnostics;
using System.Reflection;
using XX;
using GameNelM2DBase = AliceInCradleHack.utils.game.NelM2DBase;

namespace AliceInCradleHack.module.modules.combat
{
    public enum KillAuraRangeMode
    {
        Auto,
        Manual
    }

    public enum KillAuraMoveFixMode
    {
        Off,
        Strict
    }

    /// <summary>
    /// Selects and attacks movers through the native punch state machine.
    /// </summary>
    public class ModuleKillAura : Module
    {
        public ModuleKillAura() : base("KillAura", "Automatically selects and attacks nearby targets with native melee attacks.", "Combat")
        {
        }

        [SettingGroup("Target", "Target search, type filtering and sorting.")]
        public readonly EnumChoiceValue<TargetPriority> Priority = new(TargetPriority.Health, "Primary target sorting rule. Targets with unknown health are sorted last.");

        [SettingGroup("Target")]
        public readonly RangedValue<float> ScanRange = new(8f, 0.5f, 30f, "", "Maximum target search distance.");

        [SettingGroup("Target")]
        public readonly Value<bool> TargetEnemies = new(true, "Allow native NelEnemy targets.");

        [SettingGroup("Target")]
        public readonly Value<bool> TargetAttackables = new(true, "Allow non-enemy M2Attackable targets.");

        [SettingGroup("Target")]
        public readonly Value<bool> TargetMovers = new(false, "Allow regular M2Mover targets that are not M2Attackable.");

        [SettingGroup("Target")]
        public readonly EnumChoiceValue<TargetFilterMode> ClassFilterMode = new(TargetFilterMode.Disabled, "How the target class list is applied.");

        [SettingGroup("Target")]
        public readonly StringListValue TargetClassPatterns = new(null, "Class names or wildcard patterns used by the target filter.");

        public readonly EnumChoiceValue<KillAuraRangeMode> RangeMode = new(KillAuraRangeMode.Auto, "Auto reads the equipped cane and long-reach enhancer.");
        public readonly RangedValue<float> ManualRange = new(2.5f, 0.25f, 12f, "", "Attack distance used in Manual mode or as a fallback.");
        public readonly RangedValue<float> RangeOffset = new(0f, -2f, 4f, "", "Additional offset applied to the attack distance.");
        public readonly RangedValue<double> MinCps = new(3.0, 0.1, 20.0, "clicks/s", "Minimum scheduled attacks per second.");
        public readonly RangedValue<double> MaxCps = new(5.0, 0.1, 20.0, "clicks/s", "Maximum scheduled attacks per second.");
        public readonly EnumChoiceValue<KillAuraMoveFixMode> MoveFix = new(KillAuraMoveFixMode.Off, "Off permits opposite aim/movement; Strict makes movement follow aim.");
        public readonly Value<bool> AllowAirAttack = new(true, "Allow native air punches while airborne.");
        public readonly Value<bool> AllowMagicShotgun = new(false, "Allow attacks while charged magic is held.");

        private readonly Harmony _harmony = new("aliceincradlehack.modules.combat.killaura");
        private readonly Random _random = new();

        private static ModuleKillAura _instance;
        private static readonly MethodInfo RunPreMethod = AccessTools.Method(typeof(PR), nameof(PR.runPre));
        private static readonly MethodInfo RunPunchCheckMethod = AccessTools.Method(typeof(M2PrSkill), "runPunchCheck");
        private static readonly MethodInfo ExecuteBasicPunchMethod = AccessTools.Method(typeof(M2PrSkill), "executeBasicPunch");
        private static readonly MethodInfo RefineMoveKeyMethod = AccessTools.Method(typeof(M2MoverPr), "refineMoveKey", new[] { typeof(bool) });
        private static readonly MethodInfo CalcWalkSpeedMethod = AccessTools.Method(typeof(PR), "calcWalkSpeed", new[] { typeof(int) });
        private static readonly MethodInfo IsMagicOMethod = AccessTools.Method(typeof(M2PrAssistant), "isMagicO");
        private static readonly AccessTools.FieldRef<M2PrSkill, byte> PunchDeclineAccessor = AccessTools.FieldRefAccess<M2PrSkill, byte>("punch_decline_time_");
        private static readonly AccessTools.FieldRef<M2PrSkill, MagicItem> CurMgAccessor = AccessTools.FieldRefAccess<M2PrSkill, MagicItem>("CurMg");
        private static readonly AccessTools.FieldRef<M2Mover, M2Phys> PhyAccessor = AccessTools.FieldRefAccess<M2Mover, M2Phys>("Phy");

        private double _nextAttackTime;

        internal static ModuleKillAura Instance => _instance;

        public static TargetTracker TargetTracker { get; } = new TargetTracker();

        public override void Initialize()
        {
            // Keep registration idempotent if the module manager is reinitialized.
            TargetTracker.TargetChanged -= OnTargetChanged;
            TargetTracker.TargetChanged += OnTargetChanged;
        }

        public override void Enable()
        {
            _instance = this;
            _nextAttackTime = 0.0;

            if (RunPreMethod != null)
            {
                _harmony.Patch(RunPreMethod,
                    prefix: new HarmonyMethod(typeof(ModuleKillAura), nameof(RunPrePrefix)));
            }
            if (RunPunchCheckMethod != null)
            {
                _harmony.Patch(RunPunchCheckMethod,
                    prefix: new HarmonyMethod(typeof(ModuleKillAura), nameof(RunPunchCheckPrefix)));
            }
            if (ExecuteBasicPunchMethod != null)
            {
                _harmony.Patch(ExecuteBasicPunchMethod,
                    prefix: new HarmonyMethod(typeof(ModuleKillAura), nameof(ExecuteBasicPunchPrefix)));
            }
            if (RefineMoveKeyMethod != null)
            {
                _harmony.Patch(RefineMoveKeyMethod,
                    postfix: new HarmonyMethod(typeof(ModuleKillAura), nameof(StrictMoveFixPostfix)));
            }
        }

        public override void Disable()
        {
            _harmony.UnpatchAll(_harmony.Id);
            _instance = null;
            _nextAttackTime = 0.0;
            TargetTracker.ClearTarget();
        }

        private static void RunPrePrefix(PR __instance)
        {
            ModuleKillAura module = _instance;
            if (module == null || !ReferenceEquals(__instance, GameNelM2DBase.PlayerNoel)) return;

            try
            {
                TargetTracker.Update(__instance, module.ScanRange.Get(), module.Priority.Get(), module.IsAllowedTarget);
            }
            catch (Exception ex)
            {
                Log.Error("[KillAura] error while updating target", ex);
                TargetTracker.ClearTarget();
            }
        }

        private bool IsAllowedTarget(M2Mover target)
        {
            bool typeAllowed;
            if (target is NelEnemy)
                typeAllowed = TargetEnemies.Get();
            else if (target is m2d.M2Attackable)
                typeAllowed = TargetAttackables.Get();
            else
                typeAllowed = TargetMovers.Get();

            return typeAllowed && TargetSelector.MatchesClassFilter(
                target, ClassFilterMode.Get(), TargetClassPatterns.Items);
        }

        private static void OnTargetChanged(object sender, TargetChangedEventArgs eventArgs)
        {
            CombatManager.ReportTarget(eventArgs.Target);
        }

        private static void RunPunchCheckPrefix(M2PrSkill __instance, float TS)
        {
            ModuleKillAura module = _instance;
            if (module == null) return;

            try
            {
                module.ProcessAttack(__instance, TS);
            }
            catch (Exception ex)
            {
                Log.Error("[KillAura] error in runPunchCheck prefix", ex);
            }
        }

        private void ProcessAttack(M2PrSkill skill, float ts)
        {
            if (ts <= 0f || !IsLocalPlayerSkill(skill)) return;

            PR pr = skill.Pr;
            if (pr == null || !pr.is_alive || pr.isMoveScriptActive(false) || !pr.isNormalState()) return;
            if (!AllowAirAttack.Get() && !pr.hasFoot()) return;
            if (skill.magic_t != 0f || PunchDeclineAccessor(skill) > 0) return;
            if (pr.isBurstAllocState() && IsMagicHeld(skill)) return;

            MagicItem heldMagic = CurMgAccessor(skill);
            if (!AllowMagicShotgun.Get() && heldMagic != null && !heldMagic.killed) return;

            M2Mover target = TargetTracker.CurrentTarget;
            if (!TargetSelector.IsValidTarget(target)) return;

            float dx = target.x - pr.x;
            float dy = target.y - pr.y;
            float range = GetEffectiveRange(pr);
            if (dx * dx + dy * dy > range * range) return;

            double now = Now();
            if (now < _nextAttackTime) return;

            skill.punch_t = -0.0001f;
            ScheduleNextAttack(now);
        }

        private static void ExecuteBasicPunchPrefix(M2PrSkill __instance)
        {
            if (_instance == null || !IsLocalPlayerSkill(__instance)) return;

            M2Mover target = TargetTracker.CurrentTarget;
            if (!TargetSelector.IsValidTarget(target)) return;

            PR pr = __instance.Pr;
            pr.setAim(target.x >= pr.x ? AIM.R : AIM.L, false);
        }

        [HarmonyPriority(HarmonyLib.Priority.Last)]
        private static void StrictMoveFixPostfix(M2MoverPr __instance)
        {
            ModuleKillAura module = _instance;
            if (module == null || module.MoveFix.Get() != KillAuraMoveFixMode.Strict) return;
            if (__instance is not PR pr || !ReferenceEquals(pr, GameNelM2DBase.PlayerNoel)) return;
            if (!pr.is_alive || pr.isMoveScriptActive(false) || !pr.isNormalState()) return;

            bool left = pr.isLO(0, false);
            bool right = pr.isRO(0, false);
            if (left == right) return;

            M2Mover target = TargetTracker.CurrentTarget;
            if (!TargetSelector.IsValidTarget(target)) return;

            int aimDirection = target.x >= pr.x ? 1 : -1;
            int inputDirection = right ? 1 : -1;
            float currentSpeed = PhyAccessor(pr).walk_xspeed;
            if (aimDirection == inputDirection &&
                (currentSpeed == 0f || Math.Sign(currentSpeed) == aimDirection)) return;

            float speed = (float)CalcWalkSpeedMethod.Invoke(pr, new object[] { aimDirection });
            PhyAccessor(pr).walk_xspeed = speed;
            pr.setAim(aimDirection > 0 ? AIM.R : AIM.L, false);
        }

        internal float GetEffectiveRange(PR pr)
        {
            float range = ManualRange.Get();
            if (RangeMode.Get() == KillAuraRangeMode.Auto && pr?.Skill != null)
            {
                try
                {
                    M2PrSkill skill = pr.Skill;
                    float caneRatio = skill.CaneStat.reach_ratio();
                    if (!float.IsNaN(caneRatio) && !float.IsInfinity(caneRatio) && caneRatio > 0f)
                    {
                        bool longReach = !skill.cane_itemdropped && pr.getEH(ENHA.EH.long_reach);
                        range = pr.hasFoot()
                            ? 0.45f + 0.75f * caneRatio * (longReach ? 2.4f : 1f)
                            : 0.74f + caneRatio * ((longReach ? 1.8f : 0.75f) + 0.6f);
                    }
                }
                catch
                {
                    range = ManualRange.Get();
                }
            }

            return Math.Max(0.1f, range + RangeOffset.Get());
        }

        private void ScheduleNextAttack(double now)
        {
            double min = MinCps.Get();
            double max = MaxCps.Get();
            double low = Math.Min(min, max);
            double high = Math.Max(min, max);
            double cps = low + _random.NextDouble() * (high - low);
            _nextAttackTime = now + 1.0 / Math.Max(0.1, cps);
        }

        private static double Now() => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

        private static bool IsLocalPlayerSkill(M2PrSkill skill)
        {
            return skill != null && ReferenceEquals(skill.Pr, GameNelM2DBase.PlayerNoel);
        }

        private static bool IsMagicHeld(M2PrSkill skill)
        {
            try
            {
                return IsMagicOMethod != null && (bool)IsMagicOMethod.Invoke(skill, null);
            }
            catch
            {
                return false;
            }
        }
    }
}
