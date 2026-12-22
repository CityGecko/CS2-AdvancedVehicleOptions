// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using AdvancedVehicleOptions.Data;
using Colossal.Serialization.Entities;
using Game;
using Game.Economy;
using Game.Prefabs;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using SizeClass = Game.Vehicles.SizeClass;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// Phase 1 core: remembers the vanilla values of every vehicle prefab and writes the AVO values from
    /// ModsData\AdvancedVehicleOptions\VehicleData.xml onto the prefab entities after a city has loaded.
    /// Only prefab data is changed - nothing is written into the savegame. Without the file (or without the mod)
    /// the next load is vanilla again.
    /// </summary>
    public partial class VehicleValueSystem : GameSystemBase
    {
        public const string VehicleFileName = "VehicleData.xml";
        private const float KmhPerMs = 3.6f;

        private PrefabSystem m_PrefabSystem;
        private EntityQuery m_VehicleQuery;

        /// <summary>Vanilla values per prefab entity. Prefab entities live for the whole game session,
        /// so a second city load in the same session restores from here before applying again.</summary>
        private readonly Dictionary<Entity, ValueSnapshot> m_Originals = new Dictionary<Entity, ValueSnapshot>();

        /// <summary>Prefabs whose spawning AVO has switched off (requirement element added).</summary>
        private readonly HashSet<Entity> m_SpawnBlocked = new HashSet<Entity>();

        /// <summary>
        /// Group number of the AVO requirement. All vehicle selections check ObjectRequirementElement via
        /// VehicleSelectRequirementData.CheckRequirements: a group is met only if its requirement is the city's theme.
        /// Our group points at the vehicle prefab itself, which is never a theme, so the vehicle is never picked.
        /// Unlike the Locked component, prefab buffers are not written into the savegame.
        /// </summary>
        private const ushort SpawnBlockGroup = 65000;

        private EntityQuery m_InstanceQuery;
        private EndFrameBarrier m_EndFrameBarrier;

        /// <summary>Truck prefabs changed by the previous apply; they need a list refresh again when they go back to vanilla.</summary>
        private readonly HashSet<Entity> m_ChangedTrucks = new HashSet<Entity>();

        /// <summary>Entries in use since the last apply (the export reads the percentage values from here).</summary>
        private readonly Dictionary<Entity, VehicleValueEntry> m_Applied = new Dictionary<Entity, VehicleValueEntry>();

        private Game.City.CityConfigurationSystem m_CityConfigurationSystem;

        /// <summary>Changes whenever the list of known vehicles changes (refreshes the options dropdown).</summary>
        public int VehicleListVersion => m_Originals.Count;

        public static string DataFolder => Path.Combine(UnityEngine.Application.persistentDataPath, "ModsData", nameof(AdvancedVehicleOptions));

        public static string VehicleFilePath => Path.Combine(DataFolder, VehicleFileName);

        protected override void OnCreate()
        {
            base.OnCreate();
            m_PrefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            m_EndFrameBarrier = World.GetOrCreateSystemManaged<EndFrameBarrier>();
            m_CityConfigurationSystem = World.GetOrCreateSystemManaged<Game.City.CityConfigurationSystem>();
            m_VehicleQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<PrefabData>() },
                Any = new[]
                {
                    ComponentType.ReadOnly<CarData>(),
                    ComponentType.ReadOnly<TrainData>(),
                    ComponentType.ReadOnly<WatercraftData>(),
                    ComponentType.ReadOnly<AircraftData>(),
                },
            });
            m_InstanceQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<Game.Vehicles.Vehicle>(), ComponentType.ReadOnly<PrefabRef>() },
                None = new[] { ComponentType.ReadOnly<Game.Common.Deleted>(), ComponentType.ReadOnly<Game.Tools.Temp>() },
            });
            Mod.log.Info($"{nameof(VehicleValueSystem)} created");
        }

        protected override void OnUpdate()
        {
        }

        protected override void OnGameLoadingComplete(Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            if (mode == GameMode.MainMenu)
            {
                // Back in the menu: the last city's own values are no longer in use.
                m_CityValues = null;
            }

            if (mode == GameMode.Game || mode == GameMode.Editor)
            {
                ApplyFromFile($"load-{mode}");
            }
        }

        // ------------------------------------------------------------------ public actions

        /// <summary>Restores vanilla values, then applies the values in use: the city's own values or VehicleData.xml (if present).</summary>
        public void ApplyFromFile(string reason)
        {
            AppliedVersion++;
            try
            {
                CaptureOriginals();
                m_RecolorPrefabs.Clear();
                AddColoredPrefabs(m_RecolorPrefabs);
                int restored = RestoreAll();
                var trucksToRefresh = new HashSet<Entity>(m_ChangedTrucks);
                m_ChangedTrucks.Clear();

                VehicleValueFile file = LoadActiveValues();
                UncarriedGoods = Resource.NoResource;
                if (file == null)
                {
                    MarkTrucksUpdated(trucksToRefresh);
                    RecolorInstances(m_RecolorPrefabs);
                    Mod.log.Info($"Apply ({reason}): no {VehicleFileName} - all {restored} vehicles use vanilla values");
                    return;
                }

                Dictionary<string, Entity> byName = BuildNameIndex();
                int applied = 0;
                int unknown = 0;
                foreach (VehicleValueEntry entry in file.Vehicles)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.Name) || entry.IsEmpty)
                    {
                        continue;
                    }

                    if (!byName.TryGetValue(entry.Name, out Entity entity))
                    {
                        unknown++;
                        Mod.log.Info($"  {entry.Name}: not loaded in this game (asset missing or DLC not active) - skipped");
                        continue;
                    }

                    Mod.log.Info($"  {entry.Name}: {Apply(entity, entry)}");
                    applied++;
                    if (m_Originals[entity].HasDeliveryTruck)
                    {
                        m_ChangedTrucks.Add(entity);
                    }
                }

                trucksToRefresh.UnionWith(m_ChangedTrucks);
                MarkTrucksUpdated(trucksToRefresh);
                RecolorInstances(m_RecolorPrefabs);
                WarnAboutUncarriedGoods();
                Mod.log.Info($"Apply ({reason}): {applied} vehicles changed from {ActiveSourceName}, {unknown} not found, {restored} restored to vanilla first, spawning off for {m_SpawnBlocked.Count}");
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, $"Apply ({reason}) failed - vehicles keep vanilla values");
                try
                {
                    RestoreAll();
                }
                catch (Exception inner)
                {
                    Mod.log.Error(inner, "Restoring vanilla values failed");
                }
            }
        }

        /// <summary>
        /// Writes the values of every vehicle in list order (template for VehicleData.xml):
        /// the values active in the game, or with <paramref name="vanilla"/> the game's default values.
        /// </summary>
        public void ExportValues(bool vanilla)
        {
            try
            {
                CaptureOriginals();
                var file = new VehicleValueFile();
                foreach (VehicleInfo info in GetCatalog())
                {
                    VehicleValueEntry entry = GetValues(info.Name, vanilla);
                    if (entry != null)
                    {
                        file.Vehicles.Add(entry);
                    }
                }

                Directory.CreateDirectory(DataFolder);
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                string kind = vanilla ? "default" : "export";
                string path = Path.Combine(DataFolder, $"VehicleData_{kind}_{stamp}.xml");
                file.Save(path, $"AVO evo {(vanilla ? "default (vanilla) values" : "export of the values in use")} {DateTime.Now:yyyy-MM-dd HH:mm}, game {UnityEngine.Application.version}. "
                    + $"Copy the vehicles you want to change into {VehicleFileName}; remove values that should stay vanilla. Speeds in km/h.");
                Mod.log.Info($"Export ({kind}): {file.Vehicles.Count} vehicles -> {path}");
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Export failed");
            }
        }

        /// <summary>
        /// All values of one vehicle: the game's default values (<paramref name="vanilla"/>) or the values in use.
        /// Null if the vehicle is not loaded.
        /// </summary>
        public VehicleValueEntry GetValues(string prefabName, bool vanilla)
        {
            Entity e = FindPrefab(prefabName);
            if (e == Entity.Null || !m_Originals.TryGetValue(e, out ValueSnapshot original))
            {
                return null;
            }

            if (vanilla)
            {
                return ReadEntry(prefabName, original, null, true);
            }

            m_Applied.TryGetValue(e, out VehicleValueEntry applied);
            VehicleValueEntry values = ReadEntry(prefabName, Snapshot(e), applied, !IsSpawnBlocked(e));
            if (applied?.Colors != null && applied.Colors.Count > 0)
            {
                values.Colors = new List<string>(applied.Colors);
            }

            return values;
        }

        // ------------------------------------------------------------------ reset

        /// <summary>Sets one vehicle back to its default values (its entry is removed from VehicleData.xml).</summary>
        public int ResetVehicle(string prefabName) =>
            string.IsNullOrEmpty(prefabName) ? 0 : ResetVehicles(new HashSet<string>(StringComparer.Ordinal) { prefabName }, prefabName);

        /// <summary>Sets a vehicle and the given parts (its trailers/carriages) back to their default values.</summary>
        public int ResetVehicle(string prefabName, IEnumerable<string> parts)
        {
            if (string.IsNullOrEmpty(prefabName)) return 0;
            var names = new HashSet<string>(StringComparer.Ordinal) { prefabName };
            if (parts != null) names.UnionWith(parts);
            return ResetVehicles(names, names.Count > 1 ? $"{prefabName} and its {names.Count - 1} parts" : prefabName);
        }

        /// <summary>Sets every vehicle of a category back to its default values, trailers and carriages listed there included.</summary>
        public int ResetCategory(VehicleCategory category)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (VehicleInfo info in GetCatalog())
            {
                if (info.Category == category) names.Add(info.Name);
            }

            return ResetVehicles(names, $"category {category}");
        }

        /// <summary>Sets every vehicle back to its default values. The changes are kept as a file in the import list first.</summary>
        public int ResetAll()
        {
            try
            {
                KeepInExports(Localization.Get("BACKUP_RESET"));
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Reset of all vehicles cancelled - the backup could not be written");
                return 0;
            }

            return ResetVehicles(null, "all vehicles");
        }

        /// <summary>
        /// Removes the entries of the given vehicles (null = all) from the values in use and applies them again.
        /// VehicleData.xml is copied to VehicleData_backup_*.xml first, so a reset can be undone by hand.
        /// Entries of vehicles that are not loaded right now (missing asset or DLC) are kept unless all are reset.
        /// </summary>
        private int ResetVehicles(HashSet<string> names, string what)
        {
            try
            {
                VehicleValueFile file = LoadActiveValues();
                int removed = file == null ? 0 : file.Vehicles.RemoveAll(entry => entry == null || names == null || (entry.Name != null && names.Contains(entry.Name)));
                if (removed == 0)
                {
                    Mod.log.Info($"Reset {what}: no entry in {ActiveSourceName} - already at default values");
                    return 0;
                }

                string backup = SaveActiveValues(file, $"after reset of {what}", backupAlways: true);
                Mod.log.Info($"Reset {what}: {removed} entries removed from {ActiveSourceName}{(backup != null ? ", backup " + backup : string.Empty)}");
                if (m_Originals.Count > 0)
                {
                    ApplyFromFile($"reset {what}");
                }
                else
                {
                    Mod.log.Info("No city loaded yet - the file is applied when a city has finished loading");
                }

                return removed;
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, $"Reset {what} failed - {ActiveSourceName} unchanged");
                return 0;
            }
        }

        // ------------------------------------------------------------------ originals

        private void CaptureOriginals()
        {
            using (NativeArray<Entity> entities = m_VehicleQuery.ToEntityArray(Allocator.Temp))
            {
                int added = 0;
                foreach (Entity e in entities)
                {
                    if (m_Originals.ContainsKey(e))
                    {
                        continue;
                    }

                    m_Originals[e] = Snapshot(e);
                    added++;
                }

                if (added > 0)
                {
                    Mod.log.Info($"Vanilla values captured for {added} vehicle prefabs (total {m_Originals.Count})");
                    NormalizeOriginals();
                }
            }
        }

        /// <summary>The values a prefab has right now.</summary>
        private ValueSnapshot Snapshot(Entity e)
        {
            var o = new ValueSnapshot();
            o.HasCar = TryRead(e, out o.Car);
            o.HasTrain = TryRead(e, out o.Train);
            o.HasWatercraft = TryRead(e, out o.Watercraft);
            o.HasAirplane = TryRead(e, out o.Airplane);
            o.HasHelicopter = TryRead(e, out o.Helicopter);
            o.HasPersonalCar = TryRead(e, out o.PersonalCar);
            o.HasPublicTransport = TryRead(e, out o.PublicTransport);
            o.HasTaxi = TryRead(e, out o.Taxi);
            o.HasGarbageTruck = TryRead(e, out o.GarbageTruck);
            o.HasPostVan = TryRead(e, out o.PostVan);
            o.HasFireEngine = TryRead(e, out o.FireEngine);
            o.HasPoliceCar = TryRead(e, out o.PoliceCar);
            o.HasMaintenance = TryRead(e, out o.Maintenance);
            o.HasWork = TryRead(e, out o.Work);
            o.HasDeliveryTruck = TryRead(e, out o.DeliveryTruck);
            o.HasCargoTransport = TryRead(e, out o.CargoTransport);
            o.HasSwaying = TryRead(e, out o.Swaying);
            o.HasSideEffects = TryRead(e, out o.SideEffects);
            o.HadRequirementBuffer = EntityManager.HasBuffer<ObjectRequirementElement>(e);
            return o;
        }

        private int RestoreAll()
        {
            int count = 0;
            foreach (var kv in m_Originals)
            {
                Entity e = kv.Key;
                if (!EntityManager.Exists(e))
                {
                    continue;
                }

                ValueSnapshot o = kv.Value;
                if (o.HasCar) EntityManager.SetComponentData(e, o.Car);
                if (o.HasTrain) EntityManager.SetComponentData(e, o.Train);
                if (o.HasWatercraft) EntityManager.SetComponentData(e, o.Watercraft);
                if (o.HasAirplane) EntityManager.SetComponentData(e, o.Airplane);
                if (o.HasHelicopter) EntityManager.SetComponentData(e, o.Helicopter);
                if (o.HasPersonalCar) EntityManager.SetComponentData(e, o.PersonalCar);
                if (o.HasPublicTransport) EntityManager.SetComponentData(e, o.PublicTransport);
                if (o.HasTaxi) EntityManager.SetComponentData(e, o.Taxi);
                if (o.HasGarbageTruck) EntityManager.SetComponentData(e, o.GarbageTruck);
                if (o.HasPostVan) EntityManager.SetComponentData(e, o.PostVan);
                if (o.HasFireEngine) EntityManager.SetComponentData(e, o.FireEngine);
                if (o.HasPoliceCar) EntityManager.SetComponentData(e, o.PoliceCar);
                if (o.HasMaintenance) EntityManager.SetComponentData(e, o.Maintenance);
                if (o.HasWork) EntityManager.SetComponentData(e, o.Work);
                if (o.HasDeliveryTruck) EntityManager.SetComponentData(e, o.DeliveryTruck);
                if (o.HasCargoTransport) EntityManager.SetComponentData(e, o.CargoTransport);
                if (o.HasSwaying) EntityManager.SetComponentData(e, o.Swaying);
                if (o.HasSideEffects) EntityManager.SetComponentData(e, o.SideEffects);
                count++;
            }

            foreach (Entity e in m_SpawnBlocked)
            {
                if (EntityManager.Exists(e) && EntityManager.HasBuffer<ObjectRequirementElement>(e))
                {
                    DynamicBuffer<ObjectRequirementElement> buffer = EntityManager.GetBuffer<ObjectRequirementElement>(e);
                    for (int i = buffer.Length - 1; i >= 0; i--)
                    {
                        if (buffer[i].m_Group == SpawnBlockGroup)
                        {
                            buffer.RemoveAt(i);
                        }
                    }

                    if (buffer.Length == 0 && !m_Originals[e].HadRequirementBuffer)
                    {
                        EntityManager.RemoveComponent<ObjectRequirementElement>(e);
                    }
                }
            }

            m_SpawnBlocked.Clear();
            m_Applied.Clear();
            RestoreColors();
            return count;
        }

        private void BlockSpawn(Entity e)
        {
            if (!EntityManager.HasBuffer<ObjectRequirementElement>(e))
            {
                EntityManager.AddBuffer<ObjectRequirementElement>(e);
            }

            DynamicBuffer<ObjectRequirementElement> buffer = EntityManager.GetBuffer<ObjectRequirementElement>(e);
            buffer.Add(new ObjectRequirementElement(e, SpawnBlockGroup));
            m_SpawnBlocked.Add(e);
        }

        private bool IsSpawnBlocked(Entity e) => m_SpawnBlocked.Contains(e);

        /// <summary>True if VehicleData.xml changes this vehicle.</summary>
        public bool HasChanges(Entity e) => m_Applied.ContainsKey(e);

        public int ChangedCount => m_Applied.Count;

        public bool IsSpawnOff(Entity e) => m_SpawnBlocked.Contains(e);

        /// <summary>
        /// The truck list for companies (DeliveryTruckSelectData) is only rebuilt after loading or when a vehicle prefab
        /// carries Updated (VehicleCapacitySystem). Mark the changed truck prefabs so capacity, goods and spawn changes take effect
        /// without reloading. Updated is removed again by the game's CleanUpSystem at the end of the frame.
        /// </summary>
        private void MarkTrucksUpdated(HashSet<Entity> trucks)
        {
            int marked = 0;
            foreach (Entity truck in trucks)
            {
                if (EntityManager.Exists(truck) && !EntityManager.HasComponent<Game.Common.Updated>(truck))
                {
                    EntityManager.AddComponent<Game.Common.Updated>(truck);
                    marked++;
                }
            }

            if (marked == 0)
            {
                return;
            }

            Mod.log.Info($"Truck selection refresh requested ({marked} truck prefabs marked)");
        }

        // ------------------------------------------------------------------ remove vehicles

        /// <summary>
        /// Vehicles of a prefab in the city that can be seen, driving ones first (for "show in the city").
        /// Vehicles waiting in a depot or travelling hidden (Unspawned) are left out: the camera would go to a lane or building.
        /// </summary>
        public List<Entity> FindInstances(string prefabName)
        {
            var driving = new List<Entity>();
            var parked = new List<Entity>();
            HashSet<Entity> prefabs = PrefabSet(prefabName);
            if (prefabs.Count == 0)
            {
                return driving;
            }

            using (NativeArray<Entity> vehicles = m_InstanceQuery.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity v in vehicles)
                {
                    if (prefabs.Contains(EntityManager.GetComponentData<PrefabRef>(v).m_Prefab)
                        && !EntityManager.HasComponent<Game.Objects.Unspawned>(v))
                    {
                        (IsParked(v) ? parked : driving).Add(v);
                    }
                }
            }

            driving.Sort((a, b) => a.Index.CompareTo(b.Index));
            parked.Sort((a, b) => a.Index.CompareTo(b.Index));
            driving.AddRange(parked);
            return driving;
        }

        /// <summary>
        /// Counts the vehicles of a prefab in the city: (moving, parked). Hidden: how many of both cannot be seen
        /// (in a garage or depot, or travelling hidden) and are therefore skipped by "show in the city".
        /// </summary>
        public (int moving, int parked, int hidden) CountInstances(string prefabName) => CountInstances(PrefabSet(prefabName));

        /// <summary>Counts the vehicles of a category in the city: (moving, parked, hidden). Trains count each carriage.</summary>
        public (int moving, int parked, int hidden) CountInstances(VehicleCategory category) => CountInstances(PrefabSet(category));

        private (int moving, int parked, int hidden) CountInstances(HashSet<Entity> prefabs)
        {
            int moving = 0, parked = 0, hidden = 0;
            if (prefabs.Count == 0)
            {
                return (0, 0, 0);
            }

            using (NativeArray<Entity> vehicles = m_InstanceQuery.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity v in vehicles)
                {
                    if (!prefabs.Contains(EntityManager.GetComponentData<PrefabRef>(v).m_Prefab))
                    {
                        continue;
                    }

                    if (IsParked(v)) parked++; else moving++;
                    if (EntityManager.HasComponent<Game.Objects.Unspawned>(v)) hidden++;
                }
            }

            return (moving, parked, hidden);
        }

        /// <summary>Removes all moving or all parked vehicles of a prefab.</summary>
        public int RemoveInstances(string prefabName, bool parked) => RemoveInstances(PrefabSet(prefabName), parked, prefabName);

        /// <summary>Removes all moving or all parked vehicles of a category.</summary>
        public int RemoveInstances(VehicleCategory category, bool parked) => RemoveInstances(PrefabSet(category), parked, $"category {category}");

        /// <summary>
        /// Removes vehicles with the game's own VehicleUtils.DeleteVehicle (all parts of a train / truck with trailer
        /// are deleted together). The game cleans up owners and references.
        /// </summary>
        /// <summary>Removes one vehicle from the city (with its trailers or the whole train).</summary>
        public bool RemoveVehicle(Entity v)
        {
            if (v == Entity.Null || !EntityManager.Exists(v) || !EntityManager.HasComponent<Game.Vehicles.Vehicle>(v))
            {
                return false;
            }

            Entity root = v;
            if (EntityManager.HasComponent<Game.Vehicles.Controller>(v))
            {
                Entity controller = EntityManager.GetComponentData<Game.Vehicles.Controller>(v).m_Controller;
                if (controller != Entity.Null && EntityManager.Exists(controller))
                {
                    root = controller;
                }
            }

            EntityCommandBuffer ecb = m_EndFrameBarrier.CreateCommandBuffer();
            DynamicBuffer<Game.Vehicles.LayoutElement> layout = EntityManager.HasBuffer<Game.Vehicles.LayoutElement>(root)
                ? EntityManager.GetBuffer<Game.Vehicles.LayoutElement>(root, true)
                : default;
            Game.Vehicles.VehicleUtils.DeleteVehicle(ecb, root, layout);
            Mod.log.Info($"Remove vehicle {root} (shown by the pin) marked for deletion");
            return true;
        }

        private int RemoveInstances(HashSet<Entity> prefabs, bool parked, string what)
        {
            if (prefabs.Count == 0)
            {
                Mod.log.Info($"Remove {(parked ? "parked" : "driving")}: '{what}' has no loaded vehicle");
                return 0;
            }

            var roots = new HashSet<Entity>();
            using (NativeArray<Entity> vehicles = m_InstanceQuery.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity v in vehicles)
                {
                    if (!prefabs.Contains(EntityManager.GetComponentData<PrefabRef>(v).m_Prefab) || IsParked(v) != parked)
                    {
                        continue;
                    }

                    Entity root = v;
                    if (EntityManager.HasComponent<Game.Vehicles.Controller>(v))
                    {
                        Entity controller = EntityManager.GetComponentData<Game.Vehicles.Controller>(v).m_Controller;
                        if (controller != Entity.Null && EntityManager.Exists(controller))
                        {
                            root = controller;
                        }
                    }

                    roots.Add(root);
                }
            }

            // Same way as the game's own systems: played back at the start of the next frame, before the
            // modification phases that clean up owners, lanes and passengers.
            EntityCommandBuffer ecb = m_EndFrameBarrier.CreateCommandBuffer();
            foreach (Entity root in roots)
            {
                DynamicBuffer<Game.Vehicles.LayoutElement> layout = EntityManager.HasBuffer<Game.Vehicles.LayoutElement>(root)
                    ? EntityManager.GetBuffer<Game.Vehicles.LayoutElement>(root, true)
                    : default;
                Game.Vehicles.VehicleUtils.DeleteVehicle(ecb, root, layout);
            }

            Mod.log.Info($"Remove {(parked ? "parked" : "driving")} {what}: {roots.Count} vehicles marked for deletion");
            return roots.Count;
        }

        private HashSet<Entity> PrefabSet(string prefabName)
        {
            var set = new HashSet<Entity>();
            Entity prefab = FindPrefab(prefabName);
            if (prefab != Entity.Null) set.Add(prefab);
            return set;
        }

        private HashSet<Entity> PrefabSet(VehicleCategory category)
        {
            var set = new HashSet<Entity>();
            foreach (VehicleInfo info in GetCatalog())
            {
                if (info.Category == category) set.Add(info.Entity);
            }

            return set;
        }

        private bool IsParked(Entity v) =>
            EntityManager.HasComponent<Game.Vehicles.ParkedCar>(v) || EntityManager.HasComponent<Game.Vehicles.ParkedTrain>(v);

        private Entity FindPrefab(string prefabName)
        {
            if (string.IsNullOrEmpty(prefabName))
            {
                return Entity.Null;
            }

            CaptureOriginals();
            return BuildNameIndex().TryGetValue(prefabName, out Entity e) ? e : Entity.Null;
        }

        // ------------------------------------------------------------------ apply / read

        private string Apply(Entity e, VehicleValueEntry v)
        {
            ValueSnapshot o = m_Originals[e];
            var changes = new List<string>();
            v = WithoutStandardSprings(e, v);
            m_Applied[e] = v;

            // The game divides by the maximum speed, and 0 acceleration or braking would leave vehicles stuck.
            if (v.MaxSpeedSpecified) v.MaxSpeed = Limit(v.MaxSpeed, 5f, 3000f);
            if (v.AccelerationSpecified) v.Acceleration = Limit(v.Acceleration, 0.1f, 1000f);
            if (v.BrakingSpecified) v.Braking = Limit(v.Braking, 0.1f, 1000f);
            if (v.MaxSpeedSpecified && o.HasPersonalCar && v.MaxSpeed < 80f && o.Car.m_MaxSpeed * KmhPerMs >= 80f)
            {
                changes.Add("note: below 80 km/h the game skips private cars for some trips");
            }

            if (v.MaxSpeedSpecified || v.AccelerationSpecified || v.BrakingSpecified)
            {
                float speedMs = v.MaxSpeed / KmhPerMs;
                if (o.HasCar)
                {
                    CarData d = o.Car;
                    if (v.MaxSpeedSpecified) d.m_MaxSpeed = speedMs;
                    if (v.AccelerationSpecified) d.m_Acceleration = v.Acceleration;
                    if (v.BrakingSpecified) d.m_Braking = v.Braking;
                    EntityManager.SetComponentData(e, d);
                    changes.Add($"car speed {F(o.Car.m_MaxSpeed * KmhPerMs)}->{F(d.m_MaxSpeed * KmhPerMs)} km/h, acc {F(o.Car.m_Acceleration)}->{F(d.m_Acceleration)}, brake {F(o.Car.m_Braking)}->{F(d.m_Braking)}");
                }

                if (o.HasTrain)
                {
                    TrainData d = o.Train;
                    if (v.MaxSpeedSpecified) d.m_MaxSpeed = speedMs;
                    if (v.AccelerationSpecified) d.m_Acceleration = v.Acceleration;
                    if (v.BrakingSpecified) d.m_Braking = v.Braking;
                    EntityManager.SetComponentData(e, d);
                    changes.Add($"train speed {F(o.Train.m_MaxSpeed * KmhPerMs)}->{F(d.m_MaxSpeed * KmhPerMs)} km/h, acc {F(o.Train.m_Acceleration)}->{F(d.m_Acceleration)}, brake {F(o.Train.m_Braking)}->{F(d.m_Braking)}");
                }

                if (o.HasWatercraft)
                {
                    WatercraftData d = o.Watercraft;
                    if (v.MaxSpeedSpecified) d.m_MaxSpeed = speedMs;
                    if (v.AccelerationSpecified) d.m_Acceleration = v.Acceleration;
                    if (v.BrakingSpecified) d.m_Braking = v.Braking;
                    EntityManager.SetComponentData(e, d);
                    changes.Add($"ship speed {F(o.Watercraft.m_MaxSpeed * KmhPerMs)}->{F(d.m_MaxSpeed * KmhPerMs)} km/h");
                }

                if (o.HasAirplane)
                {
                    AirplaneData d = o.Airplane;
                    if (v.MaxSpeedSpecified) d.m_FlyingSpeed = new float2(math.min(d.m_FlyingSpeed.x, speedMs), speedMs);
                    if (v.AccelerationSpecified) d.m_FlyingAcceleration = v.Acceleration;
                    if (v.BrakingSpecified) d.m_FlyingBraking = v.Braking;
                    EntityManager.SetComponentData(e, d);
                    changes.Add($"flying speed {F(o.Airplane.m_FlyingSpeed.y * KmhPerMs)}->{F(d.m_FlyingSpeed.y * KmhPerMs)} km/h");
                }

                if (o.HasHelicopter)
                {
                    HelicopterData d = o.Helicopter;
                    if (v.MaxSpeedSpecified) d.m_FlyingMaxSpeed = speedMs;
                    if (v.AccelerationSpecified) d.m_FlyingAcceleration = v.Acceleration;
                    EntityManager.SetComponentData(e, d);
                    changes.Add($"flying speed {F(o.Helicopter.m_FlyingMaxSpeed * KmhPerMs)}->{F(d.m_FlyingMaxSpeed * KmhPerMs)} km/h");
                }
            }

            if (v.CapacitySpecified && CapacityOf(o) > 0)
            {
                ApplyCapacity(e, o, v.Capacity, changes);
            }

            if (v.ProbabilitySpecified)
            {
                if (o.HasPersonalCar)
                {
                    PersonalCarData d = EntityManager.GetComponentData<PersonalCarData>(e);
                    d.m_Probability = math.clamp(v.Probability, 0, 100);
                    EntityManager.SetComponentData(e, d);
                    changes.Add($"probability {o.PersonalCar.m_Probability}->{d.m_Probability}");
                }
                else
                {
                    changes.Add("probability ignored (only private cars and bicycles have one)");
                }
            }

            ApplyTurning(e, v, o, changes);
            ApplySizeClass(e, v, o, changes);
            ApplySwaying(e, v, o, changes);
            ApplySideEffects(e, v, o, changes);
            ApplyGoods(e, v, o, changes);
            ApplyColors(e, v, changes);

            if (v.SpawnSpecified && !v.Spawn)
            {
                BlockSpawn(e);
                changes.Add(EntityManager.HasComponent<CarTrailerData>(e)
                    ? "spawning off (note: a trailer is chosen together with its truck)"
                    : "spawning off");
            }

            return changes.Count == 0 ? "nothing applicable" : string.Join("; ", changes);
        }

        private void ApplyTurning(Entity e, VehicleValueEntry v, ValueSnapshot o, List<string> changes)
        {
            if (!v.TurningSlowSpecified && !v.TurningFastSpecified)
            {
                return;
            }

            float2 original;
            if (o.HasCar) original = o.Car.m_Turning;
            else if (o.HasTrain) original = o.Train.m_Turning;
            else if (o.HasWatercraft) original = o.Watercraft.m_Turning;
            else
            {
                changes.Add("turning ignored (only cars, trains and ships)");
                return;
            }

            float2 degrees = math.degrees(original);
            if (v.TurningSlowSpecified) degrees.x = Limit(v.TurningSlow, 1f, 720f);
            if (v.TurningFastSpecified) degrees.y = Limit(v.TurningFast, 0.5f, 720f);
            degrees.y = math.min(degrees.x, degrees.y);
            float2 turning = math.radians(degrees);

            if (o.HasCar)
            {
                CarData d = EntityManager.GetComponentData<CarData>(e);
                d.m_Turning = turning;
                EntityManager.SetComponentData(e, d);
            }
            else if (o.HasTrain)
            {
                TrainData d = EntityManager.GetComponentData<TrainData>(e);
                d.m_Turning = turning;
                EntityManager.SetComponentData(e, d);
            }
            else
            {
                WatercraftData d = EntityManager.GetComponentData<WatercraftData>(e);
                d.m_Turning = turning;
                EntityManager.SetComponentData(e, d);
            }

            float2 before = math.degrees(original);
            changes.Add($"turning {F(before.x)}/{F(before.y)}->{F(degrees.x)}/{F(degrees.y)} deg");
        }

        private void ApplySizeClass(Entity e, VehicleValueEntry v, ValueSnapshot o, List<string> changes)
        {
            if (string.IsNullOrWhiteSpace(v.SizeClass))
            {
                return;
            }

            if (!Enum.TryParse(v.SizeClass.Trim(), true, out SizeClass size) || size > SizeClass.Large)
            {
                changes.Add($"size class '{v.SizeClass}' ignored (Small, Medium or Large)");
                return;
            }

            if (!o.HasCar)
            {
                changes.Add("size class ignored (road vehicles only)");
                return;
            }

            if (size == o.Car.m_SizeClass)
            {
                return;
            }

            // Depots pick these only if the size class matches the depot exactly; another class would stop them completely.
            if (o.HasPublicTransport || o.HasCargoTransport || EntityManager.HasComponent<MaintenanceVehicleData>(e)
                || EntityManager.HasComponent<WorkVehicleData>(e))
            {
                changes.Add("size class ignored (the depot picks this vehicle by its size class)");
                return;
            }

            CarData d = EntityManager.GetComponentData<CarData>(e);
            d.m_SizeClass = size;
            EntityManager.SetComponentData(e, d);
            changes.Add($"size class {o.Car.m_SizeClass}->{size}");
        }

        /// <summary>Same relations as the game's VehicleInitializeSystem: a stiffer spring also shortens the maximum
        /// deflection and changes the damping. x = lean to the side, y = up/down, z = nod.</summary>
        private void ApplySwaying(Entity e, VehicleValueEntry v, ValueSnapshot o, List<string> changes)
        {
            if (!v.SpringsSpecified && !v.DampersSpecified && !v.LeanSpecified && !v.NodSpecified)
            {
                return;
            }

            if (!o.HasSwaying)
            {
                changes.Add("suspension ignored (road vehicles only)");
                return;
            }

            SwayingData d = o.Swaying;
            if (v.SpringsSpecified)
            {
                v.Springs = Limit(v.Springs, 10f, 1000f);
                ScaleSprings(ref d, v.Springs / 100f);
                changes.Add($"springs {F(v.Springs)} %");
            }

            if (v.DampersSpecified)
            {
                v.Dampers = Limit(v.Dampers, 10f, 1000f);
                d.m_DampingFactors = math.pow(d.m_DampingFactors, v.Dampers / 100f);
                changes.Add($"dampers {F(v.Dampers)} %");
            }

            if (v.LeanSpecified)
            {
                v.Lean = Limit(v.Lean, 1f, 1000f);
                d.m_VelocityFactors.x *= v.Lean / 100f;
                d.m_MaxPosition.x *= v.Lean / 100f;
                changes.Add($"lean {F(v.Lean)} %");
            }

            if (v.NodSpecified)
            {
                v.Nod = Limit(v.Nod, 1f, 1000f);
                d.m_VelocityFactors.z *= v.Nod / 100f;
                d.m_MaxPosition.z *= v.Nod / 100f;
                changes.Add($"nod {F(v.Nod)} %");
            }

            // Never let a vehicle tip further than about 45 degrees.
            d.m_MaxPosition.xz = math.min(d.m_MaxPosition.xz, math.max(o.Swaying.m_MaxPosition.xz, 0.8f));
            EntityManager.SetComponentData(e, d);
        }

        private static void ScaleSprings(ref SwayingData d, float k)
        {
            d.m_SpringFactors *= k;
            d.m_DampingFactors = math.min(d.m_DampingFactors / k, 0.9f);
            d.m_MaxPosition /= k;
        }

        private void ApplySideEffects(Entity e, VehicleValueEntry v, ValueSnapshot o, List<string> changes)
        {
            if (!v.RoadWearSpecified && !v.NoiseSpecified && !v.AirPollutionSpecified)
            {
                return;
            }

            if (!o.HasSideEffects)
            {
                changes.Add("road wear / noise / air pollution ignored (this vehicle has none)");
                return;
            }

            v.RoadWear = v.RoadWearSpecified ? Limit(v.RoadWear, 0f, 1000f) : 100f;
            v.Noise = v.NoiseSpecified ? Limit(v.Noise, 0f, 1000f) : 100f;
            v.AirPollution = v.AirPollutionSpecified ? Limit(v.AirPollution, 0f, 1000f) : 100f;
            float3 factor = new float3(v.RoadWear, v.Noise, v.AirPollution) / 100f;
            VehicleSideEffectData d = o.SideEffects;
            d.m_Min *= factor;
            d.m_Max *= factor;
            EntityManager.SetComponentData(e, d);
            changes.Add($"road wear {F(v.RoadWear)} %, noise {F(v.Noise)} %, air pollution {F(v.AirPollution)} %");
        }

        private void ApplyGoods(Entity e, VehicleValueEntry v, ValueSnapshot o, List<string> changes)
        {
            if (string.IsNullOrWhiteSpace(v.Goods))
            {
                return;
            }

            if (!o.HasDeliveryTruck || o.DeliveryTruck.m_TransportedResources == Resource.NoResource)
            {
                changes.Add("goods ignored (only trucks and trailers that carry goods)");
                return;
            }

            // Only goods that some truck carries in the unmodified game; services such as Software have no transport.
            Resource allowed = Resource.NoResource;
            foreach (ValueSnapshot other in m_Originals.Values)
            {
                if (other.HasDeliveryTruck) allowed |= other.DeliveryTruck.m_TransportedResources;
            }

            Resource goods = Resource.NoResource;
            foreach (string part in v.Goods.Split(new[] { ',', '|', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (Enum.TryParse(part, true, out Resource r) && r != Resource.NoResource && Enum.IsDefined(typeof(Resource), r) && (r & ~allowed) == 0)
                {
                    goods |= r;
                }
                else
                {
                    changes.Add($"good '{part}' ignored (unknown or not transported by truck)");
                }
            }

            if (goods == Resource.NoResource)
            {
                changes.Add("goods unchanged (no valid good; use Spawn to switch a truck off)");
                return;
            }

            DeliveryTruckData d = EntityManager.GetComponentData<DeliveryTruckData>(e);
            d.m_TransportedResources = goods;
            EntityManager.SetComponentData(e, d);
            changes.Add($"goods {GoodsToString(o.DeliveryTruck.m_TransportedResources)} -> {GoodsToString(goods)}");
        }

        private static string GoodsToString(Resource goods)
        {
            var names = new List<string>();
            for (ulong bit = 1; bit != 0 && bit < (ulong)Resource.Last; bit <<= 1)
            {
                if (((ulong)goods & bit) != 0) names.Add(((Resource)bit).ToString());
            }

            return string.Join(", ", names);
        }

        /// <summary>Goods and spawn changes can leave a good without any truck, which would stop its deliveries.</summary>
        /// <summary>Goods no truck can carry any more after the last apply (shown as a warning in the window).</summary>
        public Resource UncarriedGoods { get; private set; }

        private void WarnAboutUncarriedGoods()
        {
            Resource missing = CarriedGoods(vanilla: true) & ~CarriedGoods(vanilla: false);
            UncarriedGoods = missing;
            if (missing != Resource.NoResource)
            {
                Mod.log.Warn($"No truck can carry these goods any more, companies will not get them by road: {GoodsToString(missing)}");
            }
        }

        private Resource CarriedGoods(bool vanilla)
        {
            var tractorTypes = new HashSet<CarTrailerType>();
            foreach (Entity e in m_Originals.Keys)
            {
                if (EntityManager.Exists(e) && m_Originals[e].HasDeliveryTruck && m_Originals[e].DeliveryTruck.m_CargoCapacity == 0
                    && TryRead(e, out CarTractorData tractor) && IsSelectable(e, vanilla))
                {
                    tractorTypes.Add(tractor.m_TrailerType);
                }
            }

            Resource goods = Resource.NoResource;
            foreach (var kv in m_Originals)
            {
                if (!EntityManager.Exists(kv.Key) || !kv.Value.HasDeliveryTruck || kv.Value.DeliveryTruck.m_CargoCapacity == 0
                    || !IsSelectable(kv.Key, vanilla)
                    || (TryRead(kv.Key, out CarTrailerData trailer) && !tractorTypes.Contains(trailer.m_TrailerType)))
                {
                    continue;
                }

                goods |= vanilla
                    ? kv.Value.DeliveryTruck.m_TransportedResources
                    : EntityManager.GetComponentData<DeliveryTruckData>(kv.Key).m_TransportedResources;
            }

            return goods;
        }

        /// <summary>Matches the city theme (European / North American) and, unless vanilla is asked for, is not switched off by AVO.</summary>
        private bool IsSelectable(Entity e, bool vanilla)
        {
            if (!vanilla && IsSpawnBlocked(e))
            {
                return false;
            }

            if (!EntityManager.HasBuffer<ObjectRequirementElement>(e))
            {
                return true;
            }

            bool any = false;
            foreach (ObjectRequirementElement element in EntityManager.GetBuffer<ObjectRequirementElement>(e, true))
            {
                if (element.m_Group == SpawnBlockGroup) continue;
                if (element.m_Requirement == m_CityConfigurationSystem.defaultTheme) return true;
                any = true;
            }

            return !any;
        }

        /// <summary>
        /// Vehicle kinds the game could pick without AVO, but no longer can: every vehicle of that kind that fits the
        /// city's theme is switched off (AVO for Cities: Skylines warned the same way). The game picks road vehicles,
        /// helicopters, planes, ships and trains separately (a fire station's helipad needs a fire helicopter), so the
        /// check is per category and kind. Result: "Category" or, if the category has several kinds, "Category:Kind".
        /// Trailers and carriages do not count, they come with their tractor or locomotive.
        /// </summary>
        public List<string> KindsWithoutSpawn(List<VehicleInfo> catalog)
        {
            var possible = new HashSet<(VehicleCategory, string)>();
            var available = new HashSet<(VehicleCategory, string)>();
            var kinds = new Dictionary<VehicleCategory, HashSet<string>>();
            foreach (VehicleInfo info in catalog)
            {
                if (info.IsTrailer || !EntityManager.Exists(info.Entity))
                {
                    continue;
                }

                var key = (info.Category, VehicleKind(info.Entity));
                if (!kinds.TryGetValue(info.Category, out HashSet<string> set)) kinds[info.Category] = set = new HashSet<string>();
                set.Add(key.Item2);
                if (IsSelectable(info.Entity, vanilla: true)) possible.Add(key);
                if (IsSelectable(info.Entity, vanilla: false)) available.Add(key);
            }

            possible.ExceptWith(available);
            var list = new List<(VehicleCategory, string)>(possible);
            list.Sort();
            return list.ConvertAll(k => kinds[k.Item1].Count > 1 ? $"{k.Item1}:{k.Item2}" : k.Item1.ToString());
        }

        private string VehicleKind(Entity e)
        {
            if (EntityManager.HasComponent<HelicopterData>(e)) return "Helicopter";
            if (EntityManager.HasComponent<AirplaneData>(e)) return "Airplane";
            if (EntityManager.HasComponent<WatercraftData>(e)) return "Ship";
            if (EntityManager.HasComponent<TrainData>(e)) return "Rail";

            // Maintenance: road depots and parks use different vehicles (one category in the window).
            if (EntityManager.HasComponent<MaintenanceVehicleData>(e))
            {
                var maintenance = EntityManager.GetComponentData<MaintenanceVehicleData>(e);
                return (maintenance.m_MaintenanceType & Game.Simulation.MaintenanceType.Park) != 0 ? "Park" : "RoadService";
            }

            // Intelligence agency cars (e.g. AdministrationVehicle01) do not patrol: police stations cannot use them.
            if (EntityManager.HasComponent<PoliceCarData>(e)
                && EntityManager.GetComponentData<PoliceCarData>(e) is PoliceCarData police
                && (police.m_PurposeMask & PolicePurpose.Intelligence) != 0
                && (police.m_PurposeMask & PolicePurpose.Patrol) == 0)
            {
                return "Intelligence";
            }

            return "Road";
        }

        private static float Limit(float value, float min, float max) =>
            float.IsNaN(value) ? min : Math.Min(max, Math.Max(min, value));

        /// <summary>
        /// Builds a complete entry from a value snapshot (vanilla or current). Percent fields are relative to vanilla,
        /// so they come from the entry in use (or 100 % for vanilla).
        /// </summary>
        private VehicleValueEntry ReadEntry(string name, ValueSnapshot s, VehicleValueEntry applied, bool spawn)
        {
            var v = new VehicleValueEntry { Name = name };
            if (s.HasCar) Set(ref v, s.Car.m_MaxSpeed * KmhPerMs, s.Car.m_Acceleration, s.Car.m_Braking);
            else if (s.HasTrain) Set(ref v, s.Train.m_MaxSpeed * KmhPerMs, s.Train.m_Acceleration, s.Train.m_Braking);
            else if (s.HasWatercraft) Set(ref v, s.Watercraft.m_MaxSpeed * KmhPerMs, s.Watercraft.m_Acceleration, s.Watercraft.m_Braking);
            else if (s.HasAirplane) Set(ref v, s.Airplane.m_FlyingSpeed.y * KmhPerMs, s.Airplane.m_FlyingAcceleration, s.Airplane.m_FlyingBraking);
            else if (s.HasHelicopter)
            {
                v.MaxSpeed = Round(s.Helicopter.m_FlyingMaxSpeed * KmhPerMs);
                v.MaxSpeedSpecified = true;
                v.Acceleration = Round(s.Helicopter.m_FlyingAcceleration);
                v.AccelerationSpecified = true;
            }

            // 0 = the vehicle carries nothing itself (tractors, some engines) or has no limit (fire engines): no field.
            int capacity = CapacityOf(s);
            if (capacity > 0)
            {
                v.Capacity = capacity;
                v.CapacitySpecified = true;
            }

            if (s.HasPersonalCar)
            {
                v.Probability = s.PersonalCar.m_Probability;
                v.ProbabilitySpecified = true;
            }

            float2 turning = float2.zero;
            if (s.HasCar) turning = s.Car.m_Turning;
            else if (s.HasTrain) turning = s.Train.m_Turning;
            else if (s.HasWatercraft) turning = s.Watercraft.m_Turning;
            if (turning.x > 0f)
            {
                v.TurningSlow = Round(math.degrees(turning.x));
                v.TurningFast = Round(math.degrees(turning.y));
                v.TurningSlowSpecified = v.TurningFastSpecified = true;
            }

            if (s.HasSwaying)
            {
                v.Springs = applied != null && applied.SpringsSpecified ? applied.Springs : 100f;
                v.Dampers = applied != null && applied.DampersSpecified ? applied.Dampers : 100f;
                v.Lean = applied != null && applied.LeanSpecified ? applied.Lean : 100f;
                v.Nod = applied != null && applied.NodSpecified ? applied.Nod : 100f;
                v.SpringsSpecified = v.DampersSpecified = v.LeanSpecified = v.NodSpecified = true;
            }

            if (s.HasSideEffects)
            {
                v.RoadWear = applied != null && applied.RoadWearSpecified ? applied.RoadWear : 100f;
                v.Noise = applied != null && applied.NoiseSpecified ? applied.Noise : 100f;
                v.AirPollution = applied != null && applied.AirPollutionSpecified ? applied.AirPollution : 100f;
                v.NoiseSpecified = v.AirPollutionSpecified = true;
                // Road wear only where the game uses it: road vehicles and trams (tracks in a road). Ships and aircraft
                // wear nothing down; wear of railway and metro tracks slows nothing and is never maintained.
                v.RoadWearSpecified = s.HasCar || (s.HasTrain && (s.Train.m_TrackType & Game.Net.TrackTypes.Tram) != 0);
            }

            if (s.HasCar && s.Car.m_SizeClass <= SizeClass.Large)
            {
                v.SizeClass = s.Car.m_SizeClass.ToString();
            }

            if (s.HasDeliveryTruck && s.DeliveryTruck.m_TransportedResources != Resource.NoResource)
            {
                v.Goods = GoodsToString(s.DeliveryTruck.m_TransportedResources);
            }

            v.Spawn = spawn;
            v.SpawnSpecified = true;
            return v;
        }

        private static void Set(ref VehicleValueEntry v, float speedKmh, float acc, float brake)
        {
            v.MaxSpeed = Round(speedKmh);
            v.MaxSpeedSpecified = true;
            v.Acceleration = Round(acc);
            v.AccelerationSpecified = true;
            v.Braking = Round(brake);
            v.BrakingSpecified = true;
        }

        // ------------------------------------------------------------------ helpers

        private Dictionary<string, Entity> BuildNameIndex()
        {
            var byName = new Dictionary<string, Entity>(StringComparer.Ordinal);
            foreach (Entity e in m_Originals.Keys)
            {
                if (EntityManager.Exists(e) && m_PrefabSystem.TryGetPrefab(e, out PrefabBase prefab) && !byName.ContainsKey(prefab.name))
                {
                    byName.Add(prefab.name, e);
                }
            }

            return byName;
        }

        private bool TryRead<T>(Entity e, out T data)
            where T : unmanaged, IComponentData
        {
            if (EntityManager.HasComponent<T>(e))
            {
                data = EntityManager.GetComponentData<T>(e);
                return true;
            }

            data = default;
            return false;
        }

        private static float Round(float value) => (float)Math.Round(value, 2);

        private static string F(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        private struct ValueSnapshot
        {
            public bool HasCar; public CarData Car;
            public bool HasTrain; public TrainData Train;
            public bool HasWatercraft; public WatercraftData Watercraft;
            public bool HasAirplane; public AirplaneData Airplane;
            public bool HasHelicopter; public HelicopterData Helicopter;
            public bool HasPersonalCar; public PersonalCarData PersonalCar;
            public bool HasPublicTransport; public PublicTransportVehicleData PublicTransport;
            public bool HasTaxi; public TaxiData Taxi;
            public bool HasGarbageTruck; public GarbageTruckData GarbageTruck;
            public bool HasPostVan; public PostVanData PostVan;
            public bool HasFireEngine; public FireEngineData FireEngine;
            public bool HasPoliceCar; public PoliceCarData PoliceCar;
            public bool HasMaintenance; public MaintenanceVehicleData Maintenance;
            public bool HasWork; public WorkVehicleData Work;
            public bool HasDeliveryTruck; public DeliveryTruckData DeliveryTruck;
            public bool HasCargoTransport; public CargoTransportVehicleData CargoTransport;
            public bool HasSwaying; public SwayingData Swaying;
            public bool HasSideEffects; public VehicleSideEffectData SideEffects;
            public bool HadRequirementBuffer;
        }
    }
}
