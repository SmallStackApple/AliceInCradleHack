using AliceInCradleHack.config;
using AliceInCradleHack.hud.components;
using AliceInCradleHack.utils.client;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Text;

namespace AliceInCradleHack.hud
{
    /// <summary>
    /// One-time migration of the legacy TargetHud / Hypixel module configs into the new
    /// Hud component tree. Runs only when no hud.json exists yet; failures fall back to
    /// component defaults (which match the old default layout).
    /// </summary>
    public static class HudLegacyMigration
    {
        public static void Apply(Config hudConfig)
        {
            try
            {
                if (File.Exists(hudConfig.JsonFile)) return;
            }
            catch (Exception ex)
            {
                Log.Warn($"HUD legacy migration skipped: {ex.Message}");
                return;
            }

            MigrateTargetHud();
            MigrateHypixel();
        }

        private static void MigrateTargetHud()
        {
            var old = ReadLegacyConfig("targethud");
            if (old == null) return;
            var component = HudManager.Get<TargetHudComponent>();
            if (component == null) return;

            // Legacy: X centered on screen + OffsetX, Y from top + OffsetY.
            component.Alignment.HorizontalOffset.Set(GetFloat(old, "OffsetX", 0f));
            component.Alignment.VerticalOffset.Set(GetFloat(old, "OffsetY", 24f));
            component.Enabled = GetBool(old, "__IsEnabled", false);
            Log.Info("Migrated legacy TargetHud settings into the Hud module.");
        }

        private static void MigrateHypixel()
        {
            var old = ReadLegacyConfig("hypixel");
            if (old == null) return;
            var component = HudManager.Get<HypixelHudComponent>();
            if (component == null) return;

            component.TitleFontSize.Set(GetFloat(old, "TitleFontSize", 48f));
            component.SubtitleFontSize.Set(GetFloat(old, "SubtitleFontSize", 24f));
            component.CountdownInterval.Set(GetFloat(old, "CountdownInterval", 1f));
            component.ResultDuration.Set(GetFloat(old, "ResultDuration", 4f));
            // Legacy: the title stack was centered on the screen center + Offset.
            component.Alignment.VerticalOffset.Set(GetFloat(old, "Offset", 0f));
            component.Enabled = GetBool(old, "__IsEnabled", false);
            Log.Info("Migrated legacy Hypixel settings into the Hud module.");
        }

        private static JObject ReadLegacyConfig(string moduleName)
        {
            try
            {
                string path = Path.Combine(ConfigSystem.ConfigsFolder, moduleName + ".json");
                if (!File.Exists(path)) return null;
                return JObject.Parse(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (Exception ex)
            {
                Log.Warn($"Failed to read legacy config '{moduleName}': {ex.Message}");
                return null;
            }
        }

        private static JToken FindValue(JObject config, string name)
        {
            if (config?["value"] is not JArray values) return null;
            foreach (var element in values)
            {
                if (element is JObject obj &&
                    string.Equals(obj["name"]?.ToString(), name, StringComparison.OrdinalIgnoreCase))
                    return obj["value"];
            }
            return null;
        }

        private static float GetFloat(JObject config, string name, float fallback)
        {
            var token = FindValue(config, name);
            if (token == null) return fallback;
            try { return token.ToObject<float>(); }
            catch { return fallback; }
        }

        private static bool GetBool(JObject config, string name, bool fallback)
        {
            var token = FindValue(config, name);
            if (token == null) return fallback;
            try { return token.ToObject<bool>(); }
            catch { return fallback; }
        }
    }
}
