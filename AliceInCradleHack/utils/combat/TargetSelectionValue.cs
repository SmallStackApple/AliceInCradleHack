using AliceInCradleHack.config;
using AliceInCradleHack.utils.client;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace AliceInCradleHack.utils.combat
{
    public enum TargetSelectionScope
    {
        Combat,
        Visual
    }

    /// <summary>
    /// A dynamic multi-choice value whose choices come from TargetTypeRegistry.
    /// Unknown saved IDs are preserved so temporarily unloaded plugins do not lose settings.
    /// </summary>
    public sealed class TargetSelectionValue : Value<HashSet<string>>
    {
        public TargetSelectionValue(string name, TargetSelectionScope scope,
            IEnumerable<string> defaultValue = null, string description = null)
            : base(name, Normalize(defaultValue), description, AliceInCradleHack.config.ValueType.MultiChoice)
        {
            Scope = scope;
        }

        public TargetSelectionScope Scope { get; }

        public IReadOnlyCollection<string> Items => _inner;

        public IReadOnlyList<string> Choices
        {
            get
            {
                var choices = TargetTypeRegistry.GetTypes(Scope).Select(type => type.Id).ToList();
                var known = new HashSet<string>(choices, StringComparer.OrdinalIgnoreCase);
                foreach (string selected in _inner.OrderBy(id => id, StringComparer.OrdinalIgnoreCase))
                    if (known.Add(selected)) choices.Add(selected);
                return choices;
            }
        }

        public bool Contains(string id) => id != null && _inner.Contains(id);

        public bool Toggle(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            var copy = new HashSet<string>(_inner, StringComparer.OrdinalIgnoreCase);
            bool enabled = copy.Add(id);
            if (!enabled) copy.Remove(id);
            Set(copy);
            return enabled;
        }

        public string GetChoiceDisplayName(string id)
        {
            TargetType type = TargetTypeRegistry.Get(id);
            return type == null ? id + " (Missing)" : type.DisplayName;
        }

        public override bool SetByString(string value)
        {
            Set(Normalize((value ?? "").Split(new[] { ',', ';', '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries)));
            return true;
        }

        public override bool SetValueObject(object value)
        {
            if (value is string text) return SetByString(text);
            if (value is IEnumerable<string> strings)
            {
                Set(Normalize(strings));
                return true;
            }
            if (value is IEnumerable values)
            {
                Set(Normalize(values.Cast<object>().Select(item => item?.ToString())));
                return true;
            }
            return base.SetValueObject(value);
        }

        public override JObject ToJToken() => new JObject
        {
            ["name"] = Name,
            ["value"] = new JArray(_inner.OrderBy(id => id, StringComparer.OrdinalIgnoreCase))
        };

        public override void FromJToken(JObject obj)
        {
            if (obj == null || !(obj["value"] is JArray array)) return;
            try
            {
                Set(Normalize(array.Values<string>()));
            }
            catch (Exception ex)
            {
                Log.Error($"Failed to deserialize target selection '{GetPath()}'", ex);
            }
        }

        private static HashSet<string> Normalize(IEnumerable<string> values)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (values == null) return result;
            foreach (string value in values)
                if (!string.IsNullOrWhiteSpace(value)) result.Add(value.Trim());
            return result;
        }
    }
}
