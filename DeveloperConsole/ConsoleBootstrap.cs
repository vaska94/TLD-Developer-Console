using System.Runtime.CompilerServices;
using Il2Cpp;
using Il2CppTLD.AddressableAssets;
using Il2CppTLD.Scenes;
using MelonLoader;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using Il2CppCollection = Il2CppSystem.Collections.Generic;

namespace DeveloperConsole {

    /// <summary>
    /// Creates the uConsole instance and keeps the "scene" autocomplete list current.
    /// Driven from the MelonMod scene callbacks rather than a Harmony patch on BootUpdate.Start,
    /// because the BootUpdate class no longer exists since The Long Dark 2.60.
    ///
    /// The Long Dark ships as several separate game builds (the survival game, and the Wintermute story
    /// builds under tld_dlc). The story builds have no Addressables system: their console prefab lives in
    /// Resources and there is no scene catalog. Everything that needs Addressables therefore sits in its
    /// own non-inlined method, so a missing assembly surfaces as a catchable exception at the call site
    /// instead of breaking the whole mod.
    /// </summary>
    internal static class ConsoleBootstrap {

        // Resources path (older builds) and Addressables keys (newer builds) of the console prefab.
        private const string PrefabResourcePath = "uConsole";
        private static readonly string[] PrefabAddressableKeys = {
            "uConsole",
            "Assets/uConsole/Prefabs/uConsole.prefab",
        };

        private const string SceneCommand = "scene";

        private static bool consoleCreated;
        private static bool prefabMissingLogged;
        private static bool addressablesUnavailable;
        private static bool sceneListUnavailableLogged;
        private static int registeredSceneCount = -1;

        internal static void OnSceneInitialized() {
            EnsureConsole();
            RefreshSceneAutocomplete();
        }

        /// <summary>True for exceptions that mean "this game build lacks the assembly/type/member".</summary>
        internal static bool IsMissingApi(Exception ex) =>
            ex is FileNotFoundException || ex is TypeLoadException || ex is MissingMemberException || ex is BadImageFormatException;

        private static void EnsureConsole() {
            if (consoleCreated) return;

            if (uConsole.m_Instance != null) {
                consoleCreated = true;
                return;
            }

            try {
                GameObject prefab = LoadPrefab();
                if (prefab == null) {
                    if (!prefabMissingLogged) {
                        MelonLogger.Warning("uConsole prefab not available yet; retrying on the next scene load.");
                        prefabMissingLogged = true;
                    }
                    return;
                }

                GameObject instance = UnityEngine.Object.Instantiate(prefab);
                UnityEngine.Object.DontDestroyOnLoad(instance);

                uConsole console = uConsole.m_Instance ?? instance.GetComponent<uConsole>();
                if (console != null) {
                    console.m_Activate = KeyCode.F1;
                }

                consoleCreated = true;
                MelonLogger.Msg("Developer console ready, press F1 to toggle it.");
            } catch (Exception ex) {
                MelonLogger.Error($"Failed to create the developer console: {ex}");
            }
        }

        private static GameObject LoadPrefab() {
            // Older builds (the Wintermute story episodes) keep the prefab in Resources.
            GameObject prefab = Resources.Load(PrefabResourcePath)?.TryCast<GameObject>();
            if (prefab != null) return prefab;

            if (addressablesUnavailable) return null;
            try {
                return LoadPrefabFromAddressables();
            } catch (Exception ex) when (IsMissingApi(ex)) {
                addressablesUnavailable = true;
                MelonLogger.Warning("This game build has no Addressables and no uConsole prefab in Resources.");
                return null;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static GameObject LoadPrefabFromAddressables() {
            foreach (string key in PrefabAddressableKeys) {
                try {
                    AsyncOperationHandle<GameObject> handle = Addressables.LoadAssetAsync<GameObject>(key);
                    handle.WaitForCompletion();
                    if (handle.Status == AsyncOperationStatus.Succeeded && handle.Result != null) {
                        return handle.Result;
                    }
                } catch (Exception) {
                    // Key not in the catalog (or Addressables not ready); try the next one.
                }
            }
            return null;
        }

        /// <summary>
        /// Registers (or updates) the parameter set that lets TAB complete scene names for the
        /// "scene" command. Re-run on every scene load because content catalogs (base game and
        /// DLC) finish loading at different times during boot.
        /// </summary>
        private static void RefreshSceneAutocomplete() {
            if (addressablesUnavailable) return;

            try {
                List<string> names = CollectSceneNames();
                if (names == null || names.Count == 0 || names.Count == registeredSceneCount) return;

                Il2CppCollection.List<string> parameters = new Il2CppCollection.List<string>(names.Count * 2);
                foreach (string name in names) {
                    parameters.Add(name);
                    parameters.Add(name.ToLowerInvariant());
                }
                parameters.Sort();

                uConsoleCommandParameterSet existing = FindParameterSet(SceneCommand);
                if (existing != null) {
                    existing.m_AllowedParameters = parameters;
                } else {
                    uConsoleAutoComplete.CreateCommandParameterSet(SceneCommand, parameters);
                }
                registeredSceneCount = names.Count;
            } catch (Exception ex) when (IsMissingApi(ex)) {
                addressablesUnavailable = true;
                if (!sceneListUnavailableLogged) {
                    MelonLogger.Msg("Scene name autocompletion is not available in this game build (no Addressables scene catalog).");
                    sceneListUnavailableLogged = true;
                }
            } catch (Exception ex) {
                MelonLogger.Warning($"Could not refresh scene name autocompletion: {ex.Message}");
            }
        }

        /// <summary>
        /// Sorted names of all scenes in the loaded Addressables catalogs, or null when none are loaded yet.
        /// Throws a "missing API" exception (see IsMissingApi) in builds without Addressables.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<string> CollectSceneNames() {
            Il2CppCollection.List<IResourceLocation> locations =
                AssetHelper.FindAllAssetsLocations<SceneSet>()?.TryCast<Il2CppCollection.List<IResourceLocation>>();
            if (locations == null) return null;

            List<string> names = new List<string>(locations.Count);
            foreach (IResourceLocation location in locations) {
                names.Add(location.PrimaryKey);
            }
            names.Sort();
            return names;
        }

        private static uConsoleCommandParameterSet FindParameterSet(string command) {
            Il2CppCollection.List<uConsoleCommandParameterSet> sets = uConsoleAutoComplete.m_CommandParameterSets;
            if (sets == null) return null;

            foreach (uConsoleCommandParameterSet set in sets) {
                if (set?.m_Commands != null && set.m_Commands.Contains(command)) {
                    return set;
                }
            }
            return null;
        }
    }
}
