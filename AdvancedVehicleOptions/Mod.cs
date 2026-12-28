// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Game;
using Game.Input;
using Game.Modding;
using Game.SceneFlow;
using Unity.Entities;
using UnityEngine.InputSystem;

namespace AdvancedVehicleOptions
{
    public class Mod : IMod
    {
        public const string ModName = "Advanced Vehicle Options evo";

        public const string GitHubUrl = "https://github.com/CityGecko/CS2-AdvancedVehicleOptions";

        /// <summary>Number of the mod's page on Paradox Mods (also ModId in PublishConfiguration.xml). Empty until the first release.</summary>
        public static readonly string ParadoxModsId = "173476";

        /// <summary>Like 0.3.0, set in the project file.</summary>
        public static string Version => typeof(Mod).Assembly.GetName().Version.ToString(3);

        public static ILog log = LogManager.GetLogger(nameof(AdvancedVehicleOptions)).SetShowsErrorsInUI(false);

        public static Setting Settings { get; private set; }

        /// <summary>Path of the mod DLL as the game reports it (Assembly.Location is empty for mods).</summary>
        public static string AssetPath { get; private set; }

        private ProxyAction m_ToggleWindow;

        public void OnLoad(UpdateSystem updateSystem)
        {
            log.Info($"{ModName} {Version} loading");

            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
            {
                AssetPath = asset.path;
                log.Info($"Mod asset at {asset.path}");
            }

            Settings = new Setting(this);
            Settings.RegisterInOptionsUI();
            Localization.Register(System.IO.Path.GetDirectoryName(AssetPath ?? string.Empty), Settings);
            AssetDatabase.global.LoadSettings(nameof(AdvancedVehicleOptions), Settings, new Setting(this));

            // Shortcut for the AVO window (default Shift+Alt+O, can be changed in the options).
            Settings.RegisterKeyBindings();
            m_ToggleWindow = Settings.GetAction(Setting.kToggleWindowAction);
            m_ToggleWindow.shouldBeEnabled = true;
            m_ToggleWindow.onInteraction += OnToggleWindow;

            // Phase 1: vanilla values + VehicleData.xml applied after loading.
            updateSystem.UpdateAt<Systems.VehicleValueSystem>(SystemUpdatePhase.MainLoop);

            // For support and development (button in the options). Writes all vehicle prefabs with their components to ModsData.
            updateSystem.UpdateAt<Systems.VehiclePrefabDumpSystem>(SystemUpdatePhase.MainLoop);

            // Development tool: traffic flow in the log, to compare vehicle values.
            updateSystem.UpdateAt<Systems.TrafficMeterSystem>(SystemUpdatePhase.MainLoop);
            // Diagnosis: speed limits of the lanes compared with their roads, written to the log after loading a city.
            updateSystem.UpdateAt<Systems.LaneSpeedCheckSystem>(SystemUpdatePhase.MainLoop);

            // Phase 3: the AVO window (UI module in /UI).
            updateSystem.UpdateAt<Systems.VehicleUISystem>(SystemUpdatePhase.UIUpdate);
            // Phase 3c: AVO section in the info panel of a selected vehicle.
            updateSystem.UpdateAt<Systems.VehicleInfoSection>(SystemUpdatePhase.UIUpdate);

            // Message box if Vehicle Controller is active (once per game start, also for SVS evo).
            updateSystem.UpdateAt<Systems.VehicleControllerNotice>(SystemUpdatePhase.UIUpdate);
        }

        private static void OnToggleWindow(ProxyAction action, InputActionPhase phase)
        {
            if (phase == InputActionPhase.Performed && GameManager.instance.gameMode.IsGame())
            {
                World.DefaultGameObjectInjectionWorld?.GetExistingSystemManaged<Systems.VehicleUISystem>()?.ToggleWindow();
            }
        }

        public void OnDispose()
        {
            log.Info(nameof(OnDispose));
            Localization.Unregister();
            if (m_ToggleWindow != null)
            {
                m_ToggleWindow.onInteraction -= OnToggleWindow;
                m_ToggleWindow.shouldBeEnabled = false;
                m_ToggleWindow = null;
            }

            if (Settings != null)
            {
                Settings.UnregisterInOptionsUI();
                Settings = null;
            }
        }
    }
}
