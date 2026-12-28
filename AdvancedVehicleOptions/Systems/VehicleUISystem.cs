// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using AdvancedVehicleOptions.Data;
using Colossal.UI.Binding;
using Unity.Entities;
using Game;
using Game.UI;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// Bindings for the AVO window (UI module in /UI, group "avo"): open/close, category and vehicle list,
    /// values of the selected vehicle with their defaults, editing, reset and remove.
    /// </summary>
    public partial class VehicleUISystem : UISystemBase
    {
        public const string kGroup = "avo";

        private VehicleValueSystem m_Values;

        private ValueBinding<bool> m_WindowOpen;
        private ValueBinding<string> m_Selected;
        private ValueBinding<string> m_Message;
        private ValueBinding<bool> m_CityValues;
        private ValueBinding<bool> m_SyncParts;
        private ValueBinding<bool> m_Alphabetical;
        private ValueBinding<bool> m_SignScale;
        private ValueBinding<bool> m_NorthAmericanSigns;
        private Entity m_LoggedTheme;
        private bool m_ThemeNorthAmerican;
        private ValueBinding<int> m_ButtonLocation;
        private ValueBinding<bool> m_Small;
        private ValueBinding<bool> m_DockInfo;
        private ValueBinding<string> m_LocatePos;
        private ValueBinding<string> m_LocateState;
        private RawValueBinding m_Categories;
        private RawValueBinding m_Vehicles;
        private RawValueBinding m_Details;
        private RawValueBinding m_Warnings;
        private Game.UI.InGame.SelectedInfoUISystem m_InfoPanel;
        private int m_InfoVersion = -1;

        private List<VehicleInfo> m_Catalog = new List<VehicleInfo>();
        private int m_SeenVersion = -1;
        private int m_SeenLanguage;
        private (int moving, int parked, int hidden) m_Counts;
        private int m_RecountIn;

        public override GameMode gameMode => GameMode.Game;

        protected override void OnCreate()
        {
            base.OnCreate();
            m_Values = World.GetOrCreateSystemManaged<VehicleValueSystem>();
            m_InfoPanel = World.GetOrCreateSystemManaged<Game.UI.InGame.SelectedInfoUISystem>();

            AddBinding(m_WindowOpen = new ValueBinding<bool>(kGroup, "windowOpen", false));
            AddBinding(m_Selected = new ValueBinding<string>(kGroup, "selected", string.Empty));
            AddBinding(m_Message = new ValueBinding<string>(kGroup, "message", string.Empty));
            AddBinding(m_CityValues = new ValueBinding<bool>(kGroup, "cityValues", false));
            AddBinding(m_ButtonLocation = new ValueBinding<int>(kGroup, "buttonLocation", (int)(Mod.Settings?.ButtonLocation ?? Setting.ButtonPlace.TopLeft)));
            AddBinding(m_Alphabetical = new ValueBinding<bool>(kGroup, "categoriesAlphabetical", Mod.Settings?.CategoriesAlphabetical ?? false));
            // Also used by the info panel section and the small window, so it is updated while the window is closed.
            AddBinding(m_SignScale = new ValueBinding<bool>(kGroup, "speedsAsOnSigns", Mod.Settings?.SpeedsAsOnSigns ?? true));
            // mph as on the signs: the North American theme has mph signs with uneven steps, the European one km/h signs.
            AddBinding(m_NorthAmericanSigns = new ValueBinding<bool>(kGroup, "northAmericanSigns", false));
            AddBinding(m_SyncParts = new ValueBinding<bool>(kGroup, "syncParts", Mod.Settings?.SyncParts ?? true));
            AddBinding(new TriggerBinding<bool, string>(kGroup, "setSyncParts", (on, engine) =>
            {
                if (Mod.Settings != null)
                {
                    Mod.Settings.SyncParts = on;
                    Mod.Settings.ApplyAndSave();
                }

                m_SyncParts.Update(on);

                // Switched on: the trailers take the engine's values at once (as in AVO for Cities: Skylines).
                if (on && !string.IsNullOrEmpty(engine))
                {
                    m_Values.SyncParts(engine, SyncedParts(engine));
                }

                m_Details.Update();
            }));
            AddBinding(m_Categories = new RawValueBinding(kGroup, "categories", WriteCategories));
            AddBinding(m_Vehicles = new RawValueBinding(kGroup, "vehicles", WriteVehicles));
            AddBinding(m_Details = new RawValueBinding(kGroup, "details", WriteDetails));
            AddBinding(m_Warnings = new RawValueBinding(kGroup, "warnings", WriteWarnings));
            AddBinding(new TriggerBinding<string>(kGroup, "openWith", OpenWith));

            AddBinding(new TriggerBinding(kGroup, "toggleWindow", ToggleWindow));
            AddBinding(new TriggerBinding<string>(kGroup, "select", Select));
            AddBinding(new TriggerBinding<string, string, string>(kGroup, "setField", SetField));
            AddBinding(new TriggerBinding<string>(kGroup, "resetVehicle", ResetVehicle));
            AddBinding(new TriggerBinding<string>(kGroup, "locate", Locate));
            AddBinding(new TriggerBinding(kGroup, "removeShown", RemoveShown));
            // Small window (only vehicle, counts and pin); kept while the game runs.
            AddBinding(m_Small = new ValueBinding<bool>(kGroup, "windowSmall", false));
            AddBinding(new TriggerBinding<bool>(kGroup, "setWindowSmall", on => m_Small.Update(on)));
            // The small window moves next to the game's info panel after a pin jump (option).
            AddBinding(m_DockInfo = new ValueBinding<bool>(kGroup, "dockInfoPanel", Mod.Settings?.InfoPanelOnLocate ?? true));
            // "prefab position count" of the last pin jump, e.g. "Bus01 3 65"
            AddBinding(m_LocatePos = new ValueBinding<string>(kGroup, "locatePos", string.Empty));
            // "prefab state km/h" of the vehicle shown by the pin while it is selected, e.g. "Bus01 driving 130"
            AddBinding(m_LocateState = new ValueBinding<string>(kGroup, "locateState", string.Empty));
            // arg: "set channel #RRGGBB" (bindings take at most three arguments)
            AddBinding(new TriggerBinding<string, string, string>(kGroup, "editColors", (name, action, arg) =>
            {
                string[] a = (arg ?? string.Empty).Split(' ');
                int set = a.Length > 0 && int.TryParse(a[0], out int s0) ? s0 : 0;
                int channel = a.Length > 1 && int.TryParse(a[1], out int c0) ? c0 : 0;
                if (action == "preview")
                {
                    m_Values.PreviewColor(name, set, channel, a.Length > 2 ? a[2] : null);
                    return;
                }

                string error = m_Values.EditColors(name, action, set, channel, a.Length > 2 ? a[2] : null);
                m_Message.Update(error == null ? string.Empty : "!" + error);
                if (error != null) m_Details.Update();
            }));
            AddBinding(new TriggerBinding<string>(kGroup, "resetCategory", ResetCategory));
            AddBinding(new TriggerBinding<string, bool>(kGroup, "remove", Remove));
            AddBinding(new TriggerBinding<string, bool>(kGroup, "removeCategory", RemoveCategory));
            CreateKeyBindings();
            AddBinding(new TriggerBinding<string>(kGroup, "openModPage", OpenModPage));
            AddBinding(new TriggerBinding<bool>(kGroup, "useCityValues", on =>
            {
                string error = m_Values.UseCityValues(on);
                m_Message.Update(error != null ? "!" + error : on ? "CITY_ON" : "CITY_OFF::" + m_Values.KeptAs);
                ReadExports();
            }));
            AddBinding(new TriggerBinding(kGroup, "clearMessage", () => m_Message.Update(string.Empty)));
            AddBinding(new TriggerBinding(kGroup, "clearError", ClearError));
            AddBinding(new TriggerBinding(kGroup, "resetAll", () => m_Message.Update($"RESET_ALL:{m_Values.ResetAll()}:{m_Values.KeptAs}")));
            AddTransferBindings();
        }

        public void ToggleWindow()
        {
            bool open = !m_WindowOpen.value;
            if (open)
            {
                // Names follow the game language, which may have changed since the last time.
                m_SeenVersion = -1;
                m_Message.Update(string.Empty);
            }

            m_WindowOpen.Update(open);
        }

        /// <summary>Opens the window with this vehicle selected (info panel of a vehicle).</summary>
        public void OpenWith(string prefabName)
        {
            // From the info panel ("Show in AVO"): small or large window (option). Without a shown vehicle
            // (e.g. opened by Service Vehicle Selector evo) the large one: there is nothing to watch, only values.
            bool shown = ShowSelected(prefabName);
            m_Small.Update(shown && (Mod.Settings?.MinimizeOnShow ?? true));
            if (!m_WindowOpen.value)
            {
                ToggleWindow();
            }

            Select(prefabName);
        }

        /// <summary>
        /// "Show in AVO" from the info panel: the clicked vehicle becomes the shown vehicle (as after the pin):
        /// the game's info panel closes, the camera follows it and AVO shows its state and "x of n".
        /// False if no vehicle of this type is selected.
        /// </summary>
        private bool ShowSelected(string prefabName)
        {
            Entity v = m_InfoPanel.selectedEntity;
            if (v == Entity.Null || !EntityManager.HasComponent<Game.Vehicles.Vehicle>(v) || !EntityManager.HasComponent<Game.Prefabs.PrefabRef>(v))
            {
                return false;
            }

            List<Entity> vehicles = m_Values.FindInstances(prefabName);
            int index = vehicles.IndexOf(v);
            if (index < 0)
            {
                return false;
            }

            m_LastLocated[prefabName] = v;
            m_LastIndex[prefabName] = index;
            m_LocatePos.Update($"{prefabName} {index + 1} {vehicles.Count}");
            m_ShownVehicle = v;
            m_ShownPrefab = prefabName;
            m_StateAt = 0f;
            // Option "dock next to the vehicle info": the info panel stays open and AVO moves next to it.
            // Off: the info panel closes, the camera follows the vehicle.
            bool dock = Mod.Settings?.InfoPanelOnLocate ?? true;
            m_DockInfo.Update(dock);
            // Already following this vehicle: leave the camera alone. Each stop and start converts the zoom between
            // the game's two cameras, and that is not exact: the camera came closer with every click.
            var orbit = World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>()?.orbitCameraController;
            bool following = orbit != null && orbit.followedEntity == v;
            if (!following)
            {
                StopFollowing();
            }

            if (!dock)
            {
                m_InfoPanel.SetSelection(Entity.Null);
            }

            m_FocusVehicle = following ? Entity.Null : v;
            m_FocusFrames = 2;
            m_FocusZoom = following; // following: no focus now, the next pin jump zooms as usual
            m_FocusRetried = false;
            m_CheckVehicle = following ? Entity.Null : v;
            m_CheckAt = UnityEngine.Time.realtimeSinceStartup + 1f;
            Mod.log.Info($"Show in AVO: {prefabName} {index + 1} of {vehicles.Count} ({v}), info panel {(dock ? "kept, window docks" : "closed")}, camera {(following ? "already follows" : "follows")}");
            return true;
        }

        protected override void OnUpdate()
        {
            FocusLocated();
            CheckLocatedCamera();
            UpdateLocatedState();
            UpdateKeys();

            // Values changed (window, settings, reset): the info panel of a selected vehicle shows them at once.
            if (m_Values.AppliedVersion != m_InfoVersion)
            {
                m_InfoVersion = m_Values.AppliedVersion;
                m_InfoPanel.RequestUpdate();
            }

            // The button can move while the window is closed.
            m_ButtonLocation.Update((int)(Mod.Settings?.ButtonLocation ?? Setting.ButtonPlace.TopLeft));
            m_SignScale.Update(Mod.Settings?.SpeedsAsOnSigns ?? true);
            m_NorthAmericanSigns.Update(NorthAmericanTheme());
            if (!m_WindowOpen.value)
            {
                return;
            }

            m_CityValues.Update(m_Values.UsesCityValues);
            m_AutoBackup.Update(VehicleValueSystem.AutoBackup);
            m_Alphabetical.Update(Mod.Settings?.CategoriesAlphabetical ?? false);
            if (m_Values.AppliedVersion != m_SeenVersion || Localization.LanguageVersion != m_SeenLanguage)
            {
                m_SeenVersion = m_Values.AppliedVersion;
                m_SeenLanguage = Localization.LanguageVersion;
                m_Catalog = m_Values.GetCatalog();
                m_Categories.Update();
                m_Vehicles.Update();
                m_Warnings.Update();
                Recount();
            }

            // Removed vehicles disappear at the end of the frame; count again afterwards.
            if (m_RecountIn > 0 && --m_RecountIn == 0)
            {
                Recount();
            }
        }

        /// <summary>An error is about what the player just did: it goes when they turn to another vehicle, category or page.</summary>
        private void ClearError()
        {
            if (m_Message.value.StartsWith("!", StringComparison.Ordinal)) m_Message.Update(string.Empty);
        }

        private void Select(string name)
        {
            if (m_Selected.value != (name ?? string.Empty)) ClearError();
            m_Selected.Update(name ?? string.Empty);
            Recount();
        }

        private void Recount()
        {
            m_Counts = string.IsNullOrEmpty(m_Selected.value) ? (0, 0, 0) : m_Values.CountInstances(m_Selected.value);
            m_Details.Update();
        }

        /// <summary>
        /// Theme of the city (Europe or North America): decides which speed signs the game puts up. Its name is written to
        /// the log once per theme, so a theme from a mod with another name can be checked.
        /// </summary>
        private bool NorthAmericanTheme()
        {
            Entity theme = World.GetOrCreateSystemManaged<Game.City.CityConfigurationSystem>().defaultTheme;
            if (theme == Entity.Null) return false;
            if (theme == m_LoggedTheme) return m_ThemeNorthAmerican;
            string name = World.GetOrCreateSystemManaged<Game.Prefabs.PrefabSystem>().GetPrefabName(theme) ?? string.Empty;
            m_ThemeNorthAmerican = name.StartsWith("NA", StringComparison.Ordinal) || name.IndexOf("North America", StringComparison.OrdinalIgnoreCase) >= 0;
            m_LoggedTheme = theme;
            Mod.log.Info($"Theme of the city: {name} - speeds in mph follow the {(m_ThemeNorthAmerican ? "North American mph signs" : "km/h signs, converted to mph")}");
            return m_ThemeNorthAmerican;
        }

        /// <summary>
        /// A maximum speed more than 1.5 times the game's: perhaps a number from before AVO showed speeds as on the signs
        /// (typed 180 for a truck that drives 180 in the game, now 360). Only a note, the value is set.
        /// </summary>
        private bool SpeedVeryHigh(string name, string field)
        {
            if (field != nameof(VehicleValueEntry.MaxSpeed)) return false;
            VehicleValueEntry current = m_Values.GetValues(name, vanilla: false);
            VehicleValueEntry vanilla = m_Values.GetValues(name, vanilla: true);
            if (current == null || vanilla == null) return false;
            float now = VehicleValueSystem.ReadNumber(current, field);
            float game = VehicleValueSystem.ReadNumber(vanilla, field);
            return !float.IsNaN(now) && !float.IsNaN(game) && game > 0f && now > game * 1.5f;
        }

        private void SetField(string name, string field, string value)
        {
            bool sync = Mod.Settings?.SyncParts ?? true;
            string error = m_Values.SetField(name, sync && VehicleValueSystem.IsSyncField(field) ? SyncedParts(name) : null, field, value);
            m_Message.Update(error != null ? "!" + error : SpeedVeryHigh(name, field) ? "SPEED_HIGH" : string.Empty);
            if (error != null)
            {
                Mod.log.Info($"Window: {name}.{field} = '{value}' not set: {error}");
                m_Details.Update();
            }
        }

        /// <summary>
        /// Shown as switched off: the vehicle itself, or a trailer/carriage whose every tractor or locomotive is
        /// switched off (it cannot appear any more, although its own setting is unchanged).
        /// </summary>
        private bool IsOff(VehicleInfo info)
        {
            if (m_Values.IsSpawnOff(info.Entity)) return true;
            if (!info.IsTrailer) return false;
            var heads = info.PulledBy.Count > 0 ? info.PulledBy : new List<string> { info.Parent };
            foreach (string head in heads)
            {
                VehicleInfo h = m_Catalog.Find(v => v.Name == head);
                if (h == null || !m_Values.IsSpawnOff(h.Entity)) return false;
            }

            return true;
        }

        /// <summary>
        /// As in AVO for Cities: Skylines: an engine with trailers of a passenger or cargo train, tram, metro or bus
        /// passes its driving and suspension values on to them. Truck trailers are set on their own
        /// (several tractors pull the same trailers).
        /// </summary>
        private bool SyncApplies(VehicleInfo engine)
        {
            if (engine == null || engine.IsTrailer) return false;
            switch (engine.Category)
            {
                case VehicleCategory.PassengerTrain:
                case VehicleCategory.CargoTrain:
                case VehicleCategory.Tram:
                case VehicleCategory.Subway:
                case VehicleCategory.Bus:
                    return m_Catalog.Exists(v => v.Parent == engine.Name);
                default:
                    return false;
            }
        }

        /// <summary>Trailers/carriages that follow this engine (empty if synchronization does not apply).</summary>
        private List<string> SyncedParts(string name)
        {
            VehicleInfo engine = m_Catalog.Find(v => v.Name == name);
            var list = new List<string>();
            if (!SyncApplies(engine)) return list;
            foreach (VehicleInfo v in m_Catalog)
            {
                if (v.Parent == name) list.Add(v.Name);
            }

            return list;
        }

        /// <summary>
        /// As in AVO 1.11.0: a trailer follows its engine when synchronization applies and all its driving and
        /// suspension values equal the engine's. Its values are then locked (a change would be overwritten by the engine).
        /// </summary>
        private bool FollowsEngine(VehicleInfo trailer)
        {
            VehicleInfo engine = trailer.IsTrailer ? m_Catalog.Find(v => v.Name == trailer.Parent) : null;
            if (!SyncApplies(engine)) return false;
            foreach (var (key, _) in VehicleValueSystem.NumberFields)
            {
                if (!VehicleValueSystem.IsSyncField(key)) continue;
                float t = m_Values.ShownValue(trailer.Name, key);
                float e = m_Values.ShownValue(engine.Name, key);
                if (!float.IsNaN(t) && !float.IsNaN(e) && Math.Abs(t - e) > 0.005f) return false;
            }

            return true;
        }

        /// <summary>Synchronized fields of a trailer that differ from its engine (only values changed on one of them count).</summary>
        private List<string> DiffersFromEngine(VehicleInfo trailer)
        {
            var groups = new List<string>();
            VehicleInfo engine = trailer.IsTrailer ? m_Catalog.Find(v => v.Name == trailer.Parent) : null;
            if (!SyncApplies(engine)) return groups;
            VehicleValueEntry tFile = m_Values.GetEntry(trailer.Name);
            VehicleValueEntry eFile = m_Values.GetEntry(engine.Name);
            foreach (var (key, group) in VehicleValueSystem.NumberFields)
            {
                if (!VehicleValueSystem.IsSyncField(key)) continue;
                float t = m_Values.ShownValue(trailer.Name, key);
                float e = m_Values.ShownValue(engine.Name, key);
                if (float.IsNaN(t) || float.IsNaN(e)) continue;
                bool changed = !float.IsNaN(VehicleValueSystem.ReadNumber(tFile, key)) || !float.IsNaN(VehicleValueSystem.ReadNumber(eFile, key));
                if (changed && Math.Abs(t - e) > 0.005f && !groups.Contains(key)) groups.Add(key);
            }

            return groups;
        }

        /// <summary>
        /// Default values. With synchronization on, an engine takes its trailers along, and a trailer of a synchronized
        /// engine goes back to the engine's values (it follows the engine, not the game's values).
        /// </summary>
        /// <summary>Last vehicle shown per prefab, so the next click goes to the next one (as the pin in AVO for CS1).</summary>
        /// <summary>Camera distance in metres when the pin jumps to a vehicle.</summary>
        private const float LocateZoom = 35f;

        private readonly Dictionary<string, int> m_LastIndex = new Dictionary<string, int>();

        private readonly Dictionary<string, Entity> m_LastLocated = new Dictionary<string, Entity>();

        /// <summary>Selects the next vehicle of this prefab in the city and the camera follows it.</summary>
        private void Locate(string name)
        {
            List<Entity> vehicles = m_Values.FindInstances(name);
            if (vehicles.Count == 0)
            {
                m_Message.Update("!" + Localization.Get("ERROR_NONE_VISIBLE"));
                return;
            }

            int next = 0;
            if (m_LastLocated.TryGetValue(name, out Entity last))
            {
                int at = vehicles.IndexOf(last);
                // The last one is gone (removed): carry on at its place in the list.
                next = at >= 0 ? (at + 1) % vehicles.Count
                    : m_LastIndex.TryGetValue(name, out int index) ? index % vehicles.Count : 0;
            }

            Entity vehicle = vehicles[next];
            // Following one vehicle and switching straight to the next failed every second time: the game went back
            // to its normal camera. So: leave the follow camera and select now, follow from the next frame on.
            StopFollowing();

            if (Mod.Settings?.MinimizeOnLocate ?? true)
            {
                m_Small.Update(true);
            }

            // Option: with the game's info panel (the small window docks next to it) or only the camera.
            m_InfoPanel.SetSelection(Mod.Settings?.InfoPanelOnLocate ?? true ? vehicle : Entity.Null);
            m_DockInfo.Update(Mod.Settings?.InfoPanelOnLocate ?? true);
            m_ShownVehicle = vehicle;
            m_ShownPrefab = name;
            m_StateAt = 0f;
            m_FocusVehicle = vehicle;
            m_FocusFrames = 2;
            m_FocusRetried = false;
            m_LastLocated[name] = vehicle;
            m_LastIndex[name] = next;
            m_LocatePos.Update($"{name} {next + 1} {vehicles.Count}");
            m_Message.Update(string.Empty);
            Mod.log.Info($"Window: show {name} in the city, {next + 1} of {vehicles.Count} ({vehicle})");
            m_CheckVehicle = vehicle;
            m_CheckAt = UnityEngine.Time.realtimeSinceStartup + 1f;
        }

        private Entity m_CheckVehicle;
        private float m_CheckAt;
        private Entity m_FocusVehicle;
        private int m_FocusFrames;
        private bool m_FocusRetried;
        private bool m_FocusZoom = true;

        private Entity m_ShownVehicle;
        private string m_ShownPrefab;
        private float m_StateAt;

        /// <summary>Live state of the vehicle the pin showed (as long as it stays selected), four times a second.</summary>
        private void UpdateLocatedState()
        {
            if (m_ShownVehicle == Entity.Null || UnityEngine.Time.realtimeSinceStartup < m_StateAt)
            {
                return;
            }

            m_StateAt = UnityEngine.Time.realtimeSinceStartup + 0.25f;
            Entity v = m_ShownVehicle;
            var cameras = World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>();
            bool followed = cameras?.orbitCameraController != null && cameras.orbitCameraController.followedEntity == v;
            bool selected = m_InfoPanel.selectedEntity == v;

            // Gone: removed, despawned or hidden (e.g. a train at an outside connection). "x of n" no longer fits.
            if (!EntityManager.Exists(v) || EntityManager.HasComponent<Game.Common.Deleted>(v) || EntityManager.HasComponent<Game.Objects.Unspawned>(v))
            {
                if (followed)
                {
                    m_InfoPanel.Focus(Entity.Null);
                }

                ForgetShown();
                Mod.log.Info($"Pin: {v} is gone or hidden - no vehicle shown");
                return;
            }

            // The player clicked another object: the pin is done. The camera stops following the shown vehicle
            // (its marker goes away) and the small window closes, so the info panel of the new object is free.
            // "Show in AVO" in the info panel opens AVO again.
            if (m_InfoPanel.selectedEntity != Entity.Null && !selected)
            {
                if (followed)
                {
                    m_InfoPanel.Focus(Entity.Null);
                }

                bool closed = m_Small.value && m_WindowOpen.value;
                if (closed)
                {
                    ToggleWindow();
                }

                ForgetShown();
                Mod.log.Info($"Pin: another object selected - camera no longer follows {v}{(closed ? ", small window closed" : string.Empty)}");
                return;
            }

            // Neither selected nor followed any more (the player moved the camera away).
            if (!selected && !followed && m_FocusVehicle == Entity.Null)
            {
                m_ShownVehicle = Entity.Null;
                m_LocateState.Update(string.Empty);
                return;
            }

            string state;
            float limit = 0f;
            if (EntityManager.HasComponent<Game.Vehicles.ParkedCar>(v) || EntityManager.HasComponent<Game.Vehicles.ParkedTrain>(v))
            {
                state = "parked 0";
            }
            else if (EntityManager.HasComponent<Game.Objects.Moving>(v))
            {
                float kmh = Unity.Mathematics.math.length(EntityManager.GetComponentData<Game.Objects.Moving>(v).m_Velocity) * 3.6f;
                state = kmh < 1f ? "stopped 0" : $"driving {kmh:0}";
                limit = LaneSpeedLimit(v, out Entity lane, out float roadLimit) * 3.6f;
                if (limit > 0f && kmh > limit * 1.05f + 2f) LogTooFast(v, lane, kmh, limit, roadLimit * 3.6f);
            }
            else
            {
                state = "stopped 0";
            }

            string status = state.StartsWith("parked") ? "-" : VehicleStatus(v);
            m_LocateState.Update($"{m_ShownPrefab} {state} {status} {limit:0}");
        }

        /// <summary>
        /// Speed limit of the lane the vehicle drives on, in m/s, as the game uses it (0 = none, e.g. in the air or on a parking lane).
        /// Cars: the lane's limit (traffic signs and mods like Road Builder included), doubled on an emergency drive as in
        /// VehicleUtils.GetSpeedLimitFactor. Trains, trams and subways: the track's limit. roadLimit = the lane's default limit (without signs).
        /// </summary>
        private float LaneSpeedLimit(Entity v, out Entity lane, out float roadLimit)
        {
            lane = Entity.Null;
            roadLimit = 0f;
            if (EntityManager.HasComponent<Game.Vehicles.CarCurrentLane>(v))
            {
                lane = EntityManager.GetComponentData<Game.Vehicles.CarCurrentLane>(v).m_Lane;
                if (!EntityManager.HasComponent<Game.Net.CarLane>(lane)) return 0f;
                Game.Net.CarLane carLane = EntityManager.GetComponentData<Game.Net.CarLane>(lane);
                roadLimit = carLane.m_DefaultSpeedLimit;
                float factor = EntityManager.HasComponent<Game.Vehicles.Car>(v)
                    ? Game.Vehicles.VehicleUtils.GetSpeedLimitFactor(EntityManager.GetComponentData<Game.Vehicles.Car>(v))
                    : 1f;
                return carLane.m_SpeedLimit * factor;
            }

            if (EntityManager.HasComponent<Game.Vehicles.TrainCurrentLane>(v))
            {
                lane = EntityManager.GetComponentData<Game.Vehicles.TrainCurrentLane>(v).m_Front.m_Lane;
                if (!EntityManager.HasComponent<Game.Net.TrackLane>(lane)) return 0f;
                roadLimit = EntityManager.GetComponentData<Game.Net.TrackLane>(lane).m_SpeedLimit;
                return roadLimit;
            }

            if (EntityManager.HasComponent<Game.Vehicles.WatercraftCurrentLane>(v))
            {
                lane = EntityManager.GetComponentData<Game.Vehicles.WatercraftCurrentLane>(v).m_Lane;
                if (!EntityManager.HasComponent<Game.Net.CarLane>(lane)) return 0f;
                Game.Net.CarLane waterLane = EntityManager.GetComponentData<Game.Net.CarLane>(lane);
                roadLimit = waterLane.m_DefaultSpeedLimit;
                return waterLane.m_SpeedLimit;
            }

            return 0f;
        }

        /// <summary>Lanes already logged for the shown vehicle, so a fast car on one lane gives one log line, not four a second.</summary>
        private readonly HashSet<Entity> m_TooFastLogged = new HashSet<Entity>();
        private Entity m_TooFastVehicle;

        /// <summary>Log line when the shown vehicle is clearly faster than its lane allows (for reports like "faster than the road").</summary>
        private void LogTooFast(Entity v, Entity lane, float kmh, float limit, float roadLimit)
        {
            if (m_TooFastVehicle != v)
            {
                m_TooFastVehicle = v;
                m_TooFastLogged.Clear();
            }

            if (!m_TooFastLogged.Add(lane)) return;
            string road = "?";
            if (EntityManager.HasComponent<Game.Common.Owner>(lane))
            {
                Entity owner = EntityManager.GetComponentData<Game.Common.Owner>(lane).m_Owner;
                if (EntityManager.HasComponent<Game.Prefabs.PrefabRef>(owner))
                {
                    Entity prefab = EntityManager.GetComponentData<Game.Prefabs.PrefabRef>(owner).m_Prefab;
                    road = World.GetExistingSystemManaged<Game.Prefabs.PrefabSystem>().GetPrefabName(prefab);
                }
            }

            bool emergency = EntityManager.HasComponent<Game.Vehicles.Car>(v)
                && (EntityManager.GetComponentData<Game.Vehicles.Car>(v).m_Flags & Game.Vehicles.CarFlags.Emergency) != 0;
            Mod.log.Info($"Faster than the lane: {m_ShownPrefab} {v} drives {kmh:0} km/h, lane {lane} allows {limit:0} km/h"
                + $" (default of the lane {roadLimit:0} km/h{(emergency ? ", emergency drive: limit doubled" : string.Empty)}), on {road}");
        }

        /// <summary>Removes the vehicle the pin showed; the next pin click goes on from its place in the list.</summary>
        private void RemoveShown()
        {
            Entity v = m_ShownVehicle;
            if (v == Entity.Null || !m_Values.RemoveVehicle(v))
            {
                m_Message.Update("!" + Localization.Get("ERROR_NONE_SHOWN"));
                return;
            }

            StopFollowing();
            m_InfoPanel.SetSelection(Entity.Null);
            m_ShownVehicle = Entity.Null;
            m_LocateState.Update(string.Empty);
            m_LocatePos.Update(string.Empty);
            m_Message.Update(string.Empty);
        }

        /// <summary>Traffic from or to an outside connection: no line or service of the city (regional trains, buses, planes, through traffic).</summary>
        private bool FromOutside(Entity v)
        {
            if (EntityManager.HasComponent<Game.Vehicles.PublicTransport>(v)
                && (EntityManager.GetComponentData<Game.Vehicles.PublicTransport>(v).m_State & Game.Vehicles.PublicTransportFlags.DummyTraffic) != 0) return true;
            if (EntityManager.HasComponent<Game.Vehicles.CargoTransport>(v)
                && (EntityManager.GetComponentData<Game.Vehicles.CargoTransport>(v).m_State & Game.Vehicles.CargoTransportFlags.DummyTraffic) != 0) return true;
            if (EntityManager.HasComponent<Game.Vehicles.DeliveryTruck>(v)
                && (EntityManager.GetComponentData<Game.Vehicles.DeliveryTruck>(v).m_State & Game.Vehicles.DeliveryTruckFlags.DummyTraffic) != 0) return true;
            if (EntityManager.HasComponent<Game.Vehicles.PersonalCar>(v)
                && (EntityManager.GetComponentData<Game.Vehicles.PersonalCar>(v).m_State & Game.Vehicles.PersonalCarFlags.DummyTraffic) != 0) return true;
            if (EntityManager.HasComponent<Game.Vehicles.Taxi>(v)
                && (EntityManager.GetComponentData<Game.Vehicles.Taxi>(v).m_State & Game.Vehicles.TaxiFlags.FromOutside) != 0) return true;

            // Owned by an outside connection (e.g. trains and planes that only pass the city).
            if (EntityManager.HasComponent<Game.Common.Owner>(v))
            {
                Entity owner = EntityManager.GetComponentData<Game.Common.Owner>(v).m_Owner;
                if (owner != Entity.Null && EntityManager.Exists(owner) && EntityManager.HasComponent<Game.Objects.OutsideConnection>(owner)) return true;
            }

            return false;
        }

        private void ForgetShown()
        {
            m_ShownVehicle = Entity.Null;
            m_LocatePos.Update(string.Empty);
            m_LocateState.Update(string.Empty);
        }

        /// <summary>What the vehicle is doing, from the game's state flags (key for the window, "-" = nothing special).</summary>
        private string VehicleStatus(Entity v)
        {
            T Get<T>() where T : unmanaged, IComponentData => EntityManager.GetComponentData<T>(v);
            bool Has<T>() where T : unmanaged, IComponentData => EntityManager.HasComponent<T>(v);

            if (Has<Game.Vehicles.Car>() && (Get<Game.Vehicles.Car>().m_Flags & Game.Vehicles.CarFlags.Emergency) != 0) return "EMERGENCY";
            if (Has<Game.Vehicles.Aircraft>() && (Get<Game.Vehicles.Aircraft>().m_Flags & Game.Vehicles.AircraftFlags.Emergency) != 0) return "EMERGENCY";

            if (Has<Game.Events.InvolvedInAccident>()) return "IN_ACCIDENT";
            if (FromOutside(v)) return "OUTSIDE";

            if (Has<Game.Vehicles.PublicTransport>())
            {
                var f = Get<Game.Vehicles.PublicTransport>().m_State;
                if ((f & Game.Vehicles.PublicTransportFlags.Boarding) != 0) return "BOARDING";
                if ((f & Game.Vehicles.PublicTransportFlags.Evacuating) != 0) return "EVACUATING";
                if ((f & Game.Vehicles.PublicTransportFlags.Refueling) != 0) return "REFUELING";
                if ((f & Game.Vehicles.PublicTransportFlags.Returning) != 0) return "RETURNING";
                if ((f & Game.Vehicles.PublicTransportFlags.Disabled) != 0) return "OUT_OF_SERVICE";
                // As the game's info panel: otherwise it is on its line ("en route").
                return "ON_ROUTE";
            }

            if (Has<Game.Vehicles.CargoTransport>())
            {
                var f = Get<Game.Vehicles.CargoTransport>().m_State;
                if ((f & Game.Vehicles.CargoTransportFlags.Boarding) != 0) return "LOADING";
                if ((f & Game.Vehicles.CargoTransportFlags.Refueling) != 0) return "REFUELING";
                if ((f & Game.Vehicles.CargoTransportFlags.Returning) != 0) return "RETURNING";
                return "ON_ROUTE";
            }

            if (Has<Game.Vehicles.Taxi>())
            {
                var f = Get<Game.Vehicles.Taxi>().m_State;
                if ((f & Game.Vehicles.TaxiFlags.Boarding) != 0) return "BOARDING";
                if ((f & Game.Vehicles.TaxiFlags.Disembarking) != 0) return "DISEMBARKING";
                if ((f & Game.Vehicles.TaxiFlags.Transporting) != 0) return "PASSENGERS";
                if ((f & Game.Vehicles.TaxiFlags.Dispatched) != 0) return "DISPATCHED";
                if ((f & Game.Vehicles.TaxiFlags.Returning) != 0) return "RETURNING";
            }

            if (Has<Game.Vehicles.Ambulance>())
            {
                var f = Get<Game.Vehicles.Ambulance>().m_State;
                if ((f & Game.Vehicles.AmbulanceFlags.Transporting) != 0) return "PATIENT";
                if ((f & Game.Vehicles.AmbulanceFlags.AtTarget) != 0) return "AT_TARGET";
                if ((f & Game.Vehicles.AmbulanceFlags.Dispatched) != 0) return "DISPATCHED";
                if ((f & Game.Vehicles.AmbulanceFlags.Returning) != 0) return "RETURNING";
            }

            if (Has<Game.Vehicles.FireEngine>())
            {
                var f = Get<Game.Vehicles.FireEngine>().m_State;
                if ((f & Game.Vehicles.FireEngineFlags.Extinguishing) != 0) return "EXTINGUISHING";
                if ((f & Game.Vehicles.FireEngineFlags.Rescueing) != 0) return "RESCUING";
                if ((f & Game.Vehicles.FireEngineFlags.Returning) != 0) return "RETURNING";
            }

            if (Has<Game.Vehicles.PoliceCar>())
            {
                var f = Get<Game.Vehicles.PoliceCar>().m_State;
                if ((f & Game.Vehicles.PoliceCarFlags.AccidentTarget) != 0) return "ACCIDENT";
                if ((f & Game.Vehicles.PoliceCarFlags.AtTarget) != 0) return "AT_TARGET";
                if ((f & (Game.Vehicles.PoliceCarFlags.Returning | Game.Vehicles.PoliceCarFlags.ShiftEnded)) != 0) return "RETURNING";
                return "PATROL";
            }

            if (Has<Game.Vehicles.Hearse>())
            {
                var f = Get<Game.Vehicles.Hearse>().m_State;
                if ((f & Game.Vehicles.HearseFlags.Transporting) != 0) return "TRANSPORTING";
                if ((f & Game.Vehicles.HearseFlags.AtTarget) != 0) return "AT_TARGET";
                if ((f & Game.Vehicles.HearseFlags.Dispatched) != 0) return "DISPATCHED";
                if ((f & Game.Vehicles.HearseFlags.Returning) != 0) return "RETURNING";
            }

            if (Has<Game.Vehicles.GarbageTruck>())
            {
                var f = Get<Game.Vehicles.GarbageTruck>().m_State;
                if ((f & Game.Vehicles.GarbageTruckFlags.Unloading) != 0) return "UNLOADING";
                if ((f & Game.Vehicles.GarbageTruckFlags.Returning) != 0) return "RETURNING";
                return "COLLECTING";
            }

            if (Has<Game.Vehicles.PostVan>())
            {
                var f = Get<Game.Vehicles.PostVan>().m_State;
                if ((f & Game.Vehicles.PostVanFlags.Returning) != 0) return "RETURNING";
                if ((f & Game.Vehicles.PostVanFlags.Delivering) != 0) return "DELIVERING";
                if ((f & Game.Vehicles.PostVanFlags.Collecting) != 0) return "COLLECTING";
            }

            if (Has<Game.Vehicles.MaintenanceVehicle>())
            {
                var f = Get<Game.Vehicles.MaintenanceVehicle>().m_State;
                if ((f & Game.Vehicles.MaintenanceVehicleFlags.ClearingDebris) != 0) return "CLEARING";
                if ((f & Game.Vehicles.MaintenanceVehicleFlags.Working) != 0) return "WORKING";
                if ((f & Game.Vehicles.MaintenanceVehicleFlags.Returning) != 0) return "RETURNING";
            }

            if (Has<Game.Vehicles.DeliveryTruck>())
            {
                var f = Get<Game.Vehicles.DeliveryTruck>().m_State;
                if ((f & Game.Vehicles.DeliveryTruckFlags.Returning) != 0) return "RETURNING";
                if ((f & Game.Vehicles.DeliveryTruckFlags.Buying) != 0) return "BUYING";
                if ((f & Game.Vehicles.DeliveryTruckFlags.Delivering) != 0) return "DELIVERING";
                if ((f & Game.Vehicles.DeliveryTruckFlags.Loaded) != 0) return "LOADED";
            }

            if (Has<Game.Vehicles.PersonalCar>())
            {
                var f = Get<Game.Vehicles.PersonalCar>().m_State;
                if ((f & Game.Vehicles.PersonalCarFlags.Boarding) != 0) return "BOARDING";
                if ((f & Game.Vehicles.PersonalCarFlags.Disembarking) != 0) return "DISEMBARKING";
            }

            if (Has<Game.Vehicles.Car>() && (Get<Game.Vehicles.Car>().m_Flags & Game.Vehicles.CarFlags.Queueing) != 0) return "QUEUEING";
            return "-";
        }

        /// <summary>
        /// Ends the game's follow camera, but only while it is the active camera. The game's StopFollowing always moves
        /// the normal camera to the follow camera's last point: unused, that is an old or empty place, and the camera
        /// jumped there (e.g. "Show in AVO" on the first vehicle of a session).
        /// </summary>
        private void StopFollowing()
        {
            var cameras = World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>();
            if (cameras?.orbitCameraController != null && ReferenceEquals(cameras.activeCameraController, cameras.orbitCameraController))
            {
                m_InfoPanel.Focus(Entity.Null);
            }
        }

        /// <summary>Follows the vehicle of the last pin jump a few frames after it was selected.</summary>
        private void FocusLocated()
        {
            if (m_FocusVehicle == Entity.Null || --m_FocusFrames > 0)
            {
                return;
            }

            Entity vehicle = m_FocusVehicle;
            m_FocusVehicle = Entity.Null;
            if (!EntityManager.Exists(vehicle))
            {
                return;
            }

            m_InfoPanel.Focus(vehicle);

            // The game's follow camera keeps the distance of the camera before; go close enough to see the vehicle.
            var cameras = World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>();
            Game.OrbitCameraController orbit = cameras?.orbitCameraController;
            if (orbit != null && m_FocusZoom)
            {
                orbit.zoom = LocateZoom;
            }

            m_FocusZoom = true;
        }

        /// <summary>One second after a pin jump: if the camera did not stay on the vehicle, try once more.</summary>
        private void CheckLocatedCamera()
        {
            if (m_CheckVehicle == Entity.Null || UnityEngine.Time.realtimeSinceStartup < m_CheckAt)
            {
                return;
            }

            Entity v = m_CheckVehicle;
            m_CheckVehicle = Entity.Null;
            var orbit = World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>()?.orbitCameraController;
            if (orbit != null && orbit.followedEntity != v && !m_FocusRetried && EntityManager.Exists(v))
            {
                m_FocusRetried = true;
                StopFollowing();
                m_FocusVehicle = v;
                m_FocusFrames = 2;
            }
        }

        private void ResetVehicle(string name)
        {
            bool sync = Mod.Settings?.SyncParts ?? true;
            VehicleInfo info = m_Catalog.Find(v => v.Name == name);

            // Locked trailer (follows its engine): its own values cannot be set, so the whole train goes back to default.
            if (sync && info != null && FollowsEngine(info))
            {
                Report(m_Values.ResetVehicle(info.Parent, SyncedParts(info.Parent)), "RESET_DONE");
                return;
            }

            int count = m_Values.ResetVehicle(name, sync ? SyncedParts(name) : null);
            if (sync && info != null && info.IsTrailer && SyncApplies(m_Catalog.Find(v => v.Name == info.Parent)))
            {
                m_Values.SyncParts(info.Parent, new List<string> { name });
            }

            Report(count, "RESET_DONE");
        }

        private void ResetCategory(string category)
        {
            if (Enum.TryParse(category, out VehicleCategory c))
            {
                Report(m_Values.ResetCategory(c), "RESET_DONE");
            }
        }

        private void Remove(string name, bool parked)
        {
            Report(m_Values.RemoveInstances(name, parked), "REMOVED");
            m_RecountIn = 3;
        }

        private void RemoveCategory(string category, bool parked)
        {
            if (Enum.TryParse(category, out VehicleCategory c))
            {
                Report(m_Values.RemoveInstances(c, parked), "REMOVED");
                m_RecountIn = 3;
            }
        }

        /// <summary>Message key and number for the status line, e.g. "REMOVED:113".</summary>
        private void Report(int count, string key) => m_Message.Update($"{key}:{count}");

        // ------------------------------------------------------------------ JSON

        private void WriteCategories(IJsonWriter writer)
        {
            var counts = new SortedDictionary<VehicleCategory, int>();
            foreach (VehicleInfo info in m_Catalog)
            {
                counts.TryGetValue(info.Category, out int n);
                counts[info.Category] = n + 1;
            }

            writer.ArrayBegin((uint)counts.Count);
            foreach (var kv in counts)
            {
                writer.TypeBegin("avo.Category");
                writer.PropertyName("id");
                writer.Write(kv.Key.ToString());
                writer.PropertyName("localeId");
                writer.Write(CategoryText.LocaleId(kv.Key));
                writer.PropertyName("english");
                writer.Write(CategoryText.English(kv.Key));
                writer.PropertyName("count");
                writer.Write(kv.Value);
                writer.TypeEnd();
            }

            writer.ArrayEnd();
        }

        /// <summary>Page of the vehicle's mod: in the game, as the info panel's own Paradox Mods button does, otherwise in the browser.</summary>
        private void OpenModPage(string vehicle)
        {
            string id = m_Catalog.Find(v => v.Name == vehicle)?.ModId;
            if (string.IsNullOrEmpty(id)) return;
            try
            {
                var platform = Colossal.PSI.Common.PlatformManager.instance?.GetPSI<Colossal.PSI.PdxSdk.PdxSdkPlatform>("PdxSdk");
                bool inGame = platform != null && platform.isModsUIAvailable;
                Mod.log.Info($"Mod page {id} of {vehicle} ({(inGame ? "in the game" : "browser")})");
                if (inGame) platform.ShowModDetail(id);
                else UnityEngine.Application.OpenURL($"https://mods.paradoxplaza.com/mods/{id}/Windows");
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, $"Mod page {id} could not be opened");
            }
        }

        private void WriteVehicles(IJsonWriter writer)
        {
            writer.ArrayBegin((uint)m_Catalog.Count);
            foreach (VehicleInfo info in m_Catalog)
            {
                writer.TypeBegin("avo.Vehicle");
                writer.PropertyName("name");
                writer.Write(info.Name);
                writer.PropertyName("displayName");
                writer.Write(info.DisplayName);
                writer.PropertyName("category");
                writer.Write(info.Category.ToString());
                writer.PropertyName("trailer");
                writer.Write(info.IsTrailer);
                writer.PropertyName("dlc");
                writer.Write(info.Dlc ?? string.Empty);
                writer.PropertyName("origin");
                writer.Write(info.Origin.ToString());
                writer.PropertyName("hasModPage");
                writer.Write(!string.IsNullOrEmpty(info.ModId));
                writer.PropertyName("icon");
                writer.Write(info.Icon ?? string.Empty);
                writer.PropertyName("changed");
                writer.Write(m_Values.HasChanges(info.Entity));
                writer.PropertyName("spawnOff");
                writer.Write(IsOff(info));
                writer.TypeEnd();
            }

            writer.ArrayEnd();
        }

        private void WriteDetails(IJsonWriter writer)
        {
            string name = m_Selected.value;
            VehicleInfo info = m_Catalog.Find(i => i.Name == name);
            VehicleValueEntry current = info == null ? null : m_Values.GetValues(name, vanilla: false);
            VehicleValueEntry vanilla = info == null ? null : m_Values.GetValues(name, vanilla: true);
            if (info == null || current == null || vanilla == null)
            {
                writer.WriteNull();
                return;
            }

            VehicleValueEntry inFile = m_Values.GetEntry(name);
            writer.TypeBegin("avo.Details");
            writer.PropertyName("name");
            writer.Write(info.Name);
            writer.PropertyName("displayName");
            writer.Write(info.DisplayName);
            writer.PropertyName("category");
            writer.Write(info.Category.ToString());
            writer.PropertyName("dlc");
            writer.Write(info.Dlc ?? string.Empty);
            writer.PropertyName("origin");
            writer.Write(info.Origin.ToString());
            writer.PropertyName("hasModPage");
            writer.Write(!string.IsNullOrEmpty(info.ModId));
            writer.PropertyName("icon");
            writer.Write(info.Icon ?? string.Empty);
            bool sync = Mod.Settings?.SyncParts ?? true;
            List<string> differs = DiffersFromEngine(info);
            writer.PropertyName("canSync");
            writer.Write(SyncApplies(info));
            writer.PropertyName("followsEngine");
            writer.Write(sync && FollowsEngine(info));
            WriteList(writer, "differs", differs);
            writer.PropertyName("trailer");
            writer.Write(info.IsTrailer);
            writer.PropertyName("pulledBy");
            writer.ArrayBegin((uint)info.PulledBy.Count);
            foreach (string p in info.PulledBy) writer.Write(p);
            writer.ArrayEnd();
            writer.PropertyName("moving");
            writer.Write(m_Counts.moving);
            writer.PropertyName("parked");
            writer.Write(m_Counts.parked);
            writer.PropertyName("hidden");
            writer.Write(m_Counts.hidden);
            writer.PropertyName("changed");
            writer.Write(inFile != null);

            var fields = new List<(string key, string group)>();
            foreach (var field in VehicleValueSystem.NumberFields)
            {
                if (!float.IsNaN(VehicleValueSystem.ReadNumber(vanilla, field.key))) fields.Add(field);
            }

            writer.PropertyName("fields");
            writer.ArrayBegin((uint)fields.Count);
            foreach (var (key, group) in fields)
            {
                float inFileValue = VehicleValueSystem.ReadNumber(inFile, key);
                writer.TypeBegin("avo.Field");
                writer.PropertyName("key");
                writer.Write(key);
                writer.PropertyName("group");
                writer.Write(group);
                writer.PropertyName("value");
                writer.Write(float.IsNaN(inFileValue) ? VehicleValueSystem.ReadNumber(current, key) : inFileValue);
                writer.PropertyName("vanilla");
                writer.Write(VehicleValueSystem.ReadNumber(vanilla, key));
                writer.PropertyName("changed");
                writer.Write(!float.IsNaN(inFileValue));
                writer.TypeEnd();
            }

            writer.ArrayEnd();

            VehicleValueSystem.ColorInfo colors = m_Values.GetColors(name, vanilla: false);
            writer.PropertyName("colors");
            if (colors == null)
            {
                writer.WriteNull();
            }
            else
            {
                writer.TypeBegin("avo.Colors");
                writer.PropertyName("changed");
                writer.Write(colors.Changed);
                writer.PropertyName("ownLineColor");
                writer.Write(colors.OwnLineColor);
                writer.PropertyName("whiteInGame");
                writer.ArrayBegin(3u);
                foreach (bool b in colors.WhiteInGame) writer.Write(b);
                writer.ArrayEnd();
                writer.PropertyName("external");
                writer.ArrayBegin(3u);
                foreach (bool b in colors.External) writer.Write(b);
                writer.ArrayEnd();
                writer.PropertyName("sets");
                writer.ArrayBegin((uint)colors.Sets.Count);
                foreach (string[] set in colors.Sets)
                {
                    writer.ArrayBegin(3u);
                    foreach (string c in set) writer.Write(c);
                    writer.ArrayEnd();
                }

                writer.ArrayEnd();
                writer.TypeEnd();
            }

            writer.PropertyName("spawn");
            writer.Write(current.Spawn);
            writer.PropertyName("sizeClass");
            writer.Write(current.SizeClass ?? string.Empty);
            writer.PropertyName("sizeClassVanilla");
            writer.Write(vanilla.SizeClass ?? string.Empty);
            writer.PropertyName("sizeClassAllowed");
            writer.Write(!string.IsNullOrEmpty(vanilla.SizeClass) && m_Values.CanChangeSizeClass(name));

            WriteList(writer, "goods", Split(current.Goods));
            WriteList(writer, "goodsVanilla", Split(vanilla.Goods));
            WriteList(writer, "goodsChoice", string.IsNullOrEmpty(vanilla.Goods) ? new List<string>() : m_Values.GetTruckGoods());
            writer.TypeEnd();
        }

        /// <summary>Warnings as "key:argument" (category id, or goods list).</summary>
        private void WriteWarnings(IJsonWriter writer)
        {
            var warnings = new List<string>();
            foreach (string kind in m_Values.KindsWithoutSpawn(m_Catalog))
            {
                warnings.Add("NO_SPAWN:" + kind);
            }

            if (m_Values.UncarriedGoods != Game.Economy.Resource.NoResource)
            {
                warnings.Add("GOODS:" + string.Join(", ", VehicleValueSystem.GoodsList(m_Values.UncarriedGoods)));
            }

            writer.ArrayBegin((uint)warnings.Count);
            foreach (string w in warnings) writer.Write(w);
            writer.ArrayEnd();
        }

        private static List<string> Split(string goods) =>
            new List<string>((goods ?? string.Empty).Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries));

        private static void WriteList(IJsonWriter writer, string property, List<string> items)
        {
            writer.PropertyName(property);
            writer.ArrayBegin((uint)items.Count);
            foreach (string item in items) writer.Write(item);
            writer.ArrayEnd();
        }
    }
}
