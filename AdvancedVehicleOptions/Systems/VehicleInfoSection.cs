// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using Colossal.UI.Binding;
using Game.Prefabs;
using Game.UI.InGame;
using Unity.Entities;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// AVO section in the info panel of a selected vehicle (as in AVO for Cities: Skylines): shows whether AVO changes
    /// this vehicle type and opens the AVO window with it. For a trailer or train carriage it is the clicked part.
    /// </summary>
    public partial class VehicleInfoSection : InfoSectionBase
    {
        private VehicleValueSystem m_Values;

        protected override string group => nameof(VehicleInfoSection);

        private string m_Name;
        private float m_MaxSpeed;
        private bool m_Changed;
        private bool m_SpawnOff;

        protected override void OnCreate()
        {
            base.OnCreate();
            m_Values = World.GetOrCreateSystemManaged<VehicleValueSystem>();
            m_InfoUISystem.AddMiddleSection(this);
        }

        protected override void Reset()
        {
            m_Name = null;
            m_MaxSpeed = float.NaN;
            m_Changed = false;
            m_SpawnOff = false;
        }

        protected override void OnUpdate()
        {
            Entity prefab = selectedPrefab;
            visible = prefab != Entity.Null
                && EntityManager.HasComponent<Game.Vehicles.Vehicle>(selectedEntity)
                && EntityManager.HasComponent<VehicleData>(prefab);
        }

        protected override void OnProcess()
        {
            Entity prefab = selectedPrefab;
            if (!m_PrefabSystem.TryGetPrefab(prefab, out PrefabBase p))
            {
                visible = false;
                return;
            }

            m_Name = p.name;
            m_Changed = m_Values.HasChanges(prefab);
            m_SpawnOff = m_Values.IsSpawnOff(prefab);
            m_MaxSpeed = VehicleValueSystem.ReadNumber(m_Values.GetValues(m_Name, vanilla: false), nameof(Data.VehicleValueEntry.MaxSpeed));
        }

        public override void OnWriteProperties(IJsonWriter writer)
        {
            writer.PropertyName("prefab");
            writer.Write(m_Name ?? string.Empty);
            writer.PropertyName("maxSpeed");
            writer.Write(float.IsNaN(m_MaxSpeed) ? -1f : m_MaxSpeed);
            writer.PropertyName("changed");
            writer.Write(m_Changed);
            writer.PropertyName("spawnOff");
            writer.Write(m_SpawnOff);
        }
    }
}
