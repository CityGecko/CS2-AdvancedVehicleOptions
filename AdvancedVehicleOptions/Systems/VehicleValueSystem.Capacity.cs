// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using Game.Prefabs;
using Unity.Entities;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// What a vehicle carries. Only where the game's logic uses it: hearse and ambulance also have a number
    /// (HearseData, AmbulanceData), but it is only shown in the developer menu - they always carry one person.
    /// </summary>
    public partial class VehicleValueSystem
    {
        /// <summary>The game adds up the capacities of many vehicles in an int.</summary>
        private const int MaxCapacity = 10000000;

        /// <summary>
        /// Passengers, cargo, garbage, mail, water, arrested people or work per trip. 0 = the vehicle carries nothing
        /// itself (tractors, some engines) or has no limit (fire engines).
        /// </summary>
        private static int CapacityOf(ValueSnapshot s)
        {
            if (s.HasPublicTransport && s.PublicTransport.m_PassengerCapacity > 0) return s.PublicTransport.m_PassengerCapacity;
            if (s.HasTaxi && s.Taxi.m_PassengerCapacity > 0) return s.Taxi.m_PassengerCapacity;
            if (s.HasDeliveryTruck && s.DeliveryTruck.m_CargoCapacity > 0) return s.DeliveryTruck.m_CargoCapacity;
            if (s.HasCargoTransport && s.CargoTransport.m_CargoCapacity > 0) return s.CargoTransport.m_CargoCapacity;
            if (s.HasPersonalCar && s.PersonalCar.m_PassengerCapacity > 0) return s.PersonalCar.m_PassengerCapacity;
            if (s.HasGarbageTruck && s.GarbageTruck.m_GarbageCapacity > 0) return s.GarbageTruck.m_GarbageCapacity;
            if (s.HasPostVan && s.PostVan.m_MailCapacity > 0) return s.PostVan.m_MailCapacity;
            if (s.HasFireEngine && s.FireEngine.m_ExtinguishingCapacity > 0) return (int)Math.Round(s.FireEngine.m_ExtinguishingCapacity);
            if (s.HasPoliceCar && s.PoliceCar.m_CriminalCapacity > 0) return s.PoliceCar.m_CriminalCapacity;
            if (s.HasMaintenance && s.Maintenance.m_MaintenanceCapacity > 0) return s.Maintenance.m_MaintenanceCapacity;
            if (s.HasWork && s.Work.m_MaxWorkAmount > 0) return (int)Math.Round(s.Work.m_MaxWorkAmount);
            return 0;
        }

        /// <summary>
        /// Same order as CapacityOf. At least 1: 0 has its own meaning in the game (tractor, no limit, vehicle not used).
        /// </summary>
        private void ApplyCapacity(Entity e, ValueSnapshot o, int capacity, List<string> changes)
        {
            int c = Math.Min(MaxCapacity, Math.Max(1, capacity));
            string kind = null;
            if (o.HasPublicTransport && o.PublicTransport.m_PassengerCapacity > 0)
            {
                PublicTransportVehicleData d = o.PublicTransport;
                d.m_PassengerCapacity = c;
                EntityManager.SetComponentData(e, d);
                kind = "passengers";
            }
            else if (o.HasTaxi && o.Taxi.m_PassengerCapacity > 0)
            {
                TaxiData d = o.Taxi;
                d.m_PassengerCapacity = c;
                EntityManager.SetComponentData(e, d);
                kind = "passengers";
            }
            else if (o.HasDeliveryTruck && o.DeliveryTruck.m_CargoCapacity > 0)
            {
                DeliveryTruckData d = o.DeliveryTruck;
                d.m_CargoCapacity = c;
                EntityManager.SetComponentData(e, d);
                kind = "cargo";
            }
            else if (o.HasCargoTransport && o.CargoTransport.m_CargoCapacity > 0)
            {
                CargoTransportVehicleData d = o.CargoTransport;
                d.m_CargoCapacity = c;
                EntityManager.SetComponentData(e, d);
                kind = "cargo";
            }
            else if (o.HasPersonalCar && o.PersonalCar.m_PassengerCapacity > 0)
            {
                PersonalCarData d = o.PersonalCar;
                d.m_PassengerCapacity = c;
                EntityManager.SetComponentData(e, d);
                kind = "passengers";
            }
            else if (o.HasGarbageTruck && o.GarbageTruck.m_GarbageCapacity > 0)
            {
                GarbageTruckData d = o.GarbageTruck;
                d.m_GarbageCapacity = c;
                EntityManager.SetComponentData(e, d);
                kind = "garbage";
            }
            else if (o.HasPostVan && o.PostVan.m_MailCapacity > 0)
            {
                PostVanData d = o.PostVan;
                d.m_MailCapacity = c;
                EntityManager.SetComponentData(e, d);
                kind = "mail";
            }
            else if (o.HasFireEngine && o.FireEngine.m_ExtinguishingCapacity > 0)
            {
                FireEngineData d = o.FireEngine;
                d.m_ExtinguishingCapacity = c;
                EntityManager.SetComponentData(e, d);
                kind = "water";
            }
            else if (o.HasPoliceCar && o.PoliceCar.m_CriminalCapacity > 0)
            {
                PoliceCarData d = o.PoliceCar;
                d.m_CriminalCapacity = c;
                EntityManager.SetComponentData(e, d);
                kind = "arrested";
            }
            else if (o.HasMaintenance && o.Maintenance.m_MaintenanceCapacity > 0)
            {
                MaintenanceVehicleData d = o.Maintenance;
                d.m_MaintenanceCapacity = c;
                EntityManager.SetComponentData(e, d);
                kind = "maintenance";
            }
            else if (o.HasWork && o.Work.m_MaxWorkAmount > 0)
            {
                WorkVehicleData d = o.Work;
                d.m_MaxWorkAmount = c;
                EntityManager.SetComponentData(e, d);
                kind = "work amount";
            }

            changes.Add($"{kind} {CapacityOf(o)}->{c}");
        }
    }
}
