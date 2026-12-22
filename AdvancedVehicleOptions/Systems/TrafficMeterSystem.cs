// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using Colossal.Serialization.Entities;
using Game;
using Game.Common;
using Game.Net;
using Game.Objects;
using Game.Prefabs;
using Game.Simulation;
using Game.Tools;
using Game.Vehicles;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// Development tool: writes the traffic flow to the log, once per simulated minute, to compare vehicle values.
    /// Counts simulation steps instead of real time, so runs with different frame rates or game speeds are comparable.
    /// The game's own traffic flow is smoothed over days and stored in the savegame; "of possible speed" is measured now.
    /// </summary>
    public partial class TrafficMeterSystem : GameSystemBase
    {
        private const uint FramesPerMinute = 3600;
        private const uint FramesPerSample = 240;
        private const float Standing = 0.5f;

        private SimulationSystem m_Simulation;
        private TimeSystem m_Time;
        private VehicleValueSystem m_Values;
        private EntityQuery m_CarQuery;
        private EntityQuery m_RoadQuery;

        private bool m_InCity;
        private uint m_Start;
        private uint m_NextSample;
        private int m_Minute;
        private int m_SeenVersion;

        private int m_Samples;
        private double m_Cars;
        private double m_StandingCars;
        private double m_Speed;
        private double m_PossibleSpeed;

        protected override void OnCreate()
        {
            base.OnCreate();
            m_Simulation = World.GetOrCreateSystemManaged<SimulationSystem>();
            m_Time = World.GetOrCreateSystemManaged<TimeSystem>();
            m_Values = World.GetOrCreateSystemManaged<VehicleValueSystem>();
            m_CarQuery = GetEntityQuery(
                ComponentType.ReadOnly<Car>(), ComponentType.ReadOnly<CarCurrentLane>(), ComponentType.ReadOnly<PrefabRef>(),
                ComponentType.Exclude<Deleted>(), ComponentType.Exclude<Temp>(), ComponentType.Exclude<Unspawned>());
            // Same roads as the traffic view of the game (TrafficInfoviewUISystem).
            m_RoadQuery = GetEntityQuery(
                ComponentType.ReadOnly<Aggregated>(), ComponentType.ReadOnly<Edge>(), ComponentType.ReadOnly<Road>(),
                ComponentType.Exclude<Temp>(), ComponentType.Exclude<Deleted>(), ComponentType.Exclude<Native>());
        }

        protected override void OnGameLoadingComplete(Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            m_InCity = mode == GameMode.Game;
            m_SeenVersion = -1;
        }

        protected override void OnUpdate()
        {
            if (!m_InCity || !(Mod.Settings?.LogTraffic ?? false)) return;

            uint frame = m_Simulation.frameIndex;
            if (m_SeenVersion != m_Values.AppliedVersion)
            {
                // Loaded city or changed values: start again at minute 0.
                m_SeenVersion = m_Values.AppliedVersion;
                m_Start = frame;
                m_NextSample = frame + FramesPerSample;
                m_Minute = 0;
                Clear();
                Mod.log.Info($"Traffic: measuring starts, {m_Values.ChangedCount} vehicles changed by AVO, game's traffic flow {GameFlow()}");
                return;
            }

            if (frame < m_NextSample) return;
            m_NextSample = frame + FramesPerSample;
            Sample();

            if (frame - m_Start >= (uint)(m_Minute + 1) * FramesPerMinute)
            {
                m_Minute++;
                Report();
                Clear();
            }
        }

        private void Clear()
        {
            m_Samples = 0;
            m_Cars = m_StandingCars = m_Speed = m_PossibleSpeed = 0;
        }

        /// <summary>Speed of every car on a road now, and the speed it could have there (speed limit or its own maximum).</summary>
        private void Sample()
        {
            m_Samples++;
            ComponentLookup<Moving> moving = GetComponentLookup<Moving>(true);
            ComponentLookup<Game.Net.CarLane> lanes = GetComponentLookup<Game.Net.CarLane>(true);
            ComponentLookup<CarData> carData = GetComponentLookup<CarData>(true);
            ComponentLookup<BicycleData> bicycles = GetComponentLookup<BicycleData>(true);
            CompleteDependency();
            using (NativeArray<Entity> cars = m_CarQuery.ToEntityArray(Allocator.TempJob))
            using (NativeArray<CarCurrentLane> current = m_CarQuery.ToComponentDataArray<CarCurrentLane>(Allocator.TempJob))
            using (NativeArray<PrefabRef> prefabs = m_CarQuery.ToComponentDataArray<PrefabRef>(Allocator.TempJob))
            {
                EntityManager.CompleteDependencyBeforeRO<Moving>();
                EntityManager.CompleteDependencyBeforeRO<Game.Net.CarLane>();
                for (int i = 0; i < cars.Length; i++)
                {
                    if (!lanes.TryGetComponent(current[i].m_Lane, out Game.Net.CarLane lane)
                        || !carData.TryGetComponent(prefabs[i].m_Prefab, out CarData data)
                        || bicycles.HasComponent(prefabs[i].m_Prefab))
                    {
                        continue;
                    }

                    float speed = moving.TryGetComponent(cars[i], out Moving m) ? math.length(m.m_Velocity) : 0f;
                    m_Cars++;
                    if (speed < Standing) m_StandingCars++;
                    m_Speed += speed;
                    m_PossibleSpeed += math.min(lane.m_SpeedLimit, data.m_MaxSpeed);
                }
            }
        }

        private void Report()
        {
            if (m_Cars <= 0)
            {
                Mod.log.Info($"Traffic minute {m_Minute}: no cars on the roads");
                return;
            }

            int minutes = (int)(m_Time.normalizedTime * 24f * 60f);
            Mod.log.Info($"Traffic minute {m_Minute} ({minutes / 60:00}:{minutes % 60:00}): {100.0 * m_Speed / m_PossibleSpeed:0.0} % of possible speed, "
                + $"average {3.6 * m_Speed / m_Cars:0.0} km/h, {100.0 * m_StandingCars / m_Cars:0.0} % standing, {m_Cars / m_Samples:0} cars on roads, "
                + $"game's traffic flow {GameFlow()}");
        }

        /// <summary>The four values of the game's traffic view (night, morning, day, evening).</summary>
        private string GameFlow()
        {
            using (NativeArray<Road> roads = m_RoadQuery.ToComponentDataArray<Road>(Allocator.TempJob))
            {
                if (roads.Length == 0) return "-";
                float4 sum = 0f;
                foreach (Road road in roads) sum += NetUtils.GetTrafficFlowSpeed(road);
                float4 flow = sum * 100f / roads.Length;
                return $"{flow.x:0.0} / {flow.y:0.0} / {flow.z:0.0} / {flow.w:0.0} %";
            }
        }
    }
}
