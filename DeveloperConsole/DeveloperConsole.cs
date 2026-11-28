using Il2Cpp;
using MelonLoader;
using UnityEngine;
using Il2CppCollection = Il2CppSystem.Collections.Generic;
using Scene = UnityEngine.SceneManagement;

namespace DeveloperConsole {

    internal class DeveloperConsole : MelonMod {

        public override void OnInitializeMelon() {
            FileLog.CreateLogFile();
            AddConsoleCommands();
            MelonLogger.Msg($"version {Info.Version} loaded, the console is created once the first scene has loaded.");
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName) {
            ConsoleBootstrap.OnSceneInitialized();
        }

        public override void OnApplicationQuit() {
            FileLog.MaybeLogNullReference();
            base.OnApplicationQuit();
        }

        private static void AddConsoleCommands() {
            Register("scene_name", () => uConsoleLog.Add(Scene.SceneManager.GetActiveScene().name));
            Register("scene_list", ListScenes);
            Register("parameter_list", ListParameters);
            Register("pos", GetPosition);
            Register("tp", Teleport);
            Register("gear_list", ListGear);
            Register("gear_search", SearchGear);
        }

        /// <summary>
        /// Registers a console command whose handler reports failures in the console instead of
        /// throwing into the game. Game members differ between the survival and story builds, so a
        /// command can hit an API that the running build does not have.
        /// </summary>
        private static void Register(string command, Action handler) {
            uConsole.RegisterCommand(command, new Action(() => {
                try {
                    handler();
                } catch (Exception ex) when (ConsoleBootstrap.IsMissingApi(ex)) {
                    uConsoleLog.Add($"'{command}' is not available in this game build.");
                    MelonLogger.Warning($"Command '{command}' needs an API this game build lacks: {ex.Message}");
                } catch (Exception ex) {
                    uConsoleLog.Add($"'{command}' failed: {ex.GetType().Name}: {ex.Message}");
                    MelonLogger.Warning($"Command '{command}' failed: {ex}");
                }
            }));
        }

        private static void ListScenes() {
            List<string> sceneNames;
            try {
                sceneNames = ConsoleBootstrap.CollectSceneNames();
            } catch (Exception ex) when (ConsoleBootstrap.IsMissingApi(ex)) {
                uConsoleLog.Add("'scene_list' is not available in this game build (no Addressables scene catalog).");
                return;
            }

            if (sceneNames == null || sceneNames.Count == 0) {
                uConsoleLog.Add("No scenes found in the loaded content catalogs.");
                return;
            }
            foreach (string sceneName in sceneNames) {
                uConsoleLog.Add(sceneName);
            }
        }

        private static void ListParameters() {
            if(uConsole.GetNumParameters() != 1) {
                uConsoleLog.Add("'parameter_list' takes exactly one parameter.");
                return;
            }

            string commandName = uConsole.GetString();
            List<string> parameters = new List<string>();
            foreach(var parameterSet in uConsoleAutoComplete.m_CommandParameterSets) {
                if (parameterSet.m_Commands.Contains(commandName)) parameters.AddRange(parameterSet.m_AllowedParameters.ToArray());
            }

            if(parameters.Count == 0) {
                uConsoleLog.Add($"'{commandName}' has no registered parameters to display.");
            } else {
                parameters.Sort();
                uConsoleLog.Add("");
                uConsoleLog.Add("Registered Parameters:");
                foreach (string parameter in parameters){
                    uConsoleLog.Add(parameter);
                }
            }
        }

        private static void GetPosition() {
            Vector3 pos = GameManager.GetVpFPSPlayer().transform.position;
            uConsoleLog.Add($"[{pos.x:F2} / {pos.y:F2} / {pos.z:F2}]");
        }

        private static void Teleport() {
            Vector3 target;

            if (uConsole.GetNumParameters() < 2) {
                uConsoleLog.Add("Usage: tp x z    or    tp x y z.\nExample: tp 123 890");
                return;
            } else if (uConsole.GetNumParameters() == 2) {
                float x = uConsole.GetFloat();
                float z = uConsole.GetFloat();

                Vector3 start = new Vector3(x, 10000f, z);
                if (Physics.Raycast(start, Vector3.down, out RaycastHit raycastHit, float.PositiveInfinity, Utils.m_PhysicalCollisionLayerMask | 1048576 | 134217728)) {
                    target = raycastHit.point + new Vector3(0, 0.01f, 0);
                } else {
                    target = new Vector3(x, 0, z);
                }
            } else {
                float x = uConsole.GetFloat();
                float y = uConsole.GetFloat();
                float z = uConsole.GetFloat();
                target = new Vector3(x, y, z);
            }

            Quaternion rot = GameManager.GetVpFPSCamera().transform.rotation;
            GameManager.GetPlayerManagerComponent().TeleportPlayer(target, rot);
            GameManager.GetPlayerManagerComponent().StickPlayerToGround();
        }

        private static void ListGear() {
            SortedSet<string> sortedUniqueGear = new SortedSet<string>();
            foreach (string gearName in ConsoleManager.m_SearchStringToGearNames.Values) {
                if (!gearName.StartsWith("GEAR_")) continue;
                sortedUniqueGear.Add(gearName.Substring("GEAR_".Length));
            }

            foreach (string gearName in sortedUniqueGear) {
                uConsoleLog.Add(gearName);
            }
        }

        private static void SearchGear() {
            if (uConsole.GetNumParameters() != 1) {
                uConsoleLog.Add("Usage: search_gear name");
                return;
            }

            Il2CppCollection.Dictionary<string, string> gearNames = ConsoleManager.m_SearchStringToGearNames;
            string term = uConsole.GetString().ToLowerInvariant();
            SortedSet<string> results = new SortedSet<string>();

            foreach (Il2CppCollection.KeyValuePair<string, string> entry in gearNames) {
                if (!entry.Value.StartsWith("GEAR_")) continue;
                string value = entry.Value.Substring("GEAR_".Length);
                string key = entry.Key.StartsWith("gear_") ? entry.Key.Substring("gear_".Length) : entry.Key;

                if (key.ToLowerInvariant().Contains(term) || value.ToLowerInvariant().Contains(term)) {
                    results.Add(value);
                }
            }

            if (results.Count > 0) {
                foreach (string result in results) {
                    uConsole.Log(result);
                }
            } else {
                uConsoleLog.Add("No gear names containing '" + term + "' found");
            }
        }
    }
}
