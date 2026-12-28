// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Colossal;
using Colossal.Localization;
using Game.SceneFlow;

namespace AdvancedVehicleOptions
{
    /// <summary>
    /// All texts of the mod come from Translations\*.csv next to the mod DLL: "KEY","text"[,"context"] per line,
    /// registered as AdvancedVehicleOptions.UI[KEY]. en-EN.csv is the English source, the other files are named by
    /// Crowdin locale (de-DE.csv, zh-CN.csv). Missing texts fall back to English (en-US).
    /// </summary>
    public static class Localization
    {
        private const string SourceFile = "en-EN.csv";
        private const string GameFallback = "en-US";

        private static readonly List<(string locale, IDictionarySource source)> s_Registered = new List<(string, IDictionarySource)>();
        private static string s_Folder;
        private static string s_ModNameId;

        /// <summary>CSV key -> locale IDs of the options page. Every key is also registered for the UI module and C#.</summary>
        private static Dictionary<string, string[]> s_OptionIds;

        private static Dictionary<string, string> s_English = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Text in the game's language (falls back to English, then to the key); {0}, {1} ... are filled in.</summary>
        public static string Get(string key, params object[] args)
        {
            var dictionary = GameManager.instance?.localizationManager?.activeDictionary;
            string text = dictionary != null && dictionary.TryGetValue(Id(key), out string found) && !string.IsNullOrEmpty(found) ? found : English(key);
            for (int i = 0; i < args.Length; i++)
            {
                text = text.Replace("{" + i + "}", Convert.ToString(args[i], System.Globalization.CultureInfo.InvariantCulture));
            }

            return text;
        }

        public static string English(string key) => s_English.TryGetValue(key, out string text) ? text : key;

        public static string Id(string key) => $"AdvancedVehicleOptions.UI[{key}]";

