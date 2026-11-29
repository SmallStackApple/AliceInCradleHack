using AliceInCradleHack.features.global;
using m2d;
using nel;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using GameM2Attackable = AliceInCradleHack.utils.game.M2Attackable;
using GameNelM2DBase = AliceInCradleHack.utils.game.NelM2DBase;

namespace AliceInCradleHack.utils.combat
{
    public enum TargetPriority
    {
        Health,
        Distance
    }

    public enum TargetFilterMode
    {
        Disabled,
        Whitelist,
        Blacklist
    }

    /// <summary>
    /// Shared target filtering and selection backed by the global dynamic type registry.
    /// </summary>
    public static class TargetSelector
    {
        public static M2Mover SelectTarget(PR pr, float scanRange, TargetPriority priority,
            Func<M2Mover, bool> targetFilter = null)
        {
            if (pr == null || !pr.is_alive || pr.Mp == null) return null;

            var movers = pr.Mp.getVectorMover();
            if (movers == null) return null;

            float maxDistanceSq = Math.Max(0f, scanRange) * Math.Max(0f, scanRange);
            M2Mover best = null;
            float bestDistanceSq = float.PositiveInfinity;
            int bestHealth = int.MaxValue;

            foreach (M2Mover mover in movers)
            {
                if (!ShouldBeAttacked(mover) || targetFilter != null && !targetFilter(mover)) continue;

                float dx = mover.x - pr.x;
                float dy = mover.y - pr.y;
                float distanceSq = dx * dx + dy * dy;
                if (distanceSq > maxDistanceSq) continue;

                int health = GetHealthForPriority(mover);
                bool better = priority == TargetPriority.Distance
                    ? distanceSq < bestDistanceSq
                    : health < bestHealth || health == bestHealth && distanceSq < bestDistanceSq;

                if (!better) continue;
                best = mover;
                bestDistanceSq = distanceSq;
                bestHealth = health;
            }

            return best;
        }

        public static bool ShouldBeAttacked(M2Mover target)
        {
            return ShouldBeTargeted(target, GlobalSettingsTarget.Combat, TargetSelectionScope.Combat);
        }

        public static bool ShouldBeShown(M2Mover target)
        {
            return ShouldBeTargeted(target, GlobalSettingsTarget.Visual, TargetSelectionScope.Visual);
        }

        /// <summary>
        /// Structural validity for explicit targets. Automatic selection additionally
        /// applies the global Combat and Visual filters.
        /// </summary>
        public static bool IsValidTarget(M2Mover target)
        {
            return target != null && !target.destructed &&
                   !ReferenceEquals(target, GameNelM2DBase.PlayerNoel) && !IsDeadTarget(target);
        }

        public static bool IsDeadTarget(M2Mover target)
        {
            if (target is NelEnemy enemy) return !enemy.is_alive;
            if (target is PR pr) return !pr.is_alive;
            return false;
        }

        public static TargetType GetDisplayedType(M2Mover target,
            TargetSelectionScope scope = TargetSelectionScope.Visual)
        {
            TargetSelectionValue selection = scope == TargetSelectionScope.Combat
                ? GlobalSettingsTarget.Combat
                : GlobalSettingsTarget.Visual;
            if (!ShouldBeTargeted(target, selection, scope)) return null;

            foreach (TargetType type in TargetTypeRegistry.GetTypes(scope))
            {
                if (type.Kind == TargetTypeKind.Category && selection.Contains(type.Id) && type.Matches(target))
                    return type;
            }
            return null;
        }

        private static bool ShouldBeTargeted(M2Mover target, TargetSelectionValue selection,
            TargetSelectionScope scope)
        {
            if (target == null || target.destructed || selection == null) return false;
            if (IsDeadTarget(target) && !selection.Contains(TargetTypeRegistry.DeadId)) return false;

            foreach (TargetType type in TargetTypeRegistry.GetTypes(scope))
            {
                if (type.Kind == TargetTypeKind.Category && selection.Contains(type.Id) && type.Matches(target))
                    return true;
            }
            return false;
        }

        public static int GetHealthForPriority(M2Mover target)
        {
            if (!(target is M2Attackable attackable)) return int.MaxValue;
            int health = GameM2Attackable.GetHp(attackable);
            return health > 0 ? health : int.MaxValue;
        }

        public static bool TryGetHealth(M2Mover target, out int health, out int maxHealth)
        {
            health = 0;
            maxHealth = 0;
            if (!(target is M2Attackable attackable)) return false;

            int current = GameM2Attackable.GetHp(attackable);
            int maximum = GameM2Attackable.GetMaxHp(attackable);
            if (current <= 0 || maximum <= 0) return false;

            health = current;
            maxHealth = maximum;
            return true;
        }

        public static bool MatchesClassFilter(M2Mover target, TargetFilterMode mode,
            IEnumerable<string> patterns)
        {
            if (mode == TargetFilterMode.Disabled) return true;
            if (target == null) return false;

            bool matches = false;
            if (patterns != null)
            {
                Type type = target.GetType();
                string typeName = type.Name;
                string fullName = type.FullName;
                foreach (string pattern in patterns)
                {
                    if (WildcardMatches(typeName, pattern) || WildcardMatches(fullName, pattern))
                    {
                        matches = true;
                        break;
                    }
                }
            }

            return mode == TargetFilterMode.Whitelist ? matches : !matches;
        }

        private static bool WildcardMatches(string value, string pattern)
        {
            if (string.IsNullOrEmpty(value) || string.IsNullOrEmpty(pattern)) return false;
            string regex = "^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$";
            return Regex.IsMatch(value, regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
    }
}
