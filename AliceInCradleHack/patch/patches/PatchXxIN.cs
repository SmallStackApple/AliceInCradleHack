using AliceInCradleHack.events;
using AliceInCradleHack.utils.client;
using HarmonyLib;
using System;
using UnityEngine;

namespace AliceInCradleHack.patch.patches
{
    public class PatchXxIN : Patch
    {
        public override void Apply()
        {
            _harmony.Patch(
                original: AccessTools.Method(typeof(XX.IN), "Update"),
                prefix: new HarmonyMethod(typeof(PatchXxIN), nameof(UpdatePrefix)),
                postfix: new HarmonyMethod(typeof(PatchXxIN), nameof(UpdatePostfix))
            );

            // While an interactive overlay GUI (ClickGUI, HUD designer) holds the
            // input lock, mouse clicks/wheel must not reach the game.
            PatchMouseQuery("isMousePushDown", new[] { typeof(int) });
            PatchMouseQuery("isMouseUp", Type.EmptyTypes);
            PatchMouseQuery("isMouseUp", new[] { typeof(int) });
            PatchMouseWheel();
        }

        public override void Remove()
        {
            _harmony.UnpatchAll(_harmony.Id);
        }

        private void PatchMouseQuery(string methodName, Type[] parameters)
        {
            var original = AccessTools.Method(typeof(XX.IN), methodName, parameters);
            if (original == null)
            {
                Log.Warn($"XX.IN.{methodName} not found, ClickGUI mouse blocking for it is disabled");
                return;
            }
            _harmony.Patch(original, prefix: new HarmonyMethod(typeof(PatchXxIN), nameof(MouseQueryPrefix)));
        }

        private void PatchMouseWheel()
        {
            var original = AccessTools.Method(typeof(XX.IN), "getMouseWheelMergedSR");
            if (original == null) return;
            _harmony.Patch(original, prefix: new HarmonyMethod(typeof(PatchXxIN), nameof(MouseWheelPrefix)));
        }

        private static void UpdatePrefix(object __instance)
        {
            XxINEvents.PreUpdate(__instance);
        }

        private static void UpdatePostfix(object __instance)
        {
            XxINEvents.PostUpdate(__instance);
        }

        private static bool MouseQueryPrefix(ref bool __result)
        {
            if (!GuiInputLock.IsBlocked) return true;
            __result = false;
            return false;
        }

        private static bool MouseWheelPrefix(ref Vector2 __result)
        {
            if (!GuiInputLock.IsBlocked) return true;
            __result = Vector2.zero;
            return false;
        }
    }
}
