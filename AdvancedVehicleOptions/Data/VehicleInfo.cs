// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System.Collections.Generic;
using Unity.Entities;

namespace AdvancedVehicleOptions.Data
{
    /// <summary>
    /// Vehicle categories as in AVO for Cities: Skylines. The order is the order of the category list.
    /// Derived from the components of the vehicle prefab, never from its name.
    /// </summary>
    /// <summary>
    /// Vehicle categories in the order of AVO for Cities: Skylines (citizens, industries, city services, public
    /// transport, cargo next to passenger transport of the same kind). The order is the default order of the
    /// window; the names are stored in files, the numbers are not, so new categories can be inserted anywhere.
    /// </summary>
    public enum VehicleCategory
    {
        PrivateCar,
        Bicycle,
        Forestry,
        Farming,
        Mining,
        Oil,
        Fishing,
        Truck,
        OtherWork,
        Police,
        PrisonerTransport,
        FireRescue,
        Evacuation,
        Healthcare,
        Deathcare,
        Garbage,
        Maintenance,
        Post,
        Bus,
        Taxi,
        Subway,
        Tram,
        CargoTrain,
        PassengerTrain,
        CargoShip,
        PassengerShip,
        Ferry,
        CargoPlane,
        PassengerPlane,
        PassengerHelicopter,
        Rocket,
        Other,
    }

    /// <summary>Category names (CATEGORY_... in the language files).</summary>
    public static class CategoryText
    {
        public static string LocaleId(VehicleCategory category) => Localization.Id($"CATEGORY_{category}");

        public static string English(VehicleCategory category) => Localization.English($"CATEGORY_{category}");
    }

    /// <summary>Where a vehicle comes from.</summary>
    public enum VehicleOrigin
    {
        Game,
        Dlc,
        ParadoxMods,
        Local,
    }

    /// <summary>One entry of the vehicle list (catalogue), in the order the list shows it.</summary>
    public class VehicleInfo
    {
        public Entity Entity;

        /// <summary>Prefab name, the key in VehicleData.xml.</summary>
        public string Name;

        /// <summary>Name in the game's current language; the prefab name if the game has none.</summary>
        public string DisplayName;

        public bool HasLocalizedName;

        public VehicleCategory Category;

        /// <summary>Tractor, locomotive or front car this trailer / carriage is listed under (null for top-level vehicles).</summary>
        public string Parent;

        /// <summary>All vehicles that can pull this trailer or carriage (several tractors can share one trailer type).</summary>
        public List<string> PulledBy = new List<string>();

        public VehicleOrigin Origin;

        /// <summary>Number of the mod on Paradox Mods (null for all others).</summary>
        public string ModId;

        /// <summary>DLC or content pack name (null for the base game).</summary>
        public string Dlc;

        /// <summary>Icon path of the game's UI (empty if the vehicle has none).</summary>
        public string Icon;

        public bool IsTrailer => Parent != null;
    }
}
