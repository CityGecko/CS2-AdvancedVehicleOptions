// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.Linq;
using Colossal.Serialization.Entities;
using Game;
using Game.Common;
using Game.Prefabs;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// Diagnosis for reports like "the car drives faster than the road allows": after loading a city it compares the speed
    /// limit of every car lane and track lane with the limit of its road or track prefab (the number on the signs) and writes
    /// how many lanes have which factor to the log. Once at load (the values from the savegame) and once a minute later
    /// (after other mods had their turn). Lanes a mod marked (Vehicle Controller: OriginalLaneSpeedLimit) are counted by
    /// the component's name only; AVO does not depend on that mod and changes nothing.
    /// </summary>
    public partial class LaneSpeedCheckSystem : GameSystemBase
    {
        /// <summary>"High-Speed Highways" policy of the game: highway lanes get exactly this limit (400 km/h).</summary>
        private const float UnlimitedHighway = 111.111115f;

        private EntityQuery m_CarLanes;
        private EntityQuery m_TrackLanes;
        private ComponentType? m_MarkedByOtherMod;
        private float m_SecondCheckAt = -1f;

        protected override void OnCreate()
        {
            base.OnCreate();
            m_CarLanes = GetEntityQuery(
                ComponentType.ReadOnly<Game.Net.CarLane>(), ComponentType.ReadOnly<Owner>(),
                ComponentType.Exclude<Deleted>(), ComponentType.Exclude<Temp>());
            m_TrackLanes = GetEntityQuery(
                ComponentType.ReadOnly<Game.Net.TrackLane>(), ComponentType.ReadOnly<Owner>(),
                ComponentType.Exclude<Deleted>(), ComponentType.Exclude<Temp>());

            // Found by name, so AVO needs no reference to the other mod.
            foreach (TypeManager.TypeInfo info in TypeManager.AllTypes)
            {
                if (info.Type != null && info.Type.Name == "OriginalLaneSpeedLimit")
                {
                    m_MarkedByOtherMod = ComponentType.ReadOnly(info.TypeIndex);
                    break;
                }
            }
        }

        protected override void OnGameLoadingComplete(Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            m_SecondCheckAt = -1f;
            if (mode != GameMode.Game) return;
            Check("at load (values from the savegame)");
            LogPrefabSpeeds();
            m_SecondCheckAt = UnityEngine.Time.realtimeSinceStartup + 60f;
        }

        protected override void OnUpdate()
        {
            if (m_SecondCheckAt < 0f || UnityEngine.Time.realtimeSinceStartup < m_SecondCheckAt) return;
            m_SecondCheckAt = -1f;
            Check("one minute after loading");
        }

        private void Check(string when)
        {
            try
            {
                CompleteDependency();
                var carLimit = new SortedDictionary<double, int>();
                var carDefault = new SortedDictionary<double, int>();
                int highwayPolicy = 0, carWithoutRoad = 0;
                using (NativeArray<Entity> lanes = m_CarLanes.ToEntityArray(Allocator.Temp))
                {
                    foreach (Entity lane in lanes)
                    {
                        Game.Net.CarLane carLane = EntityManager.GetComponentData<Game.Net.CarLane>(lane);
                        if (!TryGetPrefabLimit<RoadData>(lane, out float road))
                        {
                            carWithoutRoad++;
                            continue;
                        }

                        if ((carLane.m_Flags & Game.Net.CarLaneFlags.Highway) != 0 && Math.Abs(carLane.m_SpeedLimit - UnlimitedHighway) < 0.01f)
                        {
                            highwayPolicy++;
                            continue;
                        }

                        Count(carLimit, carLane.m_SpeedLimit / road);
                        Count(carDefault, carLane.m_DefaultSpeedLimit / road);
                    }
                }

                var trackLimit = new SortedDictionary<double, int>();
                using (NativeArray<Entity> lanes = m_TrackLanes.ToEntityArray(Allocator.Temp))
                {
                    foreach (Entity lane in lanes)
                    {
                        if (TryGetPrefabLimit<TrackData>(lane, out float track))
                        {
                            Count(trackLimit, EntityManager.GetComponentData<Game.Net.TrackLane>(lane).m_SpeedLimit / track);
                        }
                    }
                }

                int marked = m_MarkedByOtherMod.HasValue ? GetEntityQuery(m_MarkedByOtherMod.Value).CalculateEntityCount() : 0;
                Mod.log.Info($"Lane speed check {when}: factor = speed limit of the lane / limit of its road (the signs)."
                    + $"\n  Car lanes, limit the vehicles use: {Format(carLimit)}"
                    + $"\n  Car lanes, default limit of the lane: {Format(carDefault)}"
                    + $"\n  Highway lanes at 400 km/h (policy \"High-Speed Highways\"): {highwayPolicy}; car lanes without a road prefab (buildings, parking): {carWithoutRoad}"
                    + $"\n  Track lanes (train, tram, subway): {Format(trackLimit)}"
                    + $"\n  Lanes marked by another mod (component OriginalLaneSpeedLimit, Vehicle Controller): "
                    + (m_MarkedByOtherMod.HasValue ? marked.ToString() : "none, that mod is not loaded"));
            }
            catch (Exception e)
            {
                Mod.log.Warn($"Lane speed check {when} failed: {e.Message}");
            }
        }

        /// <summary>
        /// Proof for the factor between the speed of a road and the number on its signs: lists the speed of every road prefab
        /// and the value of every speed limit sign prefab, with their names. If the sign called "...40..." has the value 80,
        /// the game drives twice as fast as the signs say.
        /// </summary>
        private void LogPrefabSpeeds()
        {
            try
            {
                PrefabSystem prefabs = World.GetOrCreateSystemManaged<PrefabSystem>();
                uint speedSign = TrafficSignData.GetTypeMask(TrafficSignType.SpeedLimit);

                var roads = new SortedDictionary<int, List<string>>();
                EntityQuery roadQuery = GetEntityQuery(ComponentType.ReadOnly<RoadData>(), ComponentType.ReadOnly<PrefabData>());
                using (NativeArray<Entity> entities = roadQuery.ToEntityArray(Allocator.Temp))
                {
                    foreach (Entity e in entities)
                    {
                        int kmh = (int)Math.Round(EntityManager.GetComponentData<RoadData>(e).m_SpeedLimit * 3.6f);
                        if (!roads.TryGetValue(kmh, out List<string> names)) roads[kmh] = names = new List<string>();
                        names.Add(prefabs.GetPrefabName(e));
                    }
                }

                var tracks = new SortedDictionary<int, List<string>>();
                EntityQuery trackQuery = GetEntityQuery(ComponentType.ReadOnly<TrackData>(), ComponentType.ReadOnly<PrefabData>());
                using (NativeArray<Entity> entities = trackQuery.ToEntityArray(Allocator.Temp))
                {
                    foreach (Entity e in entities)
                    {
                        int kmh = (int)Math.Round(EntityManager.GetComponentData<TrackData>(e).m_SpeedLimit * 3.6f);
                        if (!tracks.TryGetValue(kmh, out List<string> names)) tracks[kmh] = names = new List<string>();
                        names.Add(prefabs.GetPrefabName(e));
                    }
                }

                var signs = new List<string>();
                EntityQuery signQuery = GetEntityQuery(ComponentType.ReadOnly<TrafficSignData>(), ComponentType.ReadOnly<PrefabData>());
                using (NativeArray<Entity> entities = signQuery.ToEntityArray(Allocator.Temp))
                {
                    foreach (Entity e in entities)
                    {
                        TrafficSignData sign = EntityManager.GetComponentData<TrafficSignData>(e);
                        if ((sign.m_TypeMask & speedSign) != 0) signs.Add($"{prefabs.GetPrefabName(e)} = {sign.m_SpeedLimit}");
                    }
                }

                signs.Sort(StringComparer.Ordinal);
                Mod.log.Info("Speed of the road prefabs (m/s x 3.6 = km/h the vehicles may drive):\n  "
                    + string.Join("\n  ", roads.Select(r => $"{r.Key} km/h: {string.Join(", ", r.Value.OrderBy(n => n, StringComparer.Ordinal))}"))
                    + "\nSpeed of the track prefabs (train, tram, subway):\n  "
                    + string.Join("\n  ", tracks.Select(r => $"{r.Key} km/h: {string.Join(", ", r.Value.OrderBy(n => n, StringComparer.Ordinal))}"))
                    + $"\nSpeed limit sign prefabs (value the game compares with the lane's km/h when it picks a sign), {signs.Count}:\n  "
                    + string.Join("\n  ", signs));
            }
            catch (Exception e)
            {
                Mod.log.Warn($"Listing the road and sign speeds failed: {e.Message}");
            }
        }

        /// <summary>Limit of the road or track prefab of the lane's owner (edge or node), in m/s.</summary>
        private bool TryGetPrefabLimit<T>(Entity lane, out float limit) where T : unmanaged, IComponentData
        {
            limit = 0f;
            Entity owner = EntityManager.GetComponentData<Owner>(lane).m_Owner;
            if (!EntityManager.HasComponent<PrefabRef>(owner)) return false;
            Entity prefab = EntityManager.GetComponentData<PrefabRef>(owner).m_Prefab;
            if (!EntityManager.HasComponent<T>(prefab)) return false;
            T data = EntityManager.GetComponentData<T>(prefab);
            limit = data is RoadData road ? road.m_SpeedLimit : data is TrackData track ? track.m_SpeedLimit : 0f;
            return limit > 0f;
        }

        /// <summary>Factors in steps of 0.05, so lanes at intersections (a mix of two roads) do not make a long list.</summary>
        private static void Count(SortedDictionary<double, int> counts, float factor)
        {
            double key = Math.Round(factor * 20.0) / 20.0;
            counts.TryGetValue(key, out int n);
            counts[key] = n + 1;
        }

        /// <summary>The most frequent factors first, e.g. "x1.00: 95000, x2.00: 6000 (of 101000)".</summary>
        private static string Format(SortedDictionary<double, int> counts)
        {
            int total = counts.Values.Sum();
            if (total == 0) return "none";
            var top = counts.OrderByDescending(c => c.Value).Take(6).Select(c => $"x{c.Key:0.00}: {c.Value}");
            int rest = total - counts.OrderByDescending(c => c.Value).Take(6).Sum(c => c.Value);
            return string.Join(", ", top) + (rest > 0 ? $", other: {rest}" : string.Empty) + $" (of {total})";
        }
    }
}
