using AliceInCradleHack.hud;
using AliceInCradleHack.hud.components;
using HarmonyLib;
using m2d;
using nel;

namespace AliceInCradleHack.module.modules.visual.hypixel
{
    /// <summary>
    /// Feeds battle events (summoner start/end, game over) to the HypixelHud component
    /// via Harmony patches. The visual state, timing and settings live in
    /// <see cref="HypixelHudComponent"/> (Hud &gt; HypixelHud); both this module and the
    /// component must be enabled for the battle text to appear.
    /// </summary>
    public class ModuleHypixel : Module
    {
        public ModuleHypixel() : base("Hypixel", "Shows Hypixel-style battle text (3-2-1, VICTORY!, YOU DIED!). Configure it under Hud > HypixelHud.", "Visual")
        {
        }

        private readonly Harmony _harmony = new("aliceincradlehack.modules.visual.hypixel");

        public override void Enable()
        {
            _harmony.Patch(
                original: AccessTools.Method(typeof(M2LpSummon), nameof(M2LpSummon.openSummoner), new[] { typeof(M2Mover), typeof(IM2ManaWeedHitable), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(ModuleHypixel), nameof(OpenSummonerPrefix))
            );
            _harmony.Patch(
                original: AccessTools.Method(typeof(M2LpSummon), nameof(M2LpSummon.closeSummoner), new[] { typeof(bool), typeof(bool).MakeByRefType() }),
                postfix: new HarmonyMethod(typeof(ModuleHypixel), nameof(CloseSummonerPostfix))
            );
            _harmony.Patch(
                original: AccessTools.Method(typeof(GAMEOVER), nameof(GAMEOVER.activate), new[] { typeof(bool) }),
                prefix: new HarmonyMethod(typeof(ModuleHypixel), nameof(GameOverPrefix))
            );
        }

        public override void Disable()
        {
            _harmony.UnpatchAll(_harmony.Id);
            HudManager.Get<HypixelHudComponent>()?.Clear();
        }

        private static void OpenSummonerPrefix()
        {
            HudManager.Get<HypixelHudComponent>()?.OnBattleStart();
        }

        private static void CloseSummonerPostfix(bool defeated)
        {
            var component = HudManager.Get<HypixelHudComponent>();
            if (component == null) return;
            if (defeated)
            {
                component.OnVictory();
            }
            else
            {
                component.OnBattleEnd();
            }
        }

        private static void GameOverPrefix()
        {
            HudManager.Get<HypixelHudComponent>()?.OnDefeat();
        }
    }
}
