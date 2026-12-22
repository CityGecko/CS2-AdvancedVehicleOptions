// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using AdvancedVehicleOptions.Data;
using Colossal.UI.Binding;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>Import / export page of the AVO window.</summary>
    public partial class VehicleUISystem
    {
        private ValueBinding<bool> m_AutoBackup;
        private RawValueBinding m_ExportFiles;
        private RawValueBinding m_ExportFile;
        private List<VehicleValueSystem.ExportFile> m_Files = new List<VehicleValueSystem.ExportFile>();
        /// <summary>Stands for the built-in realistic values in the list (not a possible file name).</summary>
        private const string RealisticEntry = "*realistic";

        /// <summary>Stands for "mod vehicles at the game's standard" in the list.</summary>
        private const string GameStandardEntry = "*gamestandard";

        private string m_ChosenFile = string.Empty;

        private void AddTransferBindings()
        {
            AddBinding(m_AutoBackup = new ValueBinding<bool>(kGroup, "autoBackup", VehicleValueSystem.AutoBackup));
            AddBinding(m_ExportFiles = new RawValueBinding(kGroup, "exportFiles", WriteExportFiles));
            AddBinding(m_ExportFile = new RawValueBinding(kGroup, "exportFile", WriteExportFile));
            AddBinding(new TriggerBinding(kGroup, "readExports", () =>
            {
                m_Message.Update(string.Empty);
                ReadExports();
            }));
            AddBinding(new TriggerBinding<string>(kGroup, "chooseExport", ChooseExport));
            AddBinding(new TriggerBinding<string>(kGroup, "export", tag =>
            {
                string error = m_Values.ExportChanges(tag, out string fileName);
                m_Message.Update(error == null ? $"EXPORTED:{fileName}" : "!" + error);
                if (error != null) return;
                m_ChosenFile = fileName;
                ReadExports();
            }));
            AddBinding(new TriggerBinding<string>(kGroup, "import", fileName =>
            {
                string error = m_Values.ImportChanges(fileName, out int count);
                m_Message.Update(error == null ? $"IMPORTED:{count}:{m_Values.KeptAs}" : "!" + error);
                // The values before the import are a new file in the list.
                ReadExports();
            }));
            AddBinding(new TriggerBinding(kGroup, "applyRealistic", () =>
            {
                string error = m_Values.ApplyRealisticValues(out int count);
                m_Message.Update(error == null ? $"REALISTIC:{count}:{m_Values.KeptAs}" : "!" + error);
                ReadExports();
            }));
            AddBinding(new TriggerBinding(kGroup, "applyGameStandard", () =>
            {
                string error = m_Values.ApplyGameStandard(out int count);
                m_Message.Update(error == null ? $"MODVALUES:{count}:{m_Values.KeptAs}" : "!" + error);
                ReadExports();
            }));
            AddBinding(new TriggerBinding<string, string>(kGroup, "renameExport", (fileName, tag) =>
            {
                string error = m_Values.RenameExport(fileName, tag, out string newName);
                m_Message.Update(error == null ? string.Empty : "!" + error);
                if (m_ChosenFile == fileName) m_ChosenFile = newName;
                ReadExports();
            }));
            AddBinding(new TriggerBinding<string>(kGroup, "deleteExport", fileName =>
            {
                string error = m_Values.DeleteExport(fileName);
                m_Message.Update(error == null ? "DELETED" : "!" + error);
                ReadExports();
            }));
            AddBinding(new TriggerBinding(kGroup, "openExportFolder", OpenExportFolder));
        }

        private void ReadExports()
        {
            m_Files = m_Values.GetExportFiles();
            // On top of the list: what is built into AVO, with the same preview as a file.
            m_Files.Insert(0, new VehicleValueSystem.ExportFile { FileName = RealisticEntry, Values = m_Values.GetRealisticValues() });
            m_Files.Insert(1, new VehicleValueSystem.ExportFile { FileName = GameStandardEntry, Values = m_Values.GetGameStandardValues() });
            if (!m_Files.Exists(f => f.FileName == m_ChosenFile))
            {
                m_ChosenFile = RealisticEntry;
            }

            m_ExportFiles.Update();
            m_ExportFile.Update();
        }

        private void ChooseExport(string fileName)
        {
            // A file that just got a new name (tag changed by the same click) stays chosen.
            if (!m_Files.Exists(f => f.FileName == fileName)) return;
            m_ChosenFile = fileName;
            m_ExportFile.Update();
        }

        private void OpenExportFolder()
        {
            try
            {
                System.IO.Directory.CreateDirectory(VehicleValueSystem.ExportFolder);
                System.Diagnostics.Process.Start(VehicleValueSystem.ExportFolder);
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Open export folder failed");
            }
        }

        private void WriteFileHead(IJsonWriter writer, VehicleValueSystem.ExportFile file)
        {
            writer.PropertyName("file");
            writer.Write(file.FileName);
            writer.PropertyName("tag");
            writer.Write(file.Values?.Tag ?? string.Empty);
            writer.PropertyName("date");
            writer.Write(file.Date);
            writer.PropertyName("count");
            writer.Write(file.Values?.Vehicles.Count ?? 0);
            writer.PropertyName("builtIn");
            writer.Write(file.FileName == RealisticEntry || file.FileName == GameStandardEntry);
            writer.PropertyName("readable");
            writer.Write(file.Values != null);
        }

        private void WriteExportFiles(IJsonWriter writer)
        {
            writer.ArrayBegin((uint)m_Files.Count);
            foreach (VehicleValueSystem.ExportFile file in m_Files)
            {
                writer.TypeBegin("avo.ExportFile");
                WriteFileHead(writer, file);
                writer.TypeEnd();
            }

            writer.ArrayEnd();
        }

        /// <summary>The chosen file with everything it would change, in the order of the vehicle list.</summary>
        private void WriteExportFile(IJsonWriter writer)
        {
            VehicleValueSystem.ExportFile file = m_Files.Find(f => f.FileName == m_ChosenFile);
            if (file == null)
            {
                writer.WriteNull();
                return;
            }

            var rows = new List<(VehicleValueEntry entry, VehicleInfo info)>();
            if (file.Values != null)
            {
                var open = new Dictionary<string, VehicleValueEntry>(StringComparer.Ordinal);
                foreach (VehicleValueEntry entry in file.Values.Vehicles) open[entry.Name] = entry;
                foreach (VehicleInfo info in m_Catalog)
                {
                    if (open.TryGetValue(info.Name, out VehicleValueEntry entry))
                    {
                        rows.Add((entry, info));
                        open.Remove(info.Name);
                    }
                }

                // Missing DLC or asset: at the end.
                foreach (VehicleValueEntry entry in open.Values) rows.Add((entry, null));
            }

            writer.TypeBegin("avo.ExportContent");
            WriteFileHead(writer, file);
            writer.PropertyName("vehicles");
            writer.ArrayBegin((uint)rows.Count);
            foreach (var (entry, info) in rows)
            {
                var numbers = new List<string>();
                foreach (var (key, _) in VehicleValueSystem.NumberFields)
                {
                    float number = VehicleValueSystem.ReadNumber(entry, key);
                    if (!float.IsNaN(number) && !float.IsInfinity(number)) numbers.Add(key);
                }

                writer.TypeBegin("avo.ExportVehicle");
                writer.PropertyName("name");
                writer.Write(entry.Name);
                writer.PropertyName("displayName");
                writer.Write(info?.DisplayName ?? entry.Name);
                writer.PropertyName("category");
                writer.Write(info?.Category.ToString() ?? string.Empty);
                writer.PropertyName("icon");
                writer.Write(info?.Icon ?? string.Empty);
                writer.PropertyName("loaded");
                writer.Write(info != null);
                writer.PropertyName("numbers");
                writer.ArrayBegin((uint)numbers.Count);
                foreach (string key in numbers)
                {
                    writer.TypeBegin("avo.ExportNumber");
                    writer.PropertyName("key");
                    writer.Write(key);
                    writer.PropertyName("value");
                    writer.Write(VehicleValueSystem.ReadNumber(entry, key));
                    writer.TypeEnd();
                }

                writer.ArrayEnd();
                writer.PropertyName("spawnOff");
                writer.Write(entry.SpawnSpecified && !entry.Spawn);
                writer.PropertyName("sizeClass");
                writer.Write(entry.SizeClass ?? string.Empty);
                writer.PropertyName("goods");
                writer.Write(!string.IsNullOrWhiteSpace(entry.Goods));
                writer.PropertyName("colors");
                writer.Write(entry.Colors != null && entry.Colors.Count > 0);
                writer.TypeEnd();
            }

            writer.ArrayEnd();
            writer.TypeEnd();
        }
    }
}
