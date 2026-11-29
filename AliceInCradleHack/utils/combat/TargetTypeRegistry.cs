using AliceInCradleHack.utils.client;
using m2d;
using nel;
using System;
using System.Collections.Generic;
using System.Linq;
using GameNelM2DBase = AliceInCradleHack.utils.game.NelM2DBase;

namespace AliceInCradleHack.utils.combat
{
    /// <summary>
    /// Runtime-extensible target type catalog used by Combat and Visual selections.
    /// Plugins should use namespaced IDs to avoid collisions.
    /// </summary>
    public static class TargetTypeRegistry
    {
        public const string EnemyId = "Enemy";
        public const string AttackableId = "Attackable";
        public const string MoverId = "Mover";
        public const string DeadId = "Dead";
        public const string SelfId = "Self";

        private static readonly Dictionary<string, TargetType> _types = new(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> _order = new();
        private static readonly HashSet<string> _builtInIds = new(StringComparer.OrdinalIgnoreCase);

        static TargetTypeRegistry()
        {
            RegisterBuiltIn(new TargetType(EnemyId, "Enemy", target => target is NelEnemy,
                "Native enemies and their subclasses."));
            RegisterBuiltIn(new TargetType(AttackableId, "Attackable",
                target => target is M2Attackable && !(target is NelEnemy) && !(target is PR),
                "Non-enemy, non-player attackable movers."));
            RegisterBuiltIn(new TargetType(MoverId, "Mover",
                target => !(target is M2Attackable) && !(target is PR),
                "Regular movers without attackable health."));
            RegisterBuiltIn(new TargetType(DeadId, "Dead", TargetSelector.IsDeadTarget,
                "Allow dead targets which have not been destroyed.", TargetTypeKind.Modifier));
            RegisterBuiltIn(new TargetType(SelfId, "Self",
                target => ReferenceEquals(target, GameNelM2DBase.PlayerNoel),
                "The local player.", supportsCombat: false));
        }

        public static event Action TypesChanged;

        public static IReadOnlyList<TargetType> Types
        {
            get
            {
                lock (_order) return _order.Select(id => _types[id]).ToArray();
            }
        }

        public static bool Register(TargetType type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            lock (_order)
            {
                if (_types.ContainsKey(type.Id)) return false;
                _types.Add(type.Id, type);
                _order.Add(type.Id);
            }
            TypesChanged?.Invoke();
            return true;
        }

        public static bool Unregister(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            lock (_order)
            {
                if (_builtInIds.Contains(id) || !_types.Remove(id)) return false;
                _order.RemoveAll(existing => string.Equals(existing, id, StringComparison.OrdinalIgnoreCase));
            }
            TypesChanged?.Invoke();
            return true;
        }

        public static TargetType Get(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            lock (_order) return _types.TryGetValue(id, out TargetType type) ? type : null;
        }

        public static IReadOnlyList<TargetType> GetTypes(TargetSelectionScope scope)
        {
            lock (_order)
            {
                return _order.Select(id => _types[id])
                    .Where(type => scope == TargetSelectionScope.Combat ? type.SupportsCombat : type.SupportsVisual)
                    .ToArray();
            }
        }

        private static void RegisterBuiltIn(TargetType type)
        {
            _builtInIds.Add(type.Id);
            if (!Register(type)) Log.Warn($"Duplicate built-in target type '{type.Id}'.");
        }
    }
}
