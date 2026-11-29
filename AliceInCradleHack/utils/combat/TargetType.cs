using AliceInCradleHack.utils.client;
using m2d;
using System;

namespace AliceInCradleHack.utils.combat
{
    public enum TargetTypeKind
    {
        Category,
        Modifier
    }

    /// <summary>
    /// A dynamically registered target category or state modifier.
    /// </summary>
    public sealed class TargetType
    {
        private readonly Func<M2Mover, bool> _matcher;
        private bool _matchFailed;

        public TargetType(string id, string displayName, Func<M2Mover, bool> matcher,
            string description = null, TargetTypeKind kind = TargetTypeKind.Category,
            bool supportsCombat = true, bool supportsVisual = true)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Target type ID is required.", nameof(id));
            if (string.IsNullOrWhiteSpace(displayName)) throw new ArgumentException("Target type display name is required.", nameof(displayName));
            Id = id.Trim();
            DisplayName = displayName.Trim();
            Description = description ?? "";
            _matcher = matcher ?? throw new ArgumentNullException(nameof(matcher));
            Kind = kind;
            SupportsCombat = supportsCombat;
            SupportsVisual = supportsVisual;
        }

        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public TargetTypeKind Kind { get; }
        public bool SupportsCombat { get; }
        public bool SupportsVisual { get; }

        public bool Matches(M2Mover target)
        {
            if (_matchFailed) return false;
            try
            {
                return _matcher(target);
            }
            catch (Exception ex)
            {
                _matchFailed = true;
                Log.Error($"Target type '{Id}' matcher failed; the type has been disabled.", ex);
                return false;
            }
        }
    }
}
