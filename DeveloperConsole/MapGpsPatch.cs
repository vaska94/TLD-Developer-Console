using System.Runtime.CompilerServices;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace DeveloperConsole {

    /// <summary>
    /// Makes Hinterland's own "map_enablegps" console command visible again.
    ///
    /// The command sets Panel_Map.s_ForceShowPlayerIcon, but since TLD 2.5x the player icon's UISprite asks
    /// its atlas for "ico_map_directional", a sprite that atlas no longer contains, so the arrow never shows.
    /// This postfix re-links the sprite to a loaded atlas that still has it (falling back to any directional
    /// or map-arrow sprite), draws it on top in green, and tracks the player each frame while the current
    /// outdoor region's map is shown. Everything is put back when the arrow is hidden.
    ///
    /// Ported from "DeveloperConsole GPS Repair 0.4.0-beta" (MIT, see THIRD-PARTY-NOTICES.md).
    /// </summary>
    [HarmonyPatch(typeof(Panel_Map), nameof(Panel_Map.Update))]
    internal static class MapGpsPatch {

        private const string ArrowSpriteName = "ico_map_directional";
        private const int ArrowSize = 24;
        private static readonly Color ArrowColor = new Color(0.1f, 1f, 0.1f, 1f);

        private static bool disabled;
        private static bool repairChecked;
        private static string lastState;

        // The sprite we modified and its original settings, restored whenever the arrow is hidden.
        private static UISprite bound;
        private static UIAtlas originalAtlas;
        private static string originalSpriteName;
        private static Color originalColor;
        private static int originalDepth, originalWidth, originalHeight;
        private static Vector3 originalScale;
        private static bool originalEnabled;

        private static void Postfix(Panel_Map __instance) {
            if (disabled) return;

            try {
                if (!repairChecked) {
                    bool? needsRepair = NeedsRepair(__instance);
                    if (needsRepair == null) return;   // player icon not available yet
                    repairChecked = true;
                    if (!needsRepair.Value) {
                        disabled = true;
                        MelonLogger.Msg("GPS arrow: the game's own map arrow is intact in this build, no repair needed.");
                        return;
                    }
                }
                UpdateArrow(__instance);
            } catch (Exception ex) {
                disabled = true;
                try { Restore(); } catch (Exception) { }
                if (ConsoleBootstrap.IsMissingApi(ex)) {
                    MelonLogger.Warning($"GPS arrow is not available in this game build: {ex.Message}");
                } else {
                    MelonLogger.Error($"GPS arrow disabled for this session: {ex}");
                }
            }
        }

        /// <summary>
        /// Whether the player icon's sprite fails to resolve in its atlas (the bug this patch fixes).
        /// Null while the icon does not exist yet. Builds where the sprite is fine (e.g. the Wintermute
        /// story builds) need nothing from this patch.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool? NeedsRepair(Panel_Map map) {
            Transform icon = map.m_PlayerIcon;
            if (icon == null) return null;
            UISprite sprite = icon.GetComponent<UISprite>();
            if (sprite == null) return false;
            return sprite.GetAtlasSprite() == null;
        }

        // Kept out of Postfix (and not inlined) so that a game build lacking one of these members
        // raises a catchable exception at the call above instead of breaking the patched Update.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void UpdateArrow(Panel_Map __instance) {
            {
                if (!__instance.IsEnabled()) {
                    Restore();
                    return;
                }
                if (!Panel_Map.s_ForceShowPlayerIcon) {
                    Restore();
                    SetState("off");
                    return;
                }

                Transform icon = __instance.m_PlayerIcon;
                Transform player = GameManager.GetPlayerTransform();
                Weather weather = GameManager.GetWeatherComponent();
                if (icon == null || player == null || weather == null) {
                    Restore();
                    SetState("waiting for the player and map to be ready");
                    return;
                }
                if (weather.IsIndoorEnvironment() || __instance.IsWorldMapActive()) {
                    Restore();
                    SetState("hidden indoors and on the world map");
                    return;
                }
                if (__instance.GetIndexOfCurrentScene() != __instance.m_RegionSelectedIndex) {
                    Restore();
                    SetState("hidden while another region's map is shown");
                    return;
                }

                string mapName = __instance.GetMapNameOfCurrentScene();
                if (string.IsNullOrEmpty(mapName)) {
                    Restore();
                    SetState("no map for the current scene");
                    return;
                }

                UISprite sprite = icon.GetComponent<UISprite>();
                if (sprite == null) throw new Exception("the player icon has no UISprite component");

                if (bound == null || bound.Pointer != sprite.Pointer) {
                    Restore();
                    Bind(__instance, sprite);
                }

                icon.localPosition = __instance.WorldPositionToMapPosition(mapName, player.position);
                icon.localRotation = __instance.WorldRotationToMapRotation(mapName, player.rotation);
                icon.gameObject.SetActive(true);
                SetState("tracking the player on " + mapName);
            }
        }

        private static void Bind(Panel_Map map, UISprite sprite) {
            bound = sprite;
            originalAtlas = sprite.atlas;
            originalSpriteName = sprite.spriteName;
            originalColor = sprite.color;
            originalDepth = sprite.depth;
            originalWidth = sprite.width;
            originalHeight = sprite.height;
            originalScale = sprite.transform.localScale;
            originalEnabled = sprite.enabled;

            if (sprite.GetAtlasSprite() == null) RepairAtlas(sprite);
            if (sprite.GetAtlasSprite() == null) throw new Exception("no loaded UI atlas contains a usable player arrow sprite");

            // Draw above every other widget on the map panel.
            int highest = originalDepth;
            foreach (UIWidget widget in map.GetComponentsInChildren<UIWidget>(true)) {
                if (widget.depth > highest && widget.depth < 29000) highest = widget.depth;
            }
            sprite.depth = highest + 10;
            sprite.width = ArrowSize;
            sprite.height = ArrowSize;
            sprite.color = ArrowColor;
            sprite.transform.localScale = Vector3.one;
            sprite.enabled = true;
        }

        private static void RepairAtlas(UISprite sprite) {
            string wanted = string.IsNullOrEmpty(sprite.spriteName) ? ArrowSpriteName : sprite.spriteName;
            var atlases = Resources.FindObjectsOfTypeAll<UIAtlas>();

            // Prefer an atlas that still contains the sprite the icon asks for.
            foreach (UIAtlas atlas in atlases) {
                if (atlas == null || atlas.GetSprite(wanted) == null) continue;
                sprite.atlas = atlas;
                sprite.spriteName = wanted;
                if (sprite.GetAtlasSprite() != null) {
                    MelonLogger.Msg($"GPS arrow sprite '{wanted}' re-linked from atlas '{AtlasName(originalAtlas)}' to '{atlas.name}'.");
                    return;
                }
            }

            // Otherwise use the best available directional / map arrow sprite.
            UIAtlas bestAtlas = null;
            string bestName = null;
            int bestScore = 0;
            foreach (UIAtlas atlas in atlases) {
                if (atlas == null || atlas.spriteList == null) continue;
                foreach (UISpriteData data in atlas.spriteList) {
                    if (data == null || string.IsNullOrEmpty(data.name)) continue;
                    int score = ScoreArrowSprite(data.name);
                    if (score > bestScore && atlas.GetSprite(data.name) != null) {
                        bestAtlas = atlas;
                        bestName = data.name;
                        bestScore = score;
                    }
                }
            }
            if (bestAtlas != null) {
                sprite.atlas = bestAtlas;
                sprite.spriteName = bestName;
                MelonLogger.Msg($"GPS arrow sprite '{wanted}' is in no loaded atlas; using '{bestName}' from '{bestAtlas.name}' instead.");
            }
        }

        private static int ScoreArrowSprite(string name) {
            string n = name.ToLowerInvariant();
            if (n.Contains("directional")) return 100;
            if (n.Contains("player") && (n.Contains("map") || n.Contains("arrow"))) return 90;
            if (n.Contains("map") && n.Contains("arrow")) return 80;
            if (n == "arrow" || n == "ico_arrow_up" || n == "arrow_up") return 70;
            return 0;
        }

        private static void Restore() {
            if (bound == null) return;
            UISprite sprite = bound;
            bound = null;
            sprite.atlas = originalAtlas;
            sprite.spriteName = originalSpriteName;
            sprite.color = originalColor;
            sprite.depth = originalDepth;
            sprite.width = originalWidth;
            sprite.height = originalHeight;
            sprite.transform.localScale = originalScale;
            sprite.enabled = originalEnabled;
            sprite.gameObject.SetActive(false);
        }

        private static void SetState(string state) {
            if (state == lastState) return;
            lastState = state;
            MelonLogger.Msg("GPS arrow: " + state);
        }

        private static string AtlasName(UIAtlas atlas) => atlas == null ? "none" : atlas.name;
    }
}
