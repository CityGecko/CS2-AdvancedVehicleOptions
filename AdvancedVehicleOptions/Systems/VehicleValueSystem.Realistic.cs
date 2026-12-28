// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using AdvancedVehicleOptions.Data;
using Unity.Entities;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// Realistic maximum speed, acceleration and braking, by kind of vehicle (so vehicles from mods get them too).
    /// Values, sources and decisions: docs/REALISTIC-VALUES.md.
    /// </summary>
    public partial class VehicleValueSystem
    {
        private static readonly string[] RealisticFields =
        {
            nameof(VehicleValueEntry.MaxSpeed), nameof(VehicleValueEntry.Acceleration), nameof(VehicleValueEntry.Braking),
        };

        /// <summary>Cargo a van carries at most; trucks and semi-trailers of the game start at 20 t, its vans have 4 t.</summary>
        private const int MaxVanCargo = 8000;

        /// <summary>
        /// The game's speed signs show half the speed the vehicles may drive (EU_Speedlimit40 = 80 km/h). The real speeds
        /// below are meant as on the signs, so a truck at 90 drives next to cars on a road signed 90 as in reality.
        /// </summary>
        private const float GameKmhPerSignKmh = 2f;

        /// <summary>Real values in km/h (as on the signs), m/s², m/s² - or null if the vehicle keeps the game's values.</summary>
        private static (float speed, float acceleration, float braking)? RealisticValues(VehicleInfo info, ValueSnapshot o)
        {
            if (o.HasCar)
            {
                float gameSpeed = o.Car.m_MaxSpeed * KmhPerMs;
                switch (info.Category)
                {
                    case VehicleCategory.PrivateCar:
                        if (info.IsTrailer) return (100f, 2.5f, 6f);
                        // Below 80 km/h the game does not pick a car for some trips: only vehicles that are below it anyway (scooter).
                        if (gameSpeed < 80f) return (45f, 2.5f, 5f);
                        return gameSpeed > 251f ? (220f, 4.5f, 7f) : (180f, 3.5f, 6f);
                    case VehicleCategory.Taxi: return (180f, 3.5f, 6f);
                    case VehicleCategory.Bicycle: return (25f, 1f, 3f);
                    case VehicleCategory.Police: return (200f, 4.5f, 7f);
                    case VehicleCategory.Healthcare: return (140f, 3f, 6f);
                    case VehicleCategory.FireRescue: return (100f, 2f, 5f);
                    case VehicleCategory.Deathcare: return (150f, 2.5f, 5f);
                    case VehicleCategory.Post:
                    case VehicleCategory.PrisonerTransport: return (140f, 2.5f, 5f);
                    case VehicleCategory.Truck:
                        bool van = !info.IsTrailer && IsVan(o);
                        return van ? (140f, 2.5f, 5f) : (90f, 1.5f, 4.5f);
                    case VehicleCategory.Maintenance:
                        return o.Car.m_SizeClass == Game.Vehicles.SizeClass.Small ? (140f, 2.5f, 5f) : (90f, 1.5f, 4.5f);
                    case VehicleCategory.Garbage: return (90f, 1.5f, 4.5f);
                    case VehicleCategory.Bus: return (80f, 1.5f, 4f);
                    case VehicleCategory.Evacuation: return (100f, 1.5f, 4f);
                    default: return null;
                }
            }

            if (o.HasTrain)
            {
                switch (info.Category)
                {
                    case VehicleCategory.Tram: return (70f, 1.5f, 2f);
                    case VehicleCategory.Subway: return (90f, 1.5f, 2f);
                    case VehicleCategory.PassengerTrain: return (200f, 1.5f, 2f);
                    case VehicleCategory.CargoTrain: return (100f, 0.8f, 1.2f);
                    default: return null;
                }
            }

            if (o.HasWatercraft)
            {
                return info.Category == VehicleCategory.Ferry || info.Category == VehicleCategory.Fishing
                    ? (40f, 0.8f, 1.2f)
                    : (50f, 0.6f, 0.9f);
            }

            return null;
        }

        /// <summary>
        /// The realistic values as a list of changes. They are upper limits: a vehicle that is slower in the game
        /// (old tractor, vintage car from a mod) keeps its own value.
        /// </summary>
        public VehicleValueFile GetRealisticValues()
        {
            CaptureOriginals();
            var file = new VehicleValueFile();
            foreach (VehicleInfo info in GetCatalog())
            {
                if (!m_Originals.TryGetValue(info.Entity, out ValueSnapshot original)) continue;
                (float speed, float acceleration, float braking)? values = RealisticValues(info, original);
                if (values == null) continue;

                VehicleValueEntry game = ReadEntry(info.Name, original, null, true);
                var entry = new VehicleValueEntry { Name = info.Name };
                SetIfLower(entry, game, nameof(VehicleValueEntry.MaxSpeed), values.Value.speed * GameKmhPerSignKmh);
                // On the road half way to the real values: the full ones cost too much traffic flow (measured, see the document).
                bool road = original.HasCar;
                SetIfLower(entry, game, nameof(VehicleValueEntry.Acceleration), values.Value.acceleration, road);
                SetIfLower(entry, game, nameof(VehicleValueEntry.Braking), values.Value.braking, road);
                if (!entry.IsEmpty) file.Vehicles.Add(entry);
            }

            return file;
        }

        /// <summary>halfWay: geometric mean of the game's and the real value, in steps of 0.5.</summary>
        private static void SetIfLower(VehicleValueEntry entry, VehicleValueEntry game, string field, float value, bool halfWay = false)
        {
            NumberField f = Fields[field];
            if (!f.Has(game)) return;
            float gameValue = f.Get(game);
            if (halfWay) value = (float)(Math.Round(Math.Sqrt(gameValue * Math.Min(value, gameValue)) * 2) / 2);
            if (value < gameValue - 0.005f)
            {
                f.Set(entry, value);
                f.SetHas(entry, true);
            }
        }

        /// <summary>
        /// Puts the realistic values into the changes in use. Only speed, acceleration and braking of these vehicles are
        /// replaced; capacity, colours, spawning and all other changes stay. Returns an error text or null.
        /// </summary>
        public string ApplyRealisticValues(out int count)
        {
            count = 0;
            try
            {
                VehicleValueFile realistic = GetRealisticValues();
                KeepInExports(Localization.Get("BACKUP_REALISTIC"));
                VehicleValueFile values = LoadActiveValues() ?? new VehicleValueFile();
                var byName = new Dictionary<string, VehicleValueEntry>(StringComparer.Ordinal);
                foreach (VehicleValueEntry entry in values.Vehicles)
                {
                    if (entry?.Name != null) byName[entry.Name] = entry;
                }

                foreach (VehicleValueEntry wanted in realistic.Vehicles)
                {
                    if (!byName.TryGetValue(wanted.Name, out VehicleValueEntry entry))
                    {
                        values.Vehicles.Add(wanted);
                        continue;
                    }

                    foreach (string key in RealisticFields)
                    {
                        NumberField f = Fields[key];
                        f.Set(entry, f.Get(wanted));
                        f.SetHas(entry, f.Has(wanted));
                    }
                }

                count = realistic.Vehicles.Count;
                SaveActiveValues(values, "with realistic values", backupAlways: false);
                Mod.log.Info($"Realistic values for {count} vehicles set in {ActiveSourceName}");
                ApplyFromFile("realistic values");
                return null;
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Realistic values failed");
                return Localization.Get("ERROR_REALISTIC");
            }
        }
    }
}
