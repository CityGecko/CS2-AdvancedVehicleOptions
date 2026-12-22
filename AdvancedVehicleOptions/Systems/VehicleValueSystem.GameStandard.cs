// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.Globalization;
using AdvancedVehicleOptions.Data;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// Vehicles from mods limited to what the game's own vehicles of the same kind have. The game's values are read from
    /// its vehicles, there is no list of numbers here.
    /// </summary>
    public partial class VehicleValueSystem
    {
        /// <summary>Plus the stiffness (Springs). Capacity, probability and size are the vehicle's character; noise and air pollution depend on its drive (electric or fuel).</summary>
        private static readonly string[] StandardFields =
        {
            nameof(VehicleValueEntry.MaxSpeed), nameof(VehicleValueEntry.Acceleration), nameof(VehicleValueEntry.Braking),
            nameof(VehicleValueEntry.TurningSlow), nameof(VehicleValueEntry.TurningFast),
        };

        private static bool IsFromMod(VehicleInfo info) => info.Origin == VehicleOrigin.ParadoxMods || info.Origin == VehicleOrigin.Local;

        /// <summary>Category and way of moving: a police helicopter is no standard for a police car.</summary>
        private static string StandardGroup(VehicleInfo info, ValueSnapshot o) =>
            $"{info.Category}:{(o.HasCar ? "car" : o.HasTrain ? "train" : o.HasWatercraft ? "ship" : o.HasHelicopter ? "helicopter" : "other")}";

        /// <summary>The mods' own values of the vehicles whose "original" is the game's standard at the moment (option NormalizeModVehicles).</summary>
        private readonly Dictionary<Entity, ValueSnapshot> m_ModOriginals = new Dictionary<Entity, ValueSnapshot>();

        /// <summary>Springs value (%) that gives a mod vehicle the standard stiffness, for the vehicles normalized by the option.</summary>
        private readonly Dictionary<Entity, float> m_StandardSprings = new Dictionary<Entity, float>();

        /// <summary>
        /// The changes that bring the mod vehicles down to the game's standard, from the values in use. Upper limits only:
        /// slower vehicles, and values the player has already lowered, stay.
        /// </summary>
        public VehicleValueFile GetGameStandardValues()
        {
            CaptureOriginals();
            var file = new VehicleValueFile();
            foreach (var (_, entry) in FindAboveStandard(withChanges: true)) file.Vehicles.Add(entry);
            return file;
        }

        /// <summary>Mod vehicles above the standard, each with the values that have to come down.</summary>
        private List<(Entity entity, VehicleValueEntry entry)> FindAboveStandard(bool withChanges)
        {
            List<VehicleInfo> catalog = GetCatalog();
            var standards = new Dictionary<string, List<VehicleValueEntry>>(StringComparer.Ordinal);
            foreach (VehicleInfo info in catalog)
            {
                if (IsFromMod(info) || !m_Originals.TryGetValue(info.Entity, out ValueSnapshot original)) continue;
                VehicleValueEntry game = StandardValues(info, original);
                string group = StandardGroup(info, original);
                AddStandard(standards, group + TrailerMark(info), game);
                // For trailers of a kind the game has none of (articulated bus), and the other way round.
                AddStandard(standards, group, game);
            }

            var found = new List<(Entity, VehicleValueEntry)>();
            foreach (VehicleInfo info in catalog)
            {
                if (!IsFromMod(info) || !m_Originals.TryGetValue(info.Entity, out ValueSnapshot original)) continue;
                string group = StandardGroup(info, original);
                if (!standards.TryGetValue(group + TrailerMark(info), out List<VehicleValueEntry> same) && !standards.TryGetValue(group, out same)) continue;

                VehicleValueEntry own = StandardValues(info, original);
                VehicleValueEntry changed = null;
                if (withChanges) m_Applied.TryGetValue(info.Entity, out changed);
                var entry = new VehicleValueEntry { Name = info.Name };
                foreach (string key in StandardFields)
                {
                    float limit = MostCommon(same, key);
                    float now = ReadNumber(changed, key);
                    if (float.IsNaN(now)) now = ReadNumber(own, key);
                    if (float.IsNaN(limit) || float.IsNaN(now) || now <= limit + 0.005f) continue;
                    NumberField f = Fields[key];
                    f.Set(entry, limit);
                    f.SetHas(entry, true);
                }

                // AVO's value is a percentage of the vehicle's own stiffness.
                float standardStiffness = MostCommon(same, nameof(VehicleValueEntry.Springs));
                float percent = ReadNumber(changed, nameof(VehicleValueEntry.Springs));
                if (float.IsNaN(percent)) percent = 100f;
                if (own.SpringsSpecified && !float.IsNaN(standardStiffness) && own.Springs * percent / 100f > standardStiffness + 0.05f)
                {
                    entry.Springs = Round(standardStiffness / own.Springs * 100f);
                    entry.SpringsSpecified = true;
                }

                if (!entry.IsEmpty) found.Add((info.Entity, entry));
            }

            return found;
        }

        /// <summary>The vehicle's values without AVO's changes; Springs is the stiffness itself here, not a percentage.</summary>
        private VehicleValueEntry StandardValues(VehicleInfo info, ValueSnapshot original)
        {
            VehicleValueEntry values = ReadEntry(info.Name, original, null, true);
            float stiffness = 0f;
            if (m_PrefabSystem.TryGetPrefab(info.Entity, out PrefabBase prefab))
            {
                if (prefab is CarBasePrefab car) stiffness = car.m_Stiffness;
                else if (prefab is BicyclePrefab bicycle) stiffness = bicycle.m_Stiffness;
            }

            if (m_StandardSprings.TryGetValue(info.Entity, out float normalized)) stiffness *= normalized / 100f;
            values.SpringsSpecified = original.HasSwaying && stiffness > 0f;
            values.Springs = stiffness;
            return values;
        }

        /// <summary>
        /// Option "normalize all workshop vehicles": the game's standard takes the place of the mods' own values, so it is
        /// what "default values" means and the player's changes apply on top. No file is written.
        /// </summary>
        private void NormalizeOriginals()
        {
            foreach (var kv in m_ModOriginals) m_Originals[kv.Key] = kv.Value;
            m_ModOriginals.Clear();
            m_StandardSprings.Clear();
            if (!(Mod.Settings?.NormalizeModVehicles ?? true)) return;

            foreach (var (entity, entry) in FindAboveStandard(withChanges: false))
            {
                ValueSnapshot o = m_Originals[entity];
                m_ModOriginals[entity] = o;
                if (entry.SpringsSpecified) m_StandardSprings[entity] = entry.Springs;
                m_Originals[entity] = Normalized(o, entry);
            }

            Mod.log.Info($"Option: {m_ModOriginals.Count} mod vehicles start from the game's standard");
        }

        private static ValueSnapshot Normalized(ValueSnapshot o, VehicleValueEntry v)
        {
            float speed = v.MaxSpeed / KmhPerMs;
            if (o.HasCar)
            {
                if (v.MaxSpeedSpecified) o.Car.m_MaxSpeed = speed;
                if (v.AccelerationSpecified) o.Car.m_Acceleration = v.Acceleration;
                if (v.BrakingSpecified) o.Car.m_Braking = v.Braking;
                o.Car.m_Turning = NormalizedTurning(o.Car.m_Turning, v);
            }
            else if (o.HasTrain)
            {
                if (v.MaxSpeedSpecified) o.Train.m_MaxSpeed = speed;
                if (v.AccelerationSpecified) o.Train.m_Acceleration = v.Acceleration;
                if (v.BrakingSpecified) o.Train.m_Braking = v.Braking;
                o.Train.m_Turning = NormalizedTurning(o.Train.m_Turning, v);
            }
            else if (o.HasWatercraft)
            {
                if (v.MaxSpeedSpecified) o.Watercraft.m_MaxSpeed = speed;
                if (v.AccelerationSpecified) o.Watercraft.m_Acceleration = v.Acceleration;
                if (v.BrakingSpecified) o.Watercraft.m_Braking = v.Braking;
                o.Watercraft.m_Turning = NormalizedTurning(o.Watercraft.m_Turning, v);
            }
            else if (o.HasAirplane)
            {
                if (v.MaxSpeedSpecified) o.Airplane.m_FlyingSpeed = new float2(math.min(o.Airplane.m_FlyingSpeed.x, speed), speed);
                if (v.AccelerationSpecified) o.Airplane.m_FlyingAcceleration = v.Acceleration;
                if (v.BrakingSpecified) o.Airplane.m_FlyingBraking = v.Braking;
            }
            else if (o.HasHelicopter)
            {
                if (v.MaxSpeedSpecified) o.Helicopter.m_FlyingMaxSpeed = speed;
                if (v.AccelerationSpecified) o.Helicopter.m_FlyingAcceleration = v.Acceleration;
            }

            if (v.SpringsSpecified && o.HasSwaying) ScaleSprings(ref o.Swaying, v.Springs / 100f);
            return o;
        }

        private static float2 NormalizedTurning(float2 turning, VehicleValueEntry v)
        {
            if (v.TurningSlowSpecified) turning.x = math.radians(v.TurningSlow);
            if (v.TurningFastSpecified) turning.y = math.radians(v.TurningFast);
            return turning;
        }

        /// <summary>The option was switched: apply at once (nothing to do before a city is loaded).</summary>
        public void OnNormalizeChanged()
        {
            if (m_Originals.Count == 0) return;
            NormalizeOriginals();
            ApplyFromFile("normalize option");
        }

        /// <summary>
        /// The preset stores the standard stiffness as a percentage of the mod's own one. With the option on it is already
        /// in the base value and must not count twice.
        /// </summary>
        private VehicleValueEntry WithoutStandardSprings(Entity e, VehicleValueEntry v)
        {
            if (!v.SpringsSpecified || !m_StandardSprings.TryGetValue(e, out float standard) || Math.Abs(v.Springs - standard) > 0.01f) return v;
            v = v.Copy();
            v.SpringsSpecified = false;
            return v;
        }

        private static string TrailerMark(VehicleInfo info) => info.IsTrailer ? ":trailer" : ":engine";

        private static void AddStandard(Dictionary<string, List<VehicleValueEntry>> standards, string group, VehicleValueEntry game)
        {
            if (!standards.TryGetValue(group, out List<VehicleValueEntry> list)) standards[group] = list = new List<VehicleValueEntry>();
            list.Add(game);
        }

        /// <summary>The value most vehicles have (neither the scooter nor the muscle cars set the standard); the higher one if several are as common.</summary>
        private static float MostCommon(List<VehicleValueEntry> vehicles, string field)
        {
            var counts = new Dictionary<float, int>();
            float best = float.NaN;
            foreach (VehicleValueEntry vehicle in vehicles)
            {
                float value = ReadNumber(vehicle, field);
                if (float.IsNaN(value)) continue;
                value = (float)Math.Round(value, 2);
                counts.TryGetValue(value, out int count);
                counts[value] = count + 1;
            }

            foreach (var kv in counts)
            {
                if (float.IsNaN(best) || kv.Value > counts[best] || (kv.Value == counts[best] && kv.Key > best)) best = kv.Key;
            }

            return best;
        }

        /// <summary>Puts the limits into the changes in use; everything else stays. Returns an error text or null.</summary>
        public string ApplyGameStandard(out int count)
        {
            count = 0;
            try
            {
                VehicleValueFile standard = GetGameStandardValues();
                KeepInExports(Localization.Get("BACKUP_MODVALUES"));
                VehicleValueFile values = LoadActiveValues() ?? new VehicleValueFile();
                foreach (VehicleValueEntry wanted in standard.Vehicles)
                {
                    VehicleValueEntry vanilla = GetValues(wanted.Name, vanilla: true);
                    if (vanilla == null) continue;
                    foreach (var (key, _) in NumberFields)
                    {
                        float value = ReadNumber(wanted, key);
                        if (!float.IsNaN(value)) ChangeIn(values, wanted.Name, vanilla, key, value.ToString(CultureInfo.InvariantCulture));
                    }
                }

                count = standard.Vehicles.Count;
                SaveActiveValues(values, "with mod vehicles at game standard", backupAlways: false);
                Mod.log.Info($"Game standard for {count} mod vehicles set in {ActiveSourceName}");
                ApplyFromFile("game standard");
                return null;
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Game standard for mod vehicles failed");
                return Localization.Get("ERROR_MODVALUES");
            }
        }
    }
}
