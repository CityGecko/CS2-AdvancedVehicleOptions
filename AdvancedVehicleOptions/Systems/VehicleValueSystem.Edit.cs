// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using AdvancedVehicleOptions.Data;
using Game.Economy;
using Game.Prefabs;
using Unity.Entities;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// Editing single values (used by the AVO window). Every change is stored (VehicleData.xml or the city's own values) and applied
    /// right away. A value equal to the game's default is taken out of the file again, so the file only holds
    /// real changes.
    /// </summary>
    public partial class VehicleValueSystem
    {
        /// <summary>Numeric fields in display order, with their group in the window.</summary>
        public static readonly (string key, string group)[] NumberFields =
        {
            (nameof(VehicleValueEntry.MaxSpeed), "Driving"),
            (nameof(VehicleValueEntry.Acceleration), "Driving"),
            (nameof(VehicleValueEntry.Braking), "Driving"),
            (nameof(VehicleValueEntry.TurningSlow), "Driving"),
            (nameof(VehicleValueEntry.TurningFast), "Driving"),
            (nameof(VehicleValueEntry.Capacity), "Properties"),
            (nameof(VehicleValueEntry.Probability), "Properties"),
            (nameof(VehicleValueEntry.Springs), "Suspension"),
            (nameof(VehicleValueEntry.Dampers), "Suspension"),
            (nameof(VehicleValueEntry.Lean), "Suspension"),
            (nameof(VehicleValueEntry.Nod), "Suspension"),
            (nameof(VehicleValueEntry.RoadWear), "Environment"),
            (nameof(VehicleValueEntry.Noise), "Environment"),
            (nameof(VehicleValueEntry.AirPollution), "Environment"),
        };

        private bool m_BackedUpThisSession;

        /// <summary>Goes up with every apply; the window reloads its data when it changes.</summary>
        public int AppliedVersion { get; private set; }

        /// <summary>The entry from VehicleData.xml that is in use for this vehicle (null = default values).</summary>
        public VehicleValueEntry GetEntry(string prefabName)
        {
            Entity e = FindPrefab(prefabName);
            return e != Entity.Null && m_Applied.TryGetValue(e, out VehicleValueEntry entry) ? entry : null;
        }

        /// <summary>Depots pick buses, cargo vehicles, maintenance and work vehicles by exact size class.</summary>
        public bool CanChangeSizeClass(string prefabName)
        {
            Entity e = FindPrefab(prefabName);
            return e != Entity.Null && m_Originals.TryGetValue(e, out ValueSnapshot o) && o.HasCar
                && !o.HasPublicTransport && !o.HasCargoTransport
                && !EntityManager.HasComponent<MaintenanceVehicleData>(e) && !EntityManager.HasComponent<WorkVehicleData>(e);
        }

        /// <summary>All goods some truck carries in the unmodified game (the choice for a truck's goods).</summary>
        public List<string> GetTruckGoods() => GoodsList(AllTruckGoods());

        public static List<string> GoodsList(Resource goods)
        {
            var names = new List<string>();
            for (ulong bit = 1; bit != 0 && bit < (ulong)Resource.Last; bit <<= 1)
            {
                if (((ulong)goods & bit) != 0) names.Add(((Resource)bit).ToString());
            }

            return names;
        }

        private Resource AllTruckGoods()
        {
            Resource allowed = Resource.NoResource;
            foreach (ValueSnapshot other in m_Originals.Values)
            {
                if (other.HasDeliveryTruck) allowed |= other.DeliveryTruck.m_TransportedResources;
            }

            return allowed;
        }

        /// <summary>
        /// Sets one value of a vehicle (field name as in VehicleData.xml), saves the file and applies it.
        /// Returns null on success, otherwise a short English reason for the log.
        /// </summary>
        public string SetField(string prefabName, string field, string value) =>
            SetField(prefabName, null, field, value);

        /// <summary>
        /// Same as above, and the value also goes to <paramref name="partners"/> (trailers, carriages, tractor):
        /// only where the field applies; one save and one apply for all.
        /// </summary>
        public string SetField(string prefabName, IEnumerable<string> partners, string field, string value)
        {
            Entity e = FindPrefab(prefabName);
            VehicleValueEntry vanilla = GetValues(prefabName, vanilla: true);
            if (e == Entity.Null || vanilla == null)
            {
                return $"'{prefabName}' is not a loaded vehicle";
            }

            try
            {
                VehicleValueFile file = LoadActiveValues() ?? new VehicleValueFile();
                string error = ChangeIn(file, prefabName, vanilla, field, value);
                if (error != null)
                {
                    return error;
                }

                var synced = new List<string>();
                if (partners != null)
                {
                    foreach (string partner in partners)
                    {
                        VehicleValueEntry partnerVanilla = partner == prefabName ? null : GetValues(partner, vanilla: true);
                        if (partnerVanilla != null && ChangeIn(file, partner, partnerVanilla, field, value) == null)
                        {
                            synced.Add(partner);
                        }
                    }
                }

                SaveActiveValues(file, "from the AVO window", backupAlways: false);
                Mod.log.Info($"Window: {prefabName}.{field} = '{value}' ({ActiveSourceName}){(synced.Count > 0 ? ", also " + string.Join(", ", synced) : string.Empty)}");
                ApplyFromFile("window");
                return null;
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, $"Setting {prefabName}.{field} failed");
                return ex.Message;
            }
        }

        /// <summary>Fields that follow the engine when trailers are synchronized (as in AVO for Cities: Skylines).</summary>
        public static bool IsSyncField(string field)
        {
            foreach (var (key, group) in NumberFields)
            {
                if (key == field) return group == "Driving" || group == "Suspension";
            }

            return false;
        }

        /// <summary>The value shown for a field: from the values in use, else the vehicle's current value. NaN if it does not apply.</summary>
        public float ShownValue(string prefabName, string field)
        {
            float inFile = ReadNumber(GetEntry(prefabName), field);
            return float.IsNaN(inFile) ? ReadNumber(GetValues(prefabName, vanilla: false), field) : inFile;
        }

        /// <summary>Copies the engine's driving and suspension values to its trailers/carriages (one save, one apply).</summary>
        public int SyncParts(string engine, List<string> parts)
        {
            if (parts == null || parts.Count == 0) return 0;
            VehicleValueFile file = LoadActiveValues() ?? new VehicleValueFile();
            int changed = 0;
            foreach (string part in parts)
            {
                VehicleValueEntry partVanilla = GetValues(part, vanilla: true);
                if (partVanilla == null) continue;
                foreach (var (key, _) in NumberFields)
                {
                    if (!IsSyncField(key)) continue;
                    float value = ShownValue(engine, key);
                    if (float.IsNaN(value) || float.IsNaN(ReadNumber(partVanilla, key))) continue;
                    if (Math.Abs(value - ShownValue(part, key)) < 0.005f) continue;
                    if (ChangeIn(file, part, partVanilla, key, value.ToString(CultureInfo.InvariantCulture)) == null) changed++;
                }
            }

            if (changed > 0)
            {
                SaveActiveValues(file, "from the AVO window", backupAlways: false);
                Mod.log.Info($"Window: {changed} values of {string.Join(", ", parts)} synchronized with {engine}");
                ApplyFromFile("sync parts");
            }

            return changed;
        }

        private static string ChangeIn(VehicleValueFile file, string prefabName, VehicleValueEntry vanilla, string field, string value)
        {
            VehicleValueEntry entry = file.Vehicles.Find(v => v != null && v.Name == prefabName);
            bool added = entry == null;
            if (added)
            {
                entry = new VehicleValueEntry { Name = prefabName };
                file.Vehicles.Add(entry);
            }

            string error = Change(entry, vanilla, field, value ?? string.Empty);
            if (error != null || entry.IsEmpty)
            {
                if (added || entry.IsEmpty) file.Vehicles.Remove(entry);
            }

            return error;
        }

        private static string Change(VehicleValueEntry entry, VehicleValueEntry vanilla, string field, string value)
        {
            switch (field)
            {
                case nameof(VehicleValueEntry.Spawn):
                    if (!bool.TryParse(value, out bool spawn)) return $"'{value}' is not true/false";
                    entry.Spawn = spawn;
                    entry.SpawnSpecified = !spawn;
                    return null;

                case nameof(VehicleValueEntry.SizeClass):
                    entry.SizeClass = string.IsNullOrWhiteSpace(value) || string.Equals(value, vanilla.SizeClass, StringComparison.OrdinalIgnoreCase)
                        ? null
                        : value.Trim();
                    return null;

                case nameof(VehicleValueEntry.Goods):
                    var chosen = new HashSet<string>(value.Split(new[] { ',', ' ', ';', '|' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
                    var original = new HashSet<string>(
                        (vanilla.Goods ?? string.Empty).Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
                    if (chosen.Count == 0) return Localization.Get("ERROR_MIN_GOODS");
                    entry.Goods = chosen.SetEquals(original) ? null : string.Join(", ", chosen);
                    return null;
            }

            if (!Fields.TryGetValue(field, out NumberField f))
            {
                return $"unknown field '{field}'";
            }

            if (!f.Has(vanilla))
            {
                return $"{field} does not apply to this vehicle";
            }

            if (string.IsNullOrWhiteSpace(value))
            {
                f.SetHas(entry, false);
                return null;
            }

            if (!float.TryParse(value.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float number)
                || float.IsNaN(number) || float.IsInfinity(number))
            {
                return Localization.Get("ERROR_NUMBER", value);
            }

            if (f.Integer)
            {
                number = (float)Math.Round(number);
            }

            bool isDefault = Math.Abs(number - f.Get(vanilla)) < 0.005f;
            f.Set(entry, number);
            f.SetHas(entry, !isDefault);
            return null;
        }

        private struct NumberField
        {
            public Func<VehicleValueEntry, float> Get;
            public Action<VehicleValueEntry, float> Set;
            public Func<VehicleValueEntry, bool> Has;
            public Action<VehicleValueEntry, bool> SetHas;
            public bool Integer;
        }

        /// <summary>Reads a numeric field of an entry (NaN if the entry does not have it).</summary>
        public static float ReadNumber(VehicleValueEntry entry, string field) =>
            entry != null && Fields.TryGetValue(field, out NumberField f) && f.Has(entry) ? f.Get(entry) : float.NaN;

        private static readonly Dictionary<string, NumberField> Fields = new Dictionary<string, NumberField>(StringComparer.Ordinal)
        {
            [nameof(VehicleValueEntry.MaxSpeed)] = new NumberField { Get = v => v.MaxSpeed, Set = (v, x) => v.MaxSpeed = x, Has = v => v.MaxSpeedSpecified, SetHas = (v, b) => v.MaxSpeedSpecified = b },
            [nameof(VehicleValueEntry.Acceleration)] = new NumberField { Get = v => v.Acceleration, Set = (v, x) => v.Acceleration = x, Has = v => v.AccelerationSpecified, SetHas = (v, b) => v.AccelerationSpecified = b },
            [nameof(VehicleValueEntry.Braking)] = new NumberField { Get = v => v.Braking, Set = (v, x) => v.Braking = x, Has = v => v.BrakingSpecified, SetHas = (v, b) => v.BrakingSpecified = b },
            [nameof(VehicleValueEntry.TurningSlow)] = new NumberField { Get = v => v.TurningSlow, Set = (v, x) => v.TurningSlow = x, Has = v => v.TurningSlowSpecified, SetHas = (v, b) => v.TurningSlowSpecified = b },
            [nameof(VehicleValueEntry.TurningFast)] = new NumberField { Get = v => v.TurningFast, Set = (v, x) => v.TurningFast = x, Has = v => v.TurningFastSpecified, SetHas = (v, b) => v.TurningFastSpecified = b },
            [nameof(VehicleValueEntry.Capacity)] = new NumberField { Get = v => v.Capacity, Set = (v, x) => v.Capacity = (int)x, Has = v => v.CapacitySpecified, SetHas = (v, b) => v.CapacitySpecified = b, Integer = true },
            [nameof(VehicleValueEntry.Probability)] = new NumberField { Get = v => v.Probability, Set = (v, x) => v.Probability = (int)x, Has = v => v.ProbabilitySpecified, SetHas = (v, b) => v.ProbabilitySpecified = b, Integer = true },
            [nameof(VehicleValueEntry.Springs)] = new NumberField { Get = v => v.Springs, Set = (v, x) => v.Springs = x, Has = v => v.SpringsSpecified, SetHas = (v, b) => v.SpringsSpecified = b },
            [nameof(VehicleValueEntry.Dampers)] = new NumberField { Get = v => v.Dampers, Set = (v, x) => v.Dampers = x, Has = v => v.DampersSpecified, SetHas = (v, b) => v.DampersSpecified = b },
            [nameof(VehicleValueEntry.Lean)] = new NumberField { Get = v => v.Lean, Set = (v, x) => v.Lean = x, Has = v => v.LeanSpecified, SetHas = (v, b) => v.LeanSpecified = b },
            [nameof(VehicleValueEntry.Nod)] = new NumberField { Get = v => v.Nod, Set = (v, x) => v.Nod = x, Has = v => v.NodSpecified, SetHas = (v, b) => v.NodSpecified = b },
            [nameof(VehicleValueEntry.RoadWear)] = new NumberField { Get = v => v.RoadWear, Set = (v, x) => v.RoadWear = x, Has = v => v.RoadWearSpecified, SetHas = (v, b) => v.RoadWearSpecified = b },
            [nameof(VehicleValueEntry.Noise)] = new NumberField { Get = v => v.Noise, Set = (v, x) => v.Noise = x, Has = v => v.NoiseSpecified, SetHas = (v, b) => v.NoiseSpecified = b },
            [nameof(VehicleValueEntry.AirPollution)] = new NumberField { Get = v => v.AirPollution, Set = (v, x) => v.AirPollution = x, Has = v => v.AirPollutionSpecified, SetHas = (v, b) => v.AirPollutionSpecified = b },
        };
    }
}
