// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using AdvancedVehicleOptions.Data;
using Colossal.IO.AssetDatabase;
using Colossal.PSI.Environment;
using Game;
using Game.Input;
using Game.Modding;
using Game.SceneFlow;
using Game.Settings;
using Game.UI.Widgets;
using Unity.Entities;

namespace AdvancedVehicleOptions
{
    [FileLocation(nameof(AdvancedVehicleOptions))]
    [SettingsUITabOrder(kSection, kHelpTab, kVehiclesTab, kSupportTab)]
    [SettingsUIGroupOrder(kVersionGroup, kWindowGroup, kModsGroup, kValuesGroup, kHelpGroup, kRemoveGroup, kCategoryGroup, kAllGroup, kLogGroup, kFilesGroup)]
    [SettingsUIShowGroupName(kWindowGroup, kModsGroup, kValuesGroup, kRemoveGroup, kCategoryGroup, kAllGroup, kLogGroup, kFilesGroup)]
    [SettingsUIKeyboardAction(kToggleWindowAction, ActionType.Button, usages: new[] { Usages.kDefaultUsage, Usages.kToolUsage })]
    public class Setting : ModSetting
    {
        // Tabs: General (window, backups), How it works (help), Vehicles (remove/reset per vehicle, category or all), Support (logs and files).
        public const string kSection = "Main";
        public const string kHelpTab = "HelpTab";
        public const string kVehiclesTab = "VehiclesTab";
        public const string kSupportTab = "SupportTab";
        public const string kVersionGroup = "Version";
        public const string kHelpGroup = "Help";
        public const string kAllGroup = "AllVehicles";
        public const string kLogGroup = "Log";
        public const string kFilesGroup = "Files";
        public const string kWindowGroup = "Window";
        public const string kValuesGroup = "VehicleValues";
        public const string kModsGroup = "ModVehicles";
        public const string kRemoveGroup = "RemoveVehicles";
        public const string kCategoryGroup = "Category";
        public const string kToggleWindowAction = "ToggleAvoWindow";
        private const string kVehicleButtons = "VehicleButtons";
        private const string kCategoryButtons = "CategoryButtons";
        private const string kLogButtons = "LogButtons";
        private const string kLinkButtons = "LinkButtons";

        public Setting(IMod mod) : base(mod)
        {
            SetDefaults();
        }

        private static Systems.VehicleValueSystem ValueSystem =>
            World.DefaultGameObjectInjectionWorld?.GetExistingSystemManaged<Systems.VehicleValueSystem>();

        /// <summary>Warning at the top of the page while Vehicle Controller is active. The text is the label, see Localization.</summary>
        [SettingsUIMultilineText("Media/Misc/Warning.svg")]
        [SettingsUIHideByCondition(typeof(Setting), nameof(NoVehicleController))]
        [SettingsUISection(kSection, kVersionGroup)]
        public string VehicleControllerWarning => string.Empty;

        public bool NoVehicleController() => !Systems.VehicleControllerNotice.VehicleControllerActive;

        [SettingsUISection(kSection, kVersionGroup)]
        public string ModVersion => Mod.Version;

        [SettingsUIButton]
        [SettingsUIButtonGroup(kLinkButtons)]
        [SettingsUISection(kSection, kVersionGroup)]
        public bool OpenGitHub
        {
            set { UnityEngine.Application.OpenURL(Mod.GitHubUrl); }
        }

        [SettingsUIButton]
        [SettingsUIButtonGroup(kLinkButtons)]
        [SettingsUIHideByCondition(typeof(Setting), nameof(HasNoParadoxModsPage))]
        [SettingsUISection(kSection, kVersionGroup)]
        public bool OpenParadoxMods
        {
            set { UnityEngine.Application.OpenURL($"https://mods.paradoxplaza.com/mods/{Mod.ParadoxModsId}/Windows"); }
        }

        /// <summary>No button before the mod has a page.</summary>
        public bool HasNoParadoxModsPage() => Mod.ParadoxModsId.Length == 0;

        /// <summary>Where the AVO button is: at the top left, or in the game's "Universal Mods" menu.</summary>
        public enum ButtonPlace
        {
            TopLeft,
            UniversalMenu,
        }

        [SettingsUISection(kSection, kWindowGroup)]
        public ButtonPlace ButtonLocation { get; set; } = ButtonPlace.TopLeft;

