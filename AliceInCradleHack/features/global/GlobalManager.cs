using AliceInCradleHack.config;
using System;

namespace AliceInCradleHack.features.global
{
    /// <summary>
    /// Owns the root config for settings shared across modules.
    /// </summary>
    public sealed class GlobalManager : IClientComponent
    {
        private static readonly Lazy<GlobalManager> _lazyInstance = new(() => new GlobalManager());
        public static GlobalManager Instance => _lazyInstance.Value;

        private bool _initialized;

        private GlobalManager() { }

        public Config Settings { get; } = new("Settings", "Global client settings.");

        public void Initialize()
        {
            if (_initialized) return;
            ConfigSystem.Root(Settings);
            GlobalSettingsTarget.Initialize(Settings);
            GlobalSettingsAppearance.Initialize(Settings);
            _initialized = true;
        }

        public void Dispose()
        {
            _initialized = false;
        }
    }
}