        public static void Register(string modFolder, Setting s)
        {
            s_OptionIds = new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["OPTION_SECTION_TAB"] = new[] { s.GetOptionTabLocaleID(Setting.kSection) },
                ["OPTION_VEHICLES_TAB"] = new[] { s.GetOptionTabLocaleID(Setting.kVehiclesTab) },
                ["OPTION_SUPPORT_TAB"] = new[] { s.GetOptionTabLocaleID(Setting.kSupportTab) },
                ["OPTION_WINDOW_GROUP"] = new[] { s.GetOptionGroupLocaleID(Setting.kWindowGroup) },
                ["OPTION_BUTTON_LOCATION"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.ButtonLocation)) },
                ["OPTION_BUTTON_LOCATION_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.ButtonLocation)) },
                ["OPTION_BUTTON_TOP_LEFT"] = new[] { s.GetEnumValueLocaleID(Setting.ButtonPlace.TopLeft) },
                ["OPTION_BUTTON_UNIVERSAL"] = new[] { s.GetEnumValueLocaleID(Setting.ButtonPlace.UniversalMenu) },
                ["OPTION_CATEGORIES_ALPHABETICAL"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.CategoriesAlphabetical)) },
                ["OPTION_INFO_PANEL_ON_LOCATE"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.InfoPanelOnLocate)) },
                ["OPTION_INFO_PANEL_ON_LOCATE_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.InfoPanelOnLocate)) },
                ["OPTION_MINIMIZE_ON_LOCATE"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.MinimizeOnLocate)) },
                ["OPTION_MINIMIZE_ON_LOCATE_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.MinimizeOnLocate)) },
                ["OPTION_SPEEDS_AS_ON_SIGNS"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.SpeedsAsOnSigns)) },
                ["OPTION_SPEEDS_AS_ON_SIGNS_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.SpeedsAsOnSigns)) },
                ["OPTION_MINIMIZE_ON_SHOW"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.MinimizeOnShow)) },
                ["OPTION_MINIMIZE_ON_SHOW_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.MinimizeOnShow)) },
                ["OPTION_CATEGORIES_ALPHABETICAL_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.CategoriesAlphabetical)) },
                ["OPTION_MODS_GROUP"] = new[] { s.GetOptionGroupLocaleID(Setting.kModsGroup) },
                ["OPTION_VALUES_GROUP"] = new[] { s.GetOptionGroupLocaleID(Setting.kValuesGroup) },
                ["ALL"] = new[] { s.GetOptionGroupLocaleID(Setting.kAllGroup) },
                ["OPTION_LOG_GROUP"] = new[] { s.GetOptionGroupLocaleID(Setting.kLogGroup) },
                ["OPTION_FILES_GROUP"] = new[] { s.GetOptionGroupLocaleID(Setting.kFilesGroup) },
                ["OPTION_VEHICLE_CONTROLLER"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.VehicleControllerWarning)) },
                ["OPTION_MOD_VERSION"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.ModVersion)) },
                ["OPTION_MOD_VERSION_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.ModVersion)) },
                ["OPTION_GITHUB"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.OpenGitHub)) },
                ["OPTION_GITHUB_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.OpenGitHub)) },
                ["OPTION_PARADOX_MODS"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.OpenParadoxMods)) },
                ["OPTION_PARADOX_MODS_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.OpenParadoxMods)) },
                ["OPTION_HELP_TAB"] = new[] { s.GetOptionTabLocaleID(Setting.kHelpTab) },
                ["OPTION_HELP1"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.Help1)) },
                ["OPTION_HELP2"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.Help2)) },
                ["OPTION_HELP3"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.Help3)) },
                ["OPTION_HELP4"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.Help4)) },
                ["OPTION_OPEN_MOD_LOG"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.OpenModLog)) },
                ["OPTION_OPEN_MOD_LOG_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.OpenModLog)) },
                ["OPTION_OPEN_GAME_LOG"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.OpenGameLog)) },
                ["OPTION_OPEN_GAME_LOG_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.OpenGameLog)) },
                ["OPTION_TOGGLE_WINDOW_BINDING"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.ToggleWindowBinding)), s.GetBindingKeyLocaleID(Setting.kToggleWindowAction) },
                ["OPTION_TOGGLE_WINDOW_BINDING_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.ToggleWindowBinding)) },
                ["OPTION_NORMALIZE"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.NormalizeModVehicles)) },
                ["OPTION_NORMALIZE_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.NormalizeModVehicles)) },
                ["OPTION_AUTO_BACKUP"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.AutoBackup)) },
                ["OPTION_AUTO_BACKUP_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.AutoBackup)) },
                ["OPTION_MAX_BACKUPS"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.MaxBackups)) },
                ["OPTION_MAX_BACKUPS_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.MaxBackups)) },
                ["OPTION_APPLY_NOW"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.ApplyNow)) },
                ["OPTION_APPLY_NOW_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.ApplyNow)) },
                ["OPTION_EXPORT_VALUES"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.ExportValues)) },
                ["OPTION_EXPORT_VALUES_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.ExportValues)) },
                ["OPTION_EXPORT_DEFAULTS"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.ExportDefaults)) },
                ["OPTION_EXPORT_DEFAULTS_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.ExportDefaults)) },
                ["RESET_ALL"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.ResetAll)) },
                ["OPTION_RESET_ALL_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.ResetAll)) },
                ["OPTION_RESET_ALL_WARNING"] = new[] { s.GetOptionWarningLocaleID(nameof(Setting.ResetAll)) },
                ["OPTION_REMOVE_GROUP"] = new[] { s.GetOptionGroupLocaleID(Setting.kRemoveGroup), s.GetOptionLabelLocaleID(nameof(Setting.RemoveVehicle)) },
                ["OPTION_REMOVE_VEHICLE_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.RemoveVehicle)) },
                ["REMOVE_DRIVING"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.RemoveDriving)), s.GetOptionLabelLocaleID(nameof(Setting.RemoveCategoryDriving)) },
                ["OPTION_REMOVE_DRIVING_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.RemoveDriving)) },
                ["OPTION_REMOVE_DRIVING_WARNING"] = new[] { s.GetOptionWarningLocaleID(nameof(Setting.RemoveDriving)) },
                ["REMOVE_PARKED"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.RemoveParked)), s.GetOptionLabelLocaleID(nameof(Setting.RemoveCategoryParked)) },
                ["OPTION_REMOVE_PARKED_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.RemoveParked)) },
                ["OPTION_REMOVE_PARKED_WARNING"] = new[] { s.GetOptionWarningLocaleID(nameof(Setting.RemoveParked)) },
                ["RESET_VEHICLE"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.ResetVehicle)), s.GetOptionLabelLocaleID(nameof(Setting.ResetCategory)) },
                ["OPTION_RESET_VEHICLE_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.ResetVehicle)) },
                ["OPTION_RESET_VEHICLE_WARNING"] = new[] { s.GetOptionWarningLocaleID(nameof(Setting.ResetVehicle)) },
                ["OPTION_CATEGORY_GROUP"] = new[] { s.GetOptionGroupLocaleID(Setting.kCategoryGroup), s.GetOptionLabelLocaleID(nameof(Setting.SelectedCategory)) },
                ["OPTION_SELECTED_CATEGORY_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.SelectedCategory)) },
                ["OPTION_REMOVE_CATEGORY_DRIVING_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.RemoveCategoryDriving)) },
                ["OPTION_REMOVE_CATEGORY_DRIVING_WARNING"] = new[] { s.GetOptionWarningLocaleID(nameof(Setting.RemoveCategoryDriving)) },
                ["OPTION_REMOVE_CATEGORY_PARKED_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.RemoveCategoryParked)) },
                ["OPTION_REMOVE_CATEGORY_PARKED_WARNING"] = new[] { s.GetOptionWarningLocaleID(nameof(Setting.RemoveCategoryParked)) },
                ["OPTION_RESET_CATEGORY_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.ResetCategory)) },
                ["OPTION_RESET_CATEGORY_WARNING"] = new[] { s.GetOptionWarningLocaleID(nameof(Setting.ResetCategory)) },
                ["OPTION_OPEN_FOLDER"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.OpenFolder)) },
                ["OPTION_OPEN_FOLDER_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.OpenFolder)) },
                ["OPTION_DUMP_NOW"] = new[] { s.GetOptionLabelLocaleID(nameof(Setting.DumpNow)) },
                ["OPTION_DUMP_NOW_DESC"] = new[] { s.GetOptionDescLocaleID(nameof(Setting.DumpNow)) },
            };
            s_ModNameId = s.GetSettingsLocaleID();
            s_Folder = Path.Combine(modFolder, "Translations");

            LocalizationManager manager = GameManager.instance.localizationManager;
            RegisterAll(manager);
            manager.onSupportedLocalesChanged += OnLocalesChanged;
            manager.onActiveDictionaryChanged += OnLanguageChanged;
        }

        public static void Unregister()
        {
            LocalizationManager manager = GameManager.instance?.localizationManager;
            if (manager == null)
            {
                return;
            }

            manager.onSupportedLocalesChanged -= OnLocalesChanged;
            manager.onActiveDictionaryChanged -= OnLanguageChanged;
            foreach (var (locale, source) in s_Registered)
            {
                manager.RemoveSource(locale, source);
            }

            s_Registered.Clear();
        }

        /// <summary>Goes up when the game changes its language: lists with translated names are then built again.</summary>
        public static int LanguageVersion { get; private set; }

        private static void OnLanguageChanged() => LanguageVersion++;

        private static void OnLocalesChanged() => RegisterAll(GameManager.instance.localizationManager);

        private static void RegisterAll(LocalizationManager manager)
        {
            try
            {
                Dictionary<string, string> files = Directory.Exists(s_Folder)
                    ? Directory.GetFiles(s_Folder, "*.csv").ToDictionary(f => Path.GetFileNameWithoutExtension(f), f => f, StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                if (!files.TryGetValue(Path.GetFileNameWithoutExtension(SourceFile), out string english))
                {
                    Mod.log.Warn($"Translations: {SourceFile} not found in {s_Folder} - texts missing");
                    return;
                }

                s_English = ReadCsv(File.ReadAllText(english, Encoding.UTF8)).Where(r => r.Count >= 2)
                    .GroupBy(r => r[0]).ToDictionary(g => g.Key, g => g.First()[1], StringComparer.Ordinal);

                var used = new List<string>();
                foreach (string locale in manager.GetSupportedLocales())
                {
                    if (s_Registered.Any(r => r.locale == locale))
                    {
                        continue;
                    }

                    string file = locale == GameFallback ? english : FindFile(locale, files);
                    if (file == null)
                    {
                        continue;
                    }

                    var source = new CsvSource(file);
                    manager.AddSource(locale, source);
                    s_Registered.Add((locale, source));
                    used.Add($"{locale}<-{Path.GetFileName(file)}");
                }

                if (used.Count > 0)
                {
                    Mod.log.Info("Translations: " + string.Join(", ", used));
                }
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Translations could not be registered");
            }
        }

        /// <summary>Game locale (en-US, de-DE, zh-HANS ...) -> Crowdin file (en-EN, de-DE, zh-CN ...).</summary>
        private static string FindFile(string gameLocale, Dictionary<string, string> files)
        {
            if (files.TryGetValue(gameLocale, out string exact))
            {
                return exact;
            }

            string lower = gameLocale.ToLowerInvariant();
            if (lower.StartsWith("zh-hans", StringComparison.Ordinal) && files.TryGetValue("zh-CN", out string hans)) return hans;
            if (lower.StartsWith("zh-hant", StringComparison.Ordinal) && files.TryGetValue("zh-TW", out string hant)) return hant;

            // Same language, other country (pt-BR <- pt-PT). English variants use the source via fallback.
            string language = lower.Split('-')[0];
            if (language == "en" || language == "zh")
            {
                return null;
            }

            return files.Where(f => f.Key.ToLowerInvariant().Split('-')[0] == language).Select(f => f.Value).FirstOrDefault();
        }

        private sealed class CsvSource : IDictionarySource
        {
            private readonly string m_File;

            public CsvSource(string file)
            {
                m_File = file;
            }

            public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string, int> indexCounts)
            {
                var entries = new Dictionary<string, string>(StringComparer.Ordinal) { [s_ModNameId] = Mod.ModName };
                try
                {
                    foreach (List<string> row in ReadCsv(File.ReadAllText(m_File, Encoding.UTF8)))
                    {
                        if (row.Count >= 2 && !string.IsNullOrEmpty(row[1]))
                        {
                            entries[Id(row[0])] = row[1];
                            if (s_OptionIds.TryGetValue(row[0], out string[] ids))
                            {
                                foreach (string id in ids) entries[id] = row[1];
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Mod.log.Error(ex, $"Translations: cannot read {m_File}");
                }

                return entries;
            }

            public void Unload()
            {
            }

            public override string ToString() => $"AdvancedVehicleOptions {Path.GetFileName(m_File)}";
        }

        /// <summary>Minimal CSV reader: quoted fields, "" inside quotes, commas and line breaks in quotes ('\r' dropped).</summary>
        private static IEnumerable<List<string>> ReadCsv(string text)
        {
            var row = new List<string>();
            var field = new StringBuilder();
            bool quoted = false;
            int i = text.Length > 0 && text[0] == '﻿' ? 1 : 0;
            for (; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            quoted = false;
                        }
                    }
                    else if (c != '\r')
                    {
                        // A line break inside quotes stays "\n": a Git checkout with CRLF would otherwise leave '\r' in the text.
                        field.Append(c);
                    }
                }
                else if (c == '"')
                {
                    quoted = true;
                }
                else if (c == ',')
                {
                    row.Add(field.ToString());
                    field.Clear();
                }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                    {
                        i++;
                    }

                    row.Add(field.ToString());
                    field.Clear();
                    if (row.Count > 1 || row[0].Length > 0)
                    {
                        yield return row;
                    }

                    row = new List<string>();
                }
                else
                {
                    field.Append(c);
                }
            }

            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString());
                yield return row;
            }
        }
    }
}