        /// <summary>Shortcut for the AVO window (Shift+Alt+O as in AVO for Cities: Skylines).</summary>
        [SettingsUIKeyboardBinding(BindingKeyboard.O, kToggleWindowAction, shift: true, alt: true)]
        [SettingsUISection(kSection, kWindowGroup)]
        public ProxyBinding ToggleWindowBinding { get; set; }

        /// <summary>Category list in the window: alphabetical by the translated name, or in AVO's order (as in AVO 1.10).</summary>
        [SettingsUISection(kSection, kWindowGroup)]
        public bool CategoriesAlphabetical { get; set; }

        /// <summary>
        /// Speeds in AVO at the scale of the game's speed signs: the signs show half the speed the vehicles drive
        /// (EU_Speedlimit40 = 80 km/h). Only the display and the input change; files and the savegame keep the game's values.
        /// </summary>
        [SettingsUISection(kSection, kWindowGroup)]
        public bool SpeedsAsOnSigns { get; set; } = true;

        [SettingsUISection(kSection, kWindowGroup)]
        public bool MinimizeOnLocate { get; set; } = true;

        /// <summary>"Show in AVO" in the info panel opens the small window, as "Show next in the city" does.</summary>
        [SettingsUISection(kSection, kWindowGroup)]
        public bool MinimizeOnShow { get; set; } = true;

        [SettingsUISection(kSection, kWindowGroup)]
        public bool InfoPanelOnLocate { get; set; } = true;

        private bool m_NormalizeModVehicles = true;

        /// <summary>Vehicles from mods start from the game's standard instead of their own values (see VehicleValueSystem.NormalizeOriginals).</summary>
        [SettingsUISection(kSection, kModsGroup)]
        public bool NormalizeModVehicles
        {
            get => m_NormalizeModVehicles;
            set
            {
                if (m_NormalizeModVehicles == value) return;
                m_NormalizeModVehicles = value;
                if (Mod.Settings == this) ValueSystem?.OnNormalizeChanged();
            }
        }

        /// <summary>Keep the values as a file before they are replaced (import, default values, switch to all cities).</summary>
        [SettingsUISection(kSection, kValuesGroup)]
        public bool AutoBackup { get; set; } = true;

        public const int kDefaultBackups = 3;
        public const int kMaxBackups = 10;

        /// <summary>Automatic backups in the import list; a new one deletes the oldest above this number.</summary>
        [SettingsUISlider(min = 1, max = kMaxBackups, step = 1)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(AutoBackup), true)]
        [SettingsUISection(kSection, kValuesGroup)]
        public int MaxBackups { get; set; } = kDefaultBackups;

