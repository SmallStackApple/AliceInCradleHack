using AliceInCradleHack.config;
using AliceInCradleHack.utils.client;
using AliceInCradleHack.utils.game;
using HarmonyLib;
using nel;
using System;
using GameNelM2DBase = AliceInCradleHack.utils.game.NelM2DBase;

namespace AliceInCradleHack.module.modules.combat.target
{
    public enum TargetPriority
    {
        Health,
        Distance
    }

    /// <summary>
    /// Shared enemy selection for combat modules, with an optional target HUD.
    /// </summary>
    public class ModuleTarget : Module
    {
        public ModuleTarget() : base("Target", "Selects a shared combat target and displays its health and distance.", "Combat")
        {
        }

        public readonly EnumChoiceValue<TargetPriority> Priority = new(TargetPriority.Health, "Primary target sorting rule.");
        public readonly RangedValue<float> ScanRange = new(8f, 0.5f, 30f, "", "Maximum target search distance.");

        [SettingGroup("Hud", "Target information overlay.")]
        public readonly Value<bool> ShowHud = new(true, "Show information about the current target.");

        [SettingGroup("Hud")]
        public readonly RangedValue<float> OffsetX = new(0f, -2000f, 2000f, "px", "Horizontal HUD offset from the screen center.");

        [SettingGroup("Hud")]
        public readonly RangedValue<float> OffsetY = new(24f, -2000f, 2000f, "px", "Vertical HUD offset from the top of the screen.");

        private readonly Harmony _harmony = new("aliceincradlehack.modules.combat.target");

        private static ModuleTarget _instance;

        public static NelEnemy CurrentTarget { get; private set; }
        public static bool Running => _instance != null;

        public override void Initialize()
        {
            ShowHud.OnChanged(_ => ApplyHudSettings());
            OffsetX.OnChanged(_ => ApplyHudSettings());
            OffsetY.OnChanged(_ => ApplyHudSettings());
            ApplyHudSettings();
        }

        public override void Enable()
        {
            _instance = this;
            TargetHud.EnsureCreated();
            ApplyHudSettings();

            _harmony.Patch(
                AccessTools.Method(typeof(PR), nameof(PR.runPre)),
                prefix: new HarmonyMethod(typeof(ModuleTarget), nameof(RunPrePrefix))
            );
        }

        public override void Disable()
        {
            _harmony.UnpatchAll(_harmony.Id);
            _instance = null;
            SetTarget(null);
        }

        private void ApplyHudSettings()
        {
            TargetHud.Visible = ShowHud.Get();
            TargetHud.OffsetX = OffsetX.Get();
            TargetHud.OffsetY = OffsetY.Get();
        }

        private static void RunPrePrefix(PR __instance)
        {
            ModuleTarget module = _instance;
            if (module == null || !ReferenceEquals(__instance, GameNelM2DBase.PlayerNoel)) return;

            try
            {
                module.UpdateTarget(__instance);
            }
            catch (Exception ex)
            {
                Log.Error("[Target] error while updating target", ex);
                SetTarget(null);
            }
        }

        private void UpdateTarget(PR pr)
        {
            if (pr == null || !pr.is_alive || pr.Mp == null)
            {
                SetTarget(null);
                return;
            }

            var movers = pr.Mp.getVectorMover();
            if (movers == null)
            {
                SetTarget(null);
                return;
            }

            float maxDistanceSq = ScanRange.Get() * ScanRange.Get();
            NelEnemy best = null;
            float bestDistanceSq = float.PositiveInfinity;
            int bestHealth = int.MaxValue;

            foreach (var mover in movers)
            {
                if (mover is not NelEnemy enemy || !IsValidTarget(enemy)) continue;

                float dx = enemy.x - pr.x;
                float dy = enemy.y - pr.y;
                float distanceSq = dx * dx + dy * dy;
                if (distanceSq > maxDistanceSq) continue;

                int health = M2Attackable.GetHp(enemy);
                if (health == 0) continue;
                if (health < 0) health = int.MaxValue;

                bool better = Priority.Get() == TargetPriority.Distance
                    ? distanceSq < bestDistanceSq
                    : health < bestHealth || health == bestHealth && distanceSq < bestDistanceSq;

                if (!better) continue;
                best = enemy;
                bestDistanceSq = distanceSq;
                bestHealth = health;
            }

            SetTarget(best);
        }

        internal static bool IsValidTarget(NelEnemy enemy)
        {
            return enemy != null && !enemy.destructed && enemy.is_alive;
        }

        private static void SetTarget(NelEnemy target)
        {
            CurrentTarget = target;
            TargetHud.Target = target;
        }
    }
}
