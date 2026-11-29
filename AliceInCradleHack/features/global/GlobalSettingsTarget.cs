using AliceInCradleHack.config;
using AliceInCradleHack.config.group;
using AliceInCradleHack.utils.combat;

namespace AliceInCradleHack.features.global
{
    /// <summary>
    /// Global target categories shared by combat and visual features.
    /// </summary>
    public static class GlobalSettingsTarget
    {
        public static TargetSelectionValue Combat { get; } = new(
            "Combat", TargetSelectionScope.Combat,
            new[] { TargetTypeRegistry.EnemyId, TargetTypeRegistry.AttackableId },
            "Target types which combat modules may select.");

        public static TargetSelectionValue Visual { get; } = new(
            "Visual", TargetSelectionScope.Visual,
            new[] { TargetTypeRegistry.EnemyId, TargetTypeRegistry.AttackableId, TargetTypeRegistry.MoverId },
            "Target types which visual modules may display.");

        internal static void Initialize(Config settings)
        {
            if (settings.GetNodeByPath("Targets") != null) return;
            var targets = new ValueGroup("Targets", "Global combat and visual target types.");
            targets.Add(Combat);
            targets.Add(Visual);
            settings.Add(targets);
        }
    }
}
