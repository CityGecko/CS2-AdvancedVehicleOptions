// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using AdvancedVehicleOptions.Data;
using Colossal.PSI.Common;
using Game.Prefabs;
using Game.SceneFlow;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// Vehicle list for the AVO window: category, localized name, trailers under their tractor, DLC and origin.
    /// Everything is read from the prefabs; nothing is changed here.
    /// </summary>
    public partial class VehicleValueSystem
    {
        /// <summary>
        /// All loaded vehicle prefabs in list order: by category, then by name, each trailer or carriage directly
        /// after the vehicle it is listed under. Names follow the game's current language.
        /// </summary>
        public List<VehicleInfo> GetCatalog()
        {
            var infos = new Dictionary<Entity, VehicleInfo>();
            using (NativeArray<Entity> entities = m_VehicleQuery.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity e in entities)
                {
                    if (m_PrefabSystem.TryGetPrefab(e, out PrefabBase prefab))
                    {
                        infos[e] = Describe(e, prefab);
                    }
                }
            }

            FindParents(infos);
            return Order(infos.Values);
        }

        /// <summary>Category of one vehicle prefab, from its components.</summary>
        public VehicleCategory GetCategory(Entity e)
        {
            if (EntityManager.HasComponent<BicycleData>(e)) return VehicleCategory.Bicycle;
            if (EntityManager.HasComponent<PersonalCarData>(e)) return VehicleCategory.PrivateCar;
            if (EntityManager.HasComponent<TaxiData>(e)) return VehicleCategory.Taxi;
            if (EntityManager.HasComponent<PoliceCarData>(e)) return VehicleCategory.Police;
            if (EntityManager.HasComponent<FireEngineData>(e)) return VehicleCategory.FireRescue;
            if (EntityManager.HasComponent<AmbulanceData>(e)) return VehicleCategory.Healthcare;
            if (EntityManager.HasComponent<HearseData>(e)) return VehicleCategory.Deathcare;
            if (EntityManager.HasComponent<GarbageTruckData>(e)) return VehicleCategory.Garbage;
            if (EntityManager.HasComponent<PostVanData>(e)) return VehicleCategory.Post;

            // Roads and parks in one category (Karl 18.12., as "Maintenance" in AVO for Cities: Skylines);
            // the spawn warning still tells road and park vehicles apart (VehicleKind).
            if (EntityManager.HasComponent<MaintenanceVehicleData>(e)) return VehicleCategory.Maintenance;

            if (TryRead(e, out PublicTransportVehicleData pt))
            {
                if ((pt.m_PurposeMask & PublicTransportPurpose.TransportLine) == 0)
                {
                    if ((pt.m_PurposeMask & PublicTransportPurpose.PrisonerTransport) != 0) return VehicleCategory.PrisonerTransport;
                    if ((pt.m_PurposeMask & PublicTransportPurpose.Evacuation) != 0) return VehicleCategory.Evacuation;
                }

                switch (pt.m_TransportType)
                {
                    case TransportType.Bus: return VehicleCategory.Bus;
                    case TransportType.Tram: return VehicleCategory.Tram;
                    case TransportType.Subway: return VehicleCategory.Subway;
                    case TransportType.Train: return VehicleCategory.PassengerTrain;
                    case TransportType.Ship: return VehicleCategory.PassengerShip;
                    case TransportType.Ferry: return VehicleCategory.Ferry;
                    case TransportType.Airplane: return VehicleCategory.PassengerPlane;
                    case TransportType.Helicopter: return VehicleCategory.PassengerHelicopter;
                    case TransportType.Rocket: return VehicleCategory.Rocket;
                    default: return VehicleCategory.Other;
                }
            }

            if (EntityManager.HasComponent<CargoTransportVehicleData>(e))
            {
                if (EntityManager.HasComponent<TrainData>(e)) return VehicleCategory.CargoTrain;
                if (EntityManager.HasComponent<WatercraftData>(e)) return VehicleCategory.CargoShip;
                if (EntityManager.HasComponent<AircraftData>(e)) return VehicleCategory.CargoPlane;
                return VehicleCategory.Other;
            }

            if (EntityManager.HasComponent<DeliveryTruckData>(e)) return VehicleCategory.Truck;

            if (TryRead(e, out WorkVehicleData work))
            {
                switch (work.m_MapFeature)
                {
                    case Game.Areas.MapFeature.FertileLand: return VehicleCategory.Farming;
                    case Game.Areas.MapFeature.Forest: return VehicleCategory.Forestry;
                    case Game.Areas.MapFeature.Ore: return VehicleCategory.Mining;
                    case Game.Areas.MapFeature.Oil: return VehicleCategory.Oil;
                    case Game.Areas.MapFeature.Fish: return VehicleCategory.Fishing;
                    default: return VehicleCategory.OtherWork;
                }
            }

            // Freight locomotives carry nothing themselves.
            if (EntityManager.HasComponent<TrainEngineData>(e)) return VehicleCategory.CargoTrain;
            return VehicleCategory.Other;
        }

        private VehicleInfo Describe(Entity e, PrefabBase prefab)
        {
            var info = new VehicleInfo
            {
                Entity = e,
                Name = prefab.name,
                Category = GetCategory(e),
            };

            // Same name lookup as the game's NameSystem / PrefabUISystem.
            string id = prefab.TryGet(out Game.Prefabs.Localization localization) && !string.IsNullOrEmpty(localization.m_LocalizationID)
                ? localization.m_LocalizationID
                : "Assets.NAME[" + prefab.name + "]";
            var dictionary = GameManager.instance?.localizationManager?.activeDictionary;
            if (dictionary != null && dictionary.TryGetValue(id, out string displayName) && !string.IsNullOrWhiteSpace(displayName))
            {
                info.DisplayName = displayName;
                info.HasLocalizedName = true;
            }
            else
            {
                info.DisplayName = prefab.name;
            }

            if (prefab.TryGet(out ContentPrerequisite content) && content.m_ContentPrerequisite != null)
            {
                info.Dlc = content.m_ContentPrerequisite.TryGet(out DlcRequirement dlc)
                    ? PlatformManager.instance?.GetDlcName(dlc.m_Dlc)
                    : null;
                if (string.IsNullOrEmpty(info.Dlc))
                {
                    info.Dlc = content.m_ContentPrerequisite.name;
                }
            }

            if (prefab.isSubscribedMod) info.Origin = VehicleOrigin.ParadoxMods;
            else if (!prefab.isBuiltin) info.Origin = VehicleOrigin.Local;
            else info.Origin = info.Dlc != null ? VehicleOrigin.Dlc : VehicleOrigin.Game;

            if (prefab.isSubscribedMod) info.ModId = prefab.asset?.GetMeta().platformID;

            // Thumbnail URLs only work in the editor; without an icon the window uses the parent's or the category icon.
            info.Icon = prefab.TryGet(out UIObject ui) && !string.IsNullOrEmpty(ui.m_Icon) ? ui.m_Icon : string.Empty;
            m_Originals.TryGetValue(e, out ValueSnapshot original);
            ReplaceBrokenIcon(info, original);
            return info;
        }

        /// <summary>
        /// Trailers: the fixed tractor, otherwise every tractor of the same category with the same coupling type.
        /// Train carriages: the locomotives / front cars that name them, otherwise (freight wagons, chosen by cargo)
        /// every locomotive of the same category that takes any wagon.
        /// </summary>
        private void FindParents(Dictionary<Entity, VehicleInfo> infos)
        {
            foreach (var kv in infos)
            {
                Entity e = kv.Key;
                VehicleInfo info = kv.Value;
                var pullers = new List<VehicleInfo>();

                if (TryRead(e, out CarTrailerData trailer))
                {
                    if (trailer.m_FixedTractor != Entity.Null && infos.TryGetValue(trailer.m_FixedTractor, out VehicleInfo fixedTractor))
                    {
                        pullers.Add(fixedTractor);
                    }
                    else
                    {
                        // Same category first; work trailers may carry a different map feature than their tractor.
                        for (int pass = 0; pass < 2 && pullers.Count == 0; pass++)
                        {
                            foreach (var other in infos)
                            {
                                if (other.Key != e && (pass == 1 || other.Value.Category == info.Category)
                                    && TryRead(other.Key, out CarTractorData tractor)
                                    && tractor.m_TrailerType == trailer.m_TrailerType
                                    && (tractor.m_FixedTrailer == Entity.Null || tractor.m_FixedTrailer == e))
                                {
                                    pullers.Add(other.Value);
                                }
                            }
                        }
                    }
                }
                else if (EntityManager.HasComponent<TrainCarriageData>(e) && !EntityManager.HasComponent<TrainEngineData>(e))
                {
                    foreach (var other in infos)
                    {
                        if (other.Key != e && EntityManager.HasBuffer<VehicleCarriageElement>(other.Key))
                        {
                            foreach (VehicleCarriageElement carriage in EntityManager.GetBuffer<VehicleCarriageElement>(other.Key, true))
                            {
                                if (carriage.m_Prefab == e)
                                {
                                    pullers.Add(other.Value);
                                    break;
                                }
                            }
                        }
                    }

                    if (pullers.Count == 0)
                    {
                        foreach (var other in infos)
                        {
                            if (other.Key != e && other.Value.Category == info.Category && EntityManager.HasBuffer<VehicleCarriageElement>(other.Key))
                            {
                                foreach (VehicleCarriageElement carriage in EntityManager.GetBuffer<VehicleCarriageElement>(other.Key, true))
                                {
                                    if (carriage.m_Prefab == Entity.Null)
                                    {
                                        pullers.Add(other.Value);
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }

                if (pullers.Count == 0)
                {
                    continue;
                }

                pullers.Sort(CompareByName);
                foreach (VehicleInfo puller in pullers)
                {
                    info.PulledBy.Add(puller.Name);
                }

                info.Parent = pullers[0].Name;
            }

            // A tractor that is itself listed as a trailer (e.g. a carriage pulling another) stays top level,
            // so the list is never more than one level deep.
            var byName = new Dictionary<string, VehicleInfo>(StringComparer.Ordinal);
            foreach (VehicleInfo info in infos.Values) byName[info.Name] = info;
            foreach (VehicleInfo info in infos.Values)
            {
                if (info.Parent != null && byName.TryGetValue(info.Parent, out VehicleInfo parent) && parent.Parent != null)
                {
                    parent.Parent = null;
                }
            }

            // A trailer is listed in the category of the vehicle it is shown under (and shows its icon if it has none).
            foreach (VehicleInfo info in infos.Values)
            {
                if (info.Parent != null && byName.TryGetValue(info.Parent, out VehicleInfo parent))
                {
                    info.Category = parent.Category;
                    if (string.IsNullOrEmpty(info.Icon)) info.Icon = parent.Icon;
                }
            }
        }

        private static List<VehicleInfo> Order(IEnumerable<VehicleInfo> all)
        {
            var roots = new List<VehicleInfo>();
            var children = new Dictionary<string, List<VehicleInfo>>(StringComparer.Ordinal);
            foreach (VehicleInfo info in all)
            {
                if (info.Parent == null)
                {
                    roots.Add(info);
                    continue;
                }

                if (!children.TryGetValue(info.Parent, out List<VehicleInfo> list))
                {
                    children[info.Parent] = list = new List<VehicleInfo>();
                }

                list.Add(info);
            }

            roots.Sort((a, b) => a.Category != b.Category ? a.Category.CompareTo(b.Category) : CompareByName(a, b));
            var ordered = new List<VehicleInfo>();
            foreach (VehicleInfo root in roots)
            {
                ordered.Add(root);
                if (children.TryGetValue(root.Name, out List<VehicleInfo> list))
                {
                    list.Sort(CompareByName);
                    ordered.AddRange(list);
                }
            }

            return ordered;
        }

        private static int CompareByName(VehicleInfo a, VehicleInfo b)
        {
            int c = string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCultureIgnoreCase);
            return c != 0 ? c : string.CompareOrdinal(a.Name, b.Name);
        }
    }
}