        /// <summary>Vehicle for the buttons below (the AVO window offers the same; here also if the window cannot be opened).</summary>
        [SettingsUIDropdown(typeof(Setting), nameof(GetVehicleItems))]
        [SettingsUIValueVersion(typeof(Setting), nameof(GetVehicleListVersion))]
        [SettingsUISection(kVehiclesTab, kRemoveGroup)]
        public string RemoveVehicle { get; set; } = string.Empty;

        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIButtonGroup(kVehicleButtons)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(CannotRemoveVehicle))]
        [SettingsUISection(kVehiclesTab, kRemoveGroup)]
        public bool RemoveDriving
        {
            set { ValueSystem?.RemoveInstances(RemoveVehicle, parked: false); }
        }

        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIButtonGroup(kVehicleButtons)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(CannotRemoveVehicle))]
        [SettingsUISection(kVehiclesTab, kRemoveGroup)]
        public bool RemoveParked
        {
            set { ValueSystem?.RemoveInstances(RemoveVehicle, parked: true); }
        }

        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIButtonGroup(kVehicleButtons)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(NoVehicle))]
        [SettingsUISection(kVehiclesTab, kRemoveGroup)]
        public bool ResetVehicle
        {
            set { ValueSystem?.ResetVehicle(RemoveVehicle); }
        }

        /// <summary>Category for the buttons below.</summary>
        [SettingsUIDropdown(typeof(Setting), nameof(GetCategoryItems))]
        [SettingsUIValueVersion(typeof(Setting), nameof(GetVehicleListVersion))]
        [SettingsUISection(kVehiclesTab, kCategoryGroup)]
        public string SelectedCategory { get; set; } = string.Empty;

        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIButtonGroup(kCategoryButtons)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(CannotRemoveCategory))]
        [SettingsUISection(kVehiclesTab, kCategoryGroup)]
        public bool RemoveCategoryDriving
        {
            set { WithCategory(c => ValueSystem?.RemoveInstances(c, parked: false)); }
        }

        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIButtonGroup(kCategoryButtons)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(CannotRemoveCategory))]
        [SettingsUISection(kVehiclesTab, kCategoryGroup)]
        public bool RemoveCategoryParked
        {
            set { WithCategory(c => ValueSystem?.RemoveInstances(c, parked: true)); }
        }

        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIButtonGroup(kCategoryButtons)]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(NoCategory))]
        [SettingsUISection(kVehiclesTab, kCategoryGroup)]
        public bool ResetCategory
        {
            set { WithCategory(c => ValueSystem?.ResetCategory(c)); }
        }

        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIDisableByCondition(typeof(Setting), nameof(NothingChanged))]
        [SettingsUISection(kVehiclesTab, kAllGroup)]
        public bool ResetAll
        {
            set { ValueSystem?.ResetAll(); }
        }

        public bool NoVehicle() => string.IsNullOrEmpty(RemoveVehicle);

        public bool NoCategory() => string.IsNullOrEmpty(SelectedCategory);

        // Vehicles can only be removed from a loaded city.
        public bool CannotRemoveVehicle() => NoVehicle() || !InCity;

        public bool CannotRemoveCategory() => NoCategory() || !InCity;

        public bool NothingChanged() => (ValueSystem?.ChangedCount ?? 0) == 0;

        private static bool InCity => GameManager.instance != null && GameManager.instance.gameMode.IsGame();

        private void WithCategory(System.Action<VehicleCategory> action)
        {
            if (System.Enum.TryParse(SelectedCategory, out VehicleCategory category))
            {
                action(category);
            }
            else
            {
                Mod.log.Info("No category selected");
            }
        }

        /// <summary>Without a version the options page reads the dropdown items only once, before a city is loaded. The names follow the game language.</summary>
        public int GetVehicleListVersion() => (ValueSystem?.VehicleListVersion ?? 0) + 100000 * Localization.LanguageVersion;

        /// <summary>Vehicles in list order: category, name; trailers and carriages under the vehicle that pulls them.</summary>
        public DropdownItem<string>[] GetVehicleItems()
        {
            var items = new List<DropdownItem<string>> { new DropdownItem<string> { value = string.Empty, displayName = "-" } };
            Systems.VehicleValueSystem system = ValueSystem;
            if (system != null && system.VehicleListVersion > 0)
            {
                foreach (VehicleInfo info in system.GetCatalog())
                {
                    string label = info.IsTrailer
                        ? $"      └ {info.DisplayName}"
                        : $"{Translate(CategoryText.LocaleId(info.Category), CategoryText.English(info.Category))}: {info.DisplayName}";
                    if (info.DisplayName != info.Name) label += $"  ({info.Name})";
                    if (info.Dlc != null) label += $"  [{info.Dlc}]";
                    if (info.Origin == VehicleOrigin.ParadoxMods || info.Origin == VehicleOrigin.Local) label += $"  [{info.Origin}]";
                    items.Add(new DropdownItem<string> { value = info.Name, displayName = label });
                }
            }

            return items.ToArray();
        }

        /// <summary>Categories that have at least one loaded vehicle.</summary>
        public DropdownItem<string>[] GetCategoryItems()
        {
            var items = new List<DropdownItem<string>> { new DropdownItem<string> { value = string.Empty, displayName = "-" } };
            Systems.VehicleValueSystem system = ValueSystem;
            if (system != null && system.VehicleListVersion > 0)
            {
                var counts = new SortedDictionary<VehicleCategory, int>();
                foreach (VehicleInfo info in system.GetCatalog())
                {
                    counts.TryGetValue(info.Category, out int n);
                    counts[info.Category] = n + 1;
                }

                foreach (var kv in counts)
                {
                    items.Add(new DropdownItem<string>
                    {
                        value = kv.Key.ToString(),
                        displayName = $"{Translate(CategoryText.LocaleId(kv.Key), CategoryText.English(kv.Key))} ({kv.Value})",
                    });
                }
            }

            return items.ToArray();
        }

        private static string Translate(string id, string fallback) =>
            GameManager.instance?.localizationManager?.activeDictionary != null
            && GameManager.instance.localizationManager.activeDictionary.TryGetValue(id, out string text)
                ? text
                : fallback;

        // ------------------------------------------------------------------ support: log and files

        [SettingsUIButton]
        [SettingsUIButtonGroup(kLogButtons)]
        [SettingsUISection(kSupportTab, kLogGroup)]
        public bool OpenModLog
        {
            set { Open(Path.Combine(EnvPath.kUserDataPath, "Logs", nameof(AdvancedVehicleOptions) + ".log")); }
        }

        [SettingsUIButton]
        [SettingsUIButtonGroup(kLogButtons)]
        [SettingsUISection(kSupportTab, kLogGroup)]
        public bool OpenGameLog
        {
            set { Open(UnityEngine.Application.consoleLogPath); }
        }

        [SettingsUIButton]
        [SettingsUISection(kSupportTab, kFilesGroup)]
        public bool OpenFolder
        {
            set
            {
                Directory.CreateDirectory(Systems.VehicleValueSystem.DataFolder);
                Open(Systems.VehicleValueSystem.DataFolder);
            }
        }

        private static void Open(string path)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = Path.GetFullPath(path), UseShellExecute = true });
            }
            catch (System.Exception ex)
            {
                Mod.log.Warn(ex, $"Cannot open {path}");
            }
        }

        /// <summary>Restore vanilla values and apply VehicleData.xml again (no need to reload the city).</summary>
        [SettingsUIButton]
        [SettingsUISection(kSupportTab, kFilesGroup)]
        public bool ApplyNow
        {
            set { ValueSystem?.ApplyFromFile("button"); }
        }

        /// <summary>Write the values currently active for every vehicle to VehicleData_export_*.xml.</summary>
        [SettingsUIButton]
        [SettingsUISection(kSupportTab, kFilesGroup)]
        public bool ExportValues
        {
            set { ValueSystem?.ExportValues(vanilla: false); }
        }

        /// <summary>Write the game's default values for every vehicle to VehicleData_default_*.xml.</summary>
        [SettingsUIButton]
        [SettingsUISection(kSupportTab, kFilesGroup)]
        public bool ExportDefaults
        {
            set { ValueSystem?.ExportValues(vanilla: true); }
        }

        /// <summary>Development: traffic flow in the log once per simulated minute. Only in the settings file, not on the options page.</summary>
        [SettingsUIHidden]
        public bool LogTraffic { get; set; }

        /// <summary>Write the vehicle prefab list now (works in the main menu as well).</summary>
        [SettingsUIButton]
        [SettingsUISection(kSupportTab, kFilesGroup)]
        public bool DumpNow
        {
            set
            {
                World.DefaultGameObjectInjectionWorld?
                    .GetExistingSystemManaged<Systems.VehiclePrefabDumpSystem>()?
                    .WriteDump("button");
            }
        }

        // ------------------------------------------------------------------ help

        // One paragraph each, the text is the label.

        [SettingsUIMultilineText]
        [SettingsUISection(kHelpTab, kHelpGroup)]
        public string Help1 => string.Empty;

        [SettingsUIMultilineText]
        [SettingsUISection(kHelpTab, kHelpGroup)]
        public string Help2 => string.Empty;

        [SettingsUIMultilineText]
        [SettingsUISection(kHelpTab, kHelpGroup)]
        public string Help3 => string.Empty;

        [SettingsUIMultilineText]
        [SettingsUISection(kHelpTab, kHelpGroup)]
        public string Help4 => string.Empty;

        /// <summary>AVO window: a change also goes to the trailers/carriages of the vehicle (or its tractor and the other parts).</summary>
        [SettingsUIHidden]
        public bool SyncParts { get; set; } = true;

        public override void SetDefaults()
        {
            LogTraffic = false;
            ButtonLocation = ButtonPlace.TopLeft;
            SyncParts = true;
            CategoriesAlphabetical = false;
            MinimizeOnLocate = true;
            MinimizeOnShow = true;
            InfoPanelOnLocate = true;
            NormalizeModVehicles = true;
            AutoBackup = true;
            MaxBackups = kDefaultBackups;
        }
    }
}
