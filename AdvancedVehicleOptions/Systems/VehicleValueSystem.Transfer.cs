// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using AdvancedVehicleOptions.Data;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// Export and import of the player's changes as one file, with a tag (free text: what are these values for).
    /// The files are in ModsData\AdvancedVehicleOptions\Exports; a file from somebody else is put there to import it.
    /// </summary>
    public partial class VehicleValueSystem
    {
        private const int MaxTagLength = 100;

        /// <summary>Option "Automatically back up settings".</summary>
        public static bool AutoBackup => Mod.Settings?.AutoBackup ?? true;

        /// <summary>Option "Number of automatic backups".</summary>
        private static int BackupLimit => Math.Min(Setting.kMaxBackups, Math.Max(1, Mod.Settings?.MaxBackups ?? Setting.kDefaultBackups));

        public static string ExportFolder => Path.Combine(DataFolder, "Exports");

        /// <summary>One file of the export folder. <see cref="Values"/> is null if it cannot be read.</summary>
        public class ExportFile
        {
            public string FileName;
            public DateTime Written;
            public VehicleValueFile Values;

            /// <summary>Date of the export; the file date for files without one.</summary>
            public string Date => !string.IsNullOrEmpty(Values?.Exported)
                ? Values.Exported
                : Written.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

            /// <summary>What the list shows: the tag, or the file name without one.</summary>
            public string Title => string.IsNullOrEmpty(Values?.Tag) ? FileName : Values.Tag;
        }

        /// <summary>Title of the file that holds the values from before the last reset, import or switch to all cities (empty: there were none).</summary>
        public string KeptAs { get; private set; } = string.Empty;

        /// <summary>All files of the export folder, newest first.</summary>
        public List<ExportFile> GetExportFiles()
        {
            var list = new List<ExportFile>();
            try
            {
                if (Directory.Exists(ExportFolder))
                {
                    foreach (string path in Directory.GetFiles(ExportFolder, "*.xml"))
                    {
                        list.Add(ReadExportFile(path));
                    }
                }
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Reading the export folder failed");
            }

            list.Sort((a, b) =>
            {
                // A changed tag writes the file again, so the file date only decides within the same minute.
                int byDate = string.CompareOrdinal(b.Date, a.Date);
                return byDate != 0 ? byDate : b.Written.CompareTo(a.Written);
            });
            return list;
        }

        /// <summary>Reads one file of the export folder (only the name counts, a path is ignored). Null if it does not exist.</summary>
        public ExportFile GetExportFile(string fileName)
        {
            string path = string.IsNullOrEmpty(fileName) ? null : Path.Combine(ExportFolder, Path.GetFileName(fileName));
            return path != null && File.Exists(path) ? ReadExportFile(path) : null;
        }

        private static ExportFile ReadExportFile(string path)
        {
            var file = new ExportFile { FileName = Path.GetFileName(path), Written = File.GetLastWriteTime(path) };
            try
            {
                VehicleValueFile values = VehicleValueFile.Load(path);
                if (values.Version > VehicleValueFile.CurrentVersion)
                {
                    Mod.log.Warn($"{file.FileName} was written by a newer AVO evo (format {values.Version})");
                    return file;
                }

                RemoveUnusable(values);
                file.Values = values;
            }
            catch (Exception ex)
            {
                Mod.log.Warn($"{file.FileName} cannot be read: {ex.Message}");
            }

            return file;
        }

        /// <summary>Drops entries without a name or value, and all but the last entry of the same vehicle.</summary>
        private static void RemoveUnusable(VehicleValueFile values)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = values.Vehicles.Count - 1; i >= 0; i--)
            {
                VehicleValueEntry entry = values.Vehicles[i];
                if (entry == null || string.IsNullOrEmpty(entry.Name) || entry.IsEmpty || !seen.Add(entry.Name))
                {
                    values.Vehicles.RemoveAt(i);
                }
            }
        }

        /// <summary>Writes the changes in use (of this city or of all cities) to a new file. Returns an error text or null.</summary>
        public string ExportChanges(string tag, out string fileName)
        {
            fileName = null;
            try
            {
                VehicleValueFile values = LoadActiveValues();
                if (values != null) RemoveUnusable(values);
                if (values == null || values.Vehicles.Count == 0)
                {
                    return Localization.Get("ERROR_EXPORT_EMPTY");
                }

                fileName = WriteExport(values, tag, automatic: false);
                return null;
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Export failed");
                return Localization.Get("ERROR_EXPORT");
            }
        }

        /// <summary>
        /// Replaces the changes in use by those of an export file; the old ones are kept in the export folder.
        /// Vehicles that are not loaded stay in the values and take effect once they are there. Returns an error text or null.
        /// </summary>
        public string ImportChanges(string fileName, out int count)
        {
            count = 0;
            try
            {
                VehicleValueFile values = GetExportFile(fileName)?.Values;
                if (values == null || values.Vehicles.Count == 0)
                {
                    return Localization.Get("ERROR_IMPORT_FILE");
                }

                string tag = values.Tag;
                // The tag describes the file. After the next change it would no longer be true for the values in use.
                values.Tag = null;
                values.Exported = null;
                values.Automatic = false;
                count = values.Vehicles.Count;
                KeepInExports(Localization.Get("BACKUP_IMPORT"));
                SaveActiveValues(values, $"after import of {Path.GetFileName(fileName)}", backupAlways: false);
                Mod.log.Info($"Import: {count} entries from {Path.GetFileName(fileName)} (tag '{tag}') into {ActiveSourceName}");
                ApplyFromFile("import");
                return null;
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Import failed");
                return Localization.Get("ERROR_IMPORT");
            }
        }

        /// <summary>
        /// Before all values are replaced or dropped: keeps them as a file in the import list, so the player can take them back.
        /// Nothing is written if there are no changes or a file with the same values is already there.
        /// </summary>
        private void KeepInExports(string tag)
        {
            KeptAs = string.Empty;
            VehicleValueFile values = LoadActiveValues();
            if (values == null) return;
            RemoveUnusable(values);
            if (values.Vehicles.Count == 0) return;

            string content = ContentOf(values);
            ExportFile same = GetExportFiles().Find(f => f.Values != null && ContentOf(f.Values) == content);
            if (same != null)
            {
                KeptAs = same.Title;
                Mod.log.Info($"No backup needed: the same values are already in {same.FileName}");
                return;
            }

            if (!AutoBackup)
            {
                Mod.log.Info("No backup: switched off in the options");
                return;
            }

            string written = WriteExport(values, tag, automatic: true);
            KeptAs = values.Tag;
            DeleteOldBackups(written);
        }

        /// <summary>Marked as automatic and still with the file name AVO gave it: a file renamed by the player is theirs.</summary>
        private static bool IsOwnBackup(ExportFile file)
        {
            if (file.Values == null || !file.Values.Automatic) return false;
            Match stamp = Regex.Match(file.FileName, @"_(\d{8}-\d{6})\.xml$");
            return stamp.Success && file.FileName == ExportName(file.Values.Tag, stamp.Groups[1].Value);
        }

        /// <summary>
        /// Keeps the newest automatic backups (option "Number of automatic backups"). Files exported by the player and
        /// backups with a tag or file name changed by the player are never touched.
        /// </summary>
        private void DeleteOldBackups(string newest)
        {
            int keep = BackupLimit;
            List<ExportFile> backups = GetExportFiles().FindAll(f => IsOwnBackup(f) && f.FileName != newest);
            for (int i = keep - 1; i < backups.Count; i++)
            {
                try
                {
                    File.Delete(Path.Combine(ExportFolder, backups[i].FileName));
                    Mod.log.Info($"Deleted the old automatic backup {backups[i].FileName} (limit {keep})");
                }
                catch (Exception ex)
                {
                    Mod.log.Warn($"The old backup {backups[i].FileName} could not be deleted: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Changes the tag of an export file. Files named by AVO get a matching new name, others keep theirs.
        /// Returns an error text or null.
        /// </summary>
        public string RenameExport(string fileName, string tag, out string newName)
        {
            newName = fileName;
            try
            {
                ExportFile file = GetExportFile(fileName);
                if (file?.Values == null)
                {
                    return Localization.Get("ERROR_TAG_FILE");
                }

                string date = file.Date;
                file.Values.Tag = CleanTag(tag);
                // The player has named it: it is their file now, AVO does not delete it any more.
                file.Values.Automatic = false;
                file.Values.Exported = date;
                string path = Path.Combine(ExportFolder, file.FileName);
                file.Values.Save(path, ExportComment);
                Match stamp = Regex.Match(file.FileName, @"^AVO_(?:.*_)?(\d{8}-\d{6})\.xml$");
                if (stamp.Success)
                {
                    string target = ExportName(file.Values.Tag, stamp.Groups[1].Value);
                    if (!File.Exists(Path.Combine(ExportFolder, target)))
                    {
                        File.Move(path, Path.Combine(ExportFolder, target));
                        newName = target;
                    }
                }

                Mod.log.Info($"Tag of {fileName} changed to '{file.Values.Tag}', file name {newName}");
                return null;
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Changing the tag failed");
                return Localization.Get("ERROR_TAG");
            }
        }

        /// <summary>Deletes one file of the export folder. Returns an error text or null.</summary>
        public string DeleteExport(string fileName)
        {
            try
            {
                ExportFile file = GetExportFile(fileName);
                if (file == null)
                {
                    return Localization.Get("ERROR_FILE_GONE");
                }

                File.Delete(Path.Combine(ExportFolder, file.FileName));
                Mod.log.Info($"Deleted {file.FileName} (tag '{file.Values?.Tag}')");
                return null;
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Deleting the file failed");
                return Localization.Get("ERROR_DELETE");
            }
        }

        /// <summary>The vehicles of a file as text, without tag and date.</summary>
        private static string ContentOf(VehicleValueFile file) => new VehicleValueFile { Vehicles = file.Vehicles }.ToXml();

        private const string ExportComment =
            "AVO evo export. To import it, put the file into ModsData/AdvancedVehicleOptions/Exports. Speeds in km/h, suspension and environment in % of the default.";

        private static string ExportName(string tag, string stamp)
        {
            string part = FileNamePart(tag);
            return $"AVO_{(part.Length > 0 ? part + "_" : string.Empty)}{stamp}.xml";
        }

        private string WriteExport(VehicleValueFile values, string tag, bool automatic)
        {
            DateTime now = DateTime.Now;
            values.Tag = CleanTag(tag);
            values.Automatic = automatic;
            values.Exported = now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            Directory.CreateDirectory(ExportFolder);
            string fileName = ExportName(values.Tag, now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            values.Save(Path.Combine(ExportFolder, fileName), ExportComment);
            Mod.log.Info($"Export: {values.Vehicles.Count} entries from {ActiveSourceName} -> {fileName}, tag '{values.Tag}'");
            return fileName;
        }

        private static string CleanTag(string tag)
        {
            var text = new StringBuilder();
            foreach (char c in (tag ?? string.Empty).Trim())
            {
                if (text.Length >= MaxTagLength) break;
                // Control characters and half surrogate pairs are not allowed in XML.
                if (!char.IsControl(c) && !char.IsSurrogate(c)) text.Append(c);
            }

            return text.Length == 0 ? null : text.ToString();
        }

        /// <summary>The tag as part of a file name: letters and digits, everything else becomes "-".</summary>
        private static string FileNamePart(string tag)
        {
            var text = new StringBuilder();
            foreach (char c in tag ?? string.Empty)
            {
                if (text.Length >= 40) break;
                if (char.IsLetterOrDigit(c)) text.Append(c);
                else if (text.Length > 0 && text[text.Length - 1] != '-') text.Append('-');
            }

            return text.ToString().Trim('-');
        }
    }
}
