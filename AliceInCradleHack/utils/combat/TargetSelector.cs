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
    /// Shared target filtering and selection for any mover, including non-enemy
    /// attackables and regular movers without health.
    /// </summary>
    public static class TargetSelector
    {
        public static M2Mover SelectTarget(PR pr, float scanRange, TargetPriority priority,
            Func<M2Mover, bool> targetFilter = null)
        {
            if (pr == null || !pr.is_alive || pr.Mp == null) return null;

            var movers = pr.Mp.getVectorMover();
            if (movers == null) return null;

            targetFilter = targetFilter ?? IsDefaultTarget;
            float maxDistanceSq = Math.Max(0f, scanRange) * Math.Max(0f, scanRange);
            M2Mover best = null;
            float bestDistanceSq = float.PositiveInfinity;
            int bestHealth = int.MaxValue;

            foreach (M2Mover mover in movers)
            {
                if (!IsValidTarget(mover) || !targetFilter(mover)) continue;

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

        public static bool IsValidTarget(M2Mover target)
        {
            if (target == null || target.destructed || ReferenceEquals(target, GameNelM2DBase.PlayerNoel))
                return false;

            // Custom attackables do not necessarily mirror their HP locally, so only
            // native enemies use their local alive state as a hard requirement.
            return !(target is NelEnemy enemy) || enemy.is_alive;
        }

        public static bool IsDefaultTarget(M2Mover target)
        {
            return target is NelEnemy || target is M2Attackable;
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
