// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using AdvancedVehicleOptions.Data;
using Colossal.Serialization.Entities;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// Where the values come from: the shared file VehicleData.xml (all cities) or values of this city only,
    /// stored in the savegame. Without the mod, the game skips our block in the savegame and loads normally.
    /// </summary>
    public partial class VehicleValueSystem : IDefaultSerializable, ISerializable
    {
        private const int SaveVersion = 1;

        /// <summary>Values of the loaded city; null = the city uses the shared file.</summary>
        private VehicleValueFile m_CityValues;

        /// <summary>True if the loaded city has its own values (saved in the savegame).</summary>
        public bool UsesCityValues => m_CityValues != null;

        /// <summary>The values in use right now (a copy; changing it changes nothing). Null if there are none.</summary>
        private VehicleValueFile LoadActiveValues()
        {
            if (m_CityValues != null)
            {
                return VehicleValueFile.FromXml(m_CityValues.ToXml());
            }

            return File.Exists(VehicleFilePath) ? VehicleValueFile.Load(VehicleFilePath) : null;
        }

        private string ActiveSourceName => m_CityValues != null ? "city values (savegame)" : VehicleFileName;

        /// <summary>
        /// Stores changed values where they came from. The shared file gets a backup first:
        /// always with <paramref name="backupAlways"/> (resets), otherwise once per game session; never if the option is off.
        /// Returns the backup file name, if one was written.
        /// </summary>
        private string SaveActiveValues(VehicleValueFile values, string comment, bool backupAlways)
        {
            if (m_CityValues != null)
            {
                m_CityValues = values;
                return null;
            }

            string path = VehicleFilePath;
            string backup = null;
            Directory.CreateDirectory(DataFolder);
            if (AutoBackup && File.Exists(path) && (backupAlways || !m_BackedUpThisSession))
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                backup = Path.Combine(DataFolder, $"VehicleData_backup_{stamp}.xml");
                File.Copy(path, backup, true);
                m_BackedUpThisSession = true;
                DeleteOldFileBackups();
            }

            values.Save(path, $"AVO evo values, saved {DateTime.Now:yyyy-MM-dd HH:mm} {comment}. Speeds in km/h, suspension and environment in % of the default.");
            return backup == null ? null : Path.GetFileName(backup);
        }

        /// <summary>Keeps the newest backups of VehicleData.xml. Only files with exactly the name AVO gives them count.</summary>
        private static void DeleteOldFileBackups()
        {
            try
            {
                var backups = new List<string>();
                foreach (string path in Directory.GetFiles(DataFolder, "VehicleData_backup_*.xml"))
                {
                    if (Regex.IsMatch(Path.GetFileName(path), @"^VehicleData_backup_\d{8}-\d{6}\.xml$")) backups.Add(path);
                }

                // The date is part of the name: newest first.
                backups.Sort((a, b) => string.CompareOrdinal(Path.GetFileName(b), Path.GetFileName(a)));
                for (int i = BackupLimit; i < backups.Count; i++)
                {
                    File.Delete(backups[i]);
                    Mod.log.Info($"Deleted the old automatic backup {Path.GetFileName(backups[i])} (limit {BackupLimit})");
                }
            }
            catch (Exception ex)
            {
                Mod.log.Warn($"Old backups of {VehicleFileName} could not be deleted: {ex.Message}");
            }
        }

        /// <summary>
        /// Switches the loaded city to its own values (starting as a copy of the shared file) or back to the shared file
        /// (the city's own values are dropped, a copy stays in the import list). Takes effect at once; it is stored with the next save.
        /// Returns an error text or null.
        /// </summary>
        public string UseCityValues(bool on)
        {
            if (on == UsesCityValues)
            {
                return null;
            }

            if (on)
            {
                m_CityValues = File.Exists(VehicleFilePath) ? VehicleValueFile.Load(VehicleFilePath) : new VehicleValueFile();
                Mod.log.Info($"This city now uses its own values ({m_CityValues.Vehicles.Count} entries copied from {VehicleFileName})");
            }
            else
            {
                try
                {
                    // Nothing is lost if the city only had an unchanged copy of the values for all cities.
                    KeptAs = string.Empty;
                    if (!File.Exists(VehicleFilePath) || ContentOf(VehicleValueFile.Load(VehicleFilePath)) != ContentOf(m_CityValues))
                    {
                        KeepInExports(Localization.Get("BACKUP_CITY"));
                    }
                }
                catch (Exception ex)
                {
                    Mod.log.Error(ex, "City values could not be written to the export folder - they stay in use");
                    return Localization.Get("ERROR_CITY_KEEP");
                }

                Mod.log.Info($"This city uses {VehicleFileName} again ({m_CityValues.Vehicles.Count} city entries dropped)");
                m_CityValues = null;
            }

            ApplyFromFile(on ? "city values on" : "city values off");
            return null;
        }

        // ------------------------------------------------------------------ savegame

        public void Serialize<TWriter>(TWriter writer)
            where TWriter : IWriter
        {
            writer.Write(SaveVersion);
            writer.Write(m_CityValues != null);
            writer.Write(m_CityValues != null ? m_CityValues.ToXml() : string.Empty);
            Mod.log.Info($"Saved with the city: {(m_CityValues != null ? $"own values, {m_CityValues.Vehicles.Count} entries" : "no own values (shared file)")}");
        }

        public void Deserialize<TReader>(TReader reader)
            where TReader : IReader
        {
            m_CityValues = null;
            reader.Read(out int version);
            reader.Read(out bool hasValues);
            reader.Read(out string xml);
            if (version > SaveVersion)
            {
                Mod.log.Warn($"City values were saved by a newer AVO evo (format {version}) - using {VehicleFileName}");
                return;
            }

            if (hasValues)
            {
                try
                {
                    m_CityValues = VehicleValueFile.FromXml(xml);
                    Mod.log.Info($"City has its own values: {m_CityValues.Vehicles.Count} entries");
                }
                catch (Exception ex)
                {
                    Mod.log.Error(ex, $"City values in the savegame could not be read - using {VehicleFileName}");
                }
            }
        }

        /// <summary>New city, or a savegame without AVO evo data: the shared file is used.</summary>
        public void SetDefaults(Context context)
        {
            m_CityValues = null;
        }
    }
}
