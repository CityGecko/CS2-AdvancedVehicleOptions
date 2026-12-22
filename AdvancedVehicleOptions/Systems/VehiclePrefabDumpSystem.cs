// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using AdvancedVehicleOptions.Data;
using Colossal.Serialization.Entities;
using Game;
using Game.Prefabs;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// Phase 0 development tool: writes every vehicle prefab with its ECS components, the field values
    /// of those components and the authoring values of the prefab (PrefabBase + ComponentBase list).
    /// Output: two files in ModsData\AdvancedVehicleOptions (full text + TSV summary for Excel).
    /// Read only - this system never changes game data.
    /// </summary>
    public partial class VehiclePrefabDumpSystem : GameSystemBase
    {
        private const int MaxBufferElements = 8;
        private const int MaxDepth = 3;

        private PrefabSystem m_PrefabSystem;
        private EntityQuery m_VehicleQuery;

        private static readonly MethodInfo s_GetComponentData =
            typeof(EntityManager).GetMethods().First(m => m.Name == "GetComponentData" && m.IsGenericMethodDefinition
                && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(Entity));

        private static readonly MethodInfo s_GetBuffer =
            typeof(EntityManager).GetMethods().First(m => m.Name == "GetBuffer" && m.IsGenericMethodDefinition
                && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(Entity));

        protected override void OnCreate()
        {
            base.OnCreate();
            m_PrefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            m_VehicleQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<PrefabData>() },
                Any = new[]
                {
                    ComponentType.ReadOnly<VehicleData>(),
                    ComponentType.ReadOnly<CarData>(),
                    ComponentType.ReadOnly<TrainData>(),
                    ComponentType.ReadOnly<WatercraftData>(),
                    ComponentType.ReadOnly<AircraftData>(),
                    ComponentType.ReadOnly<BicycleData>(),
                },
            });
            m_InstanceQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<Game.Vehicles.Vehicle>(), ComponentType.ReadOnly<PrefabRef>() },
                None = new[] { ComponentType.ReadOnly<Game.Common.Deleted>(), ComponentType.ReadOnly<Game.Tools.Temp>() },
            });
            Mod.log.Info($"{nameof(VehiclePrefabDumpSystem)} created");
        }

        private EntityQuery m_InstanceQuery;

        /// <summary>Counts the vehicles currently in the city per prefab: (moving, parked).
        /// Train carriages and trailers are separate vehicle entities and are counted on their own.</summary>
        private Dictionary<Entity, (int moving, int parked)> CountInstances()
        {
            var counts = new Dictionary<Entity, (int moving, int parked)>();
            using (NativeArray<Entity> vehicles = m_InstanceQuery.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity v in vehicles)
                {
                    Entity prefab = EntityManager.GetComponentData<PrefabRef>(v).m_Prefab;
                    bool parked = EntityManager.HasComponent<Game.Vehicles.ParkedCar>(v) || EntityManager.HasComponent<Game.Vehicles.ParkedTrain>(v);
                    counts.TryGetValue(prefab, out var c);
                    counts[prefab] = parked ? (c.moving, c.parked + 1) : (c.moving + 1, c.parked);
                }
            }

            return counts;
        }

        protected override void OnUpdate()
        {
        }

        public void WriteDump(string reason)
        {
            try
            {
                string folder = Path.Combine(UnityEngine.Application.persistentDataPath, "ModsData", nameof(AdvancedVehicleOptions));
                Directory.CreateDirectory(folder);
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                string gameVersion = UnityEngine.Application.version;
                string safeVersion = string.Concat(gameVersion.Split(Path.GetInvalidFileNameChars())).Replace(' ', '_');
                string textPath = Path.Combine(folder, $"vehicles_{safeVersion}_{stamp}.txt");
                string tsvPath = Path.Combine(folder, $"vehicles_{safeVersion}_{stamp}.tsv");

                var text = new StringBuilder();
                var tsv = new StringBuilder();
                tsv.AppendLine(string.Join("\t", TsvColumns));

                Dictionary<Entity, (int moving, int parked)> instances = CountInstances();
                int totalMoving = instances.Values.Sum(c => c.moving);
                int totalParked = instances.Values.Sum(c => c.parked);

                var classCount = new SortedDictionary<string, int>(StringComparer.Ordinal);
                var signatureCount = new SortedDictionary<string, int>(StringComparer.Ordinal);

                using (NativeArray<Entity> entities = m_VehicleQuery.ToEntityArray(Allocator.Temp))
                {
                    var rows = new List<(string name, Entity entity, PrefabBase prefab)>();
                    foreach (Entity e in entities)
                    {
                        m_PrefabSystem.TryGetPrefab(e, out PrefabBase prefab);
                        rows.Add((prefab != null ? prefab.name : m_PrefabSystem.GetPrefabName(e), e, prefab));
                    }

                    rows.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

                    text.AppendLine($"{Mod.ModName} - vehicle prefab dump");
                    text.AppendLine($"Game version: {gameVersion}");
                    text.AppendLine($"Mod version:  {typeof(Mod).Assembly.GetName().Version}");
                    text.AppendLine($"Written:      {DateTime.Now:yyyy-MM-dd HH:mm:ss} ({reason})");
                    text.AppendLine($"Prefabs:      {rows.Count}");
                    text.AppendLine($"In the city:  {totalMoving} moving, {totalParked} parked (carriages and trailers counted separately)");
                    AppendTruckSelection(text);
                    text.AppendLine();

                    // Vehicle list as the AVO window will show it (category, name, trailers under their tractor).
                    var catalog = new Dictionary<string, (int index, VehicleInfo info)>(StringComparer.Ordinal);
                    List<VehicleInfo> list = World.GetExistingSystemManaged<VehicleValueSystem>()?.GetCatalog() ?? new List<VehicleInfo>();
                    text.AppendLine("Vehicle list (AVO order):");
                    for (int i = 0; i < list.Count; i++)
                    {
                        VehicleInfo info = list[i];
                        catalog[info.Name] = (i + 1, info);
                        text.AppendLine($"  {i + 1,3}  {info.Category,-20} {(info.IsTrailer ? "   └ " : string.Empty)}{info.DisplayName} ({info.Name})"
                            + (info.PulledBy.Count > 1 ? $"  pulled by {string.Join(", ", info.PulledBy)}" : string.Empty)
                            + $"  [{info.Origin}{(info.Dlc != null ? ": " + info.Dlc : string.Empty)}]");
                    }

                    text.AppendLine();

                    foreach (var (name, entity, prefab) in rows)
                    {
                        string prefabClass = prefab != null ? prefab.GetType().Name : "?";
                        Increment(classCount, prefabClass);

                        ComponentType[] types;
                        using (NativeArray<ComponentType> nativeTypes = EntityManager.GetComponentTypes(entity, Allocator.Temp))
                        {
                            types = nativeTypes.ToArray();
                        }

                        string[] typeNames = types.Select(t => t.GetManagedType()?.Name ?? t.ToString()).OrderBy(n => n, StringComparer.Ordinal).ToArray();
                        Increment(signatureCount, $"{prefabClass}: {string.Join(", ", typeNames.Where(IsInterestingForSignature))}");

                        var values = new Dictionary<string, object>(StringComparer.Ordinal);

                        text.AppendLine(new string('=', 100));
                        instances.TryGetValue(entity, out var count);
                        values["Moving"] = count.moving;
                        values["Parked"] = count.parked;
                        text.AppendLine($"{name}   [{prefabClass}]   entity {entity.Index}:{entity.Version}   in city: {count.moving} moving, {count.parked} parked");
                        if (prefab != null)
                        {
                            text.AppendLine($"  origin: subscribedMod={prefab.isSubscribedMod} packaged={prefab.isPackaged}");
                        }

                        text.AppendLine("  -- ECS components on the prefab entity --");
                        foreach (ComponentType ct in types.OrderBy(t => t.GetManagedType()?.Name ?? string.Empty, StringComparer.Ordinal))
                        {
                            DumpComponent(text, entity, ct, values);
                        }

                        DumpMeshColors(text, entity, values);

                        if (prefab != null)
                        {
                            text.AppendLine("  -- authoring: prefab fields --");
                            DumpObjectFields(text, prefab, "    ", typeof(PrefabBase), values, "prefab.");
                            text.AppendLine("  -- authoring: prefab components --");
                            foreach (ComponentBase component in prefab.components)
                            {
                                if (component == null)
                                {
                                    continue;
                                }

                                text.AppendLine($"    [{component.GetType().Name}]");
                                DumpObjectFields(text, component, "      ", typeof(ComponentBase), values, component.GetType().Name + ".");
                            }
                        }

                        values["Name"] = name;
                        if (catalog.TryGetValue(name, out var entry))
                        {
                            values["ListOrder"] = entry.index;
                            values["Category"] = entry.info.Category;
                            values["DisplayName"] = entry.info.DisplayName;
                            values["Parent"] = entry.info.Parent ?? string.Empty;
                            values["PulledBy"] = string.Join(" ", entry.info.PulledBy);
                            values["Origin"] = entry.info.Origin;
                            values["Dlc"] = entry.info.Dlc ?? string.Empty;
                            values["Icon"] = entry.info.Icon ?? string.Empty;
                        }

                        values["PrefabClass"] = prefabClass;
                        values["Locked"] = types.Any(t => t.GetManagedType() == typeof(Locked));
                        values["KeyComponents"] = string.Join(" ", typeNames.Where(IsKeyComponent));
                        tsv.AppendLine(string.Join("\t", TsvColumns.Select(c => TsvValue(values, c))));
                    }
                }

                text.AppendLine();
                text.AppendLine(new string('#', 100));
                text.AppendLine("Summary: prefab classes");
                foreach (var kv in classCount)
                {
                    text.AppendLine($"  {kv.Value,5}  {kv.Key}");
                }

                text.AppendLine();
                text.AppendLine("Summary: component signatures (Game.Prefabs *Data components, without generic ones)");
                foreach (var kv in signatureCount)
                {
                    text.AppendLine($"  {kv.Value,5}  {kv.Key}");
                }

                File.WriteAllText(textPath, text.ToString(), new UTF8Encoding(false));
                File.WriteAllText(tsvPath, tsv.ToString(), new UTF8Encoding(true));
                Mod.log.Info($"Vehicle prefab dump ({reason}): {classCount.Values.Sum()} prefabs, {totalMoving} moving / {totalParked} parked vehicles -> {textPath}");
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, "Vehicle prefab dump failed");
            }
        }

        // ---------------------------------------------------------------- ECS components

        private void DumpComponent(StringBuilder text, Entity entity, ComponentType ct, Dictionary<string, object> values)
        {
            Type type = ct.GetManagedType();
            string typeName = type?.Name ?? ct.ToString();
            try
            {
                if (type == null || ct.IsManagedComponent || ct.IsSharedComponent)
                {
                    text.AppendLine($"    {typeName} (not read)");
                    return;
                }

                if (TypeManager.GetTypeInfo(ct.TypeIndex).IsZeroSized)
                {
                    text.AppendLine($"    {typeName} (tag)");
                    return;
                }

                if (ct.IsBuffer)
                {
                    object buffer = s_GetBuffer.MakeGenericMethod(type).Invoke(EntityManager, new object[] { entity, true });
                    int length = (int)buffer.GetType().GetProperty("Length").GetValue(buffer);
                    text.AppendLine($"    {typeName} [buffer, {length}]");
                    PropertyInfo indexer = buffer.GetType().GetProperty("Item");
                    for (int i = 0; i < length && i < MaxBufferElements; i++)
                    {
                        object element = indexer.GetValue(buffer, new object[] { i });
                        text.AppendLine($"      [{i}] {FormatStruct(element, 1)}");
                    }

                    if (length > MaxBufferElements)
                    {
                        text.AppendLine($"      ... {length - MaxBufferElements} more");
                    }

                    return;
                }

                if (typeof(IComponentData).IsAssignableFrom(type))
                {
                    object data = s_GetComponentData.MakeGenericMethod(type).Invoke(EntityManager, new object[] { entity });
                    text.AppendLine($"    {typeName}: {FormatStruct(data, 1)}");
                    foreach (FieldInfo f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                    {
                        values[$"{typeName}.{f.Name}"] = f.GetValue(data);
                    }

                    return;
                }

                text.AppendLine($"    {typeName} (other)");
            }
            catch (Exception ex)
            {
                Exception inner = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                text.AppendLine($"    {typeName} (error: {inner.GetType().Name}: {inner.Message})");
            }
        }

        /// <summary>
        /// Vehicle colours are not stored on the vehicle prefab entity but on its mesh prefabs (SubMesh -> ColorVariation).
        /// </summary>
        private void DumpMeshColors(StringBuilder text, Entity entity, Dictionary<string, object> values)
        {
            if (!EntityManager.HasBuffer<SubMesh>(entity))
            {
                return;
            }

            DynamicBuffer<SubMesh> subMeshes = EntityManager.GetBuffer<SubMesh>(entity, true);
            int total = 0;
            text.AppendLine("  -- mesh colours (SubMesh -> ColorVariation) --");
            for (int i = 0; i < subMeshes.Length; i++)
            {
                Entity mesh = subMeshes[i].m_SubMesh;
                string meshName = m_PrefabSystem.TryGetPrefab(mesh, out PrefabBase meshPrefab) ? meshPrefab.name : mesh.ToString();
                if (mesh == Entity.Null || !EntityManager.HasBuffer<ColorVariation>(mesh))
                {
                    text.AppendLine($"    mesh '{meshName}': no ColorVariation");
                    continue;
                }

                DynamicBuffer<ColorVariation> colors = EntityManager.GetBuffer<ColorVariation>(mesh, true);
                text.AppendLine($"    mesh '{meshName}': {colors.Length} colour variation(s)");
                for (int c = 0; c < colors.Length && c < MaxBufferElements * 2; c++)
                {
                    text.AppendLine($"      [{c}] {FormatStruct(colors[c], 1)}");
                }

                total += colors.Length;
            }

            values["MeshColorVariations"] = total;
        }

        /// <summary>Smallest and largest load per good in the list companies really use (shows whether a truck change is active).</summary>
        private void AppendTruckSelection(StringBuilder text)
        {
            DeliveryTruckSelectData trucks = World.GetOrCreateSystemManaged<VehicleCapacitySystem>().GetDeliveryTruckSelectData();
            var parts = new List<string>();
            for (ulong bit = 2; bit < (ulong)Game.Economy.Resource.Last; bit <<= 1)
            {
                var good = (Game.Economy.Resource)bit;
                trucks.GetCapacityRange(good, out int min, out int max);
                if (max > 0)
                {
                    parts.Add($"{good}={min}-{max}");
                }
            }

            text.AppendLine($"Truck loads:  {string.Join(" ", parts)}");
        }

        // ---------------------------------------------------------------- formatting

        private string FormatStruct(object value, int depth)
        {
            if (value == null)
            {
                return "null";
            }

            Type type = value.GetType();
            if (IsSimple(type) || depth > MaxDepth)
            {
                return FormatValue(value);
            }

            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            if (fields.Length == 0)
            {
                return FormatValue(value);
            }

            return "{ " + string.Join(", ", fields.Select(f => $"{f.Name}={FormatStruct(f.GetValue(value), depth + 1)}")) + " }";
        }

        private string FormatValue(object value)
        {
            switch (value)
            {
                case null:
                    return "null";
                case float f:
                    return f.ToString("0.#####", CultureInfo.InvariantCulture);
                case double d:
                    return d.ToString("0.#####", CultureInfo.InvariantCulture);
                case Entity e:
                    if (e == Entity.Null)
                    {
                        return "Entity.Null";
                    }

                    return m_PrefabSystem.TryGetPrefab(e, out PrefabBase p) ? $"->{p.name}" : $"Entity({e.Index}:{e.Version})";
                case UnityEngine.Object o:
                    return o == null ? "null" : $"'{o.name}'";
                case string s:
                    return s;
                case Enum en:
                    return FormatEnum(en);
                case IFormattable formattable:
                    return formattable.ToString(null, CultureInfo.InvariantCulture);
                default:
                    return value.ToString();
            }
        }

        /// <summary>Bit masks such as Game.Economy.Resource have no [Flags] attribute, so ToString() shows a number. Split them into names.</summary>
        private static string FormatEnum(Enum en)
        {
            Type type = en.GetType();
            if (Enum.IsDefined(type, en))
            {
                return en.ToString();
            }

            ulong bits = Convert.ToUInt64(en, CultureInfo.InvariantCulture);
            var names = new List<string>();
            foreach (object v in Enum.GetValues(type))
            {
                ulong b = Convert.ToUInt64(v, CultureInfo.InvariantCulture);
                if (b != 0 && (b & (b - 1)) == 0 && (bits & b) == b)
                {
                    names.Add(v.ToString());
                    bits &= ~b;
                }
            }

            if (bits != 0)
            {
                names.Add("0x" + bits.ToString("X", CultureInfo.InvariantCulture));
            }

            return names.Count == 0 ? en.ToString() : string.Join("|", names);
        }

        private void DumpObjectFields(StringBuilder text, object obj, string indent, Type stopAt, Dictionary<string, object> values, string keyPrefix)
        {
            for (Type t = obj.GetType(); t != null && t != stopAt && t != typeof(object); t = t.BaseType)
            {
                foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    object v;
                    try
                    {
                        v = f.GetValue(obj);
                    }
                    catch (Exception ex)
                    {
                        text.AppendLine($"{indent}{f.Name} = (error: {ex.Message})");
                        continue;
                    }

                    values[keyPrefix + f.Name] = v;
                    text.AppendLine($"{indent}{f.Name} = {FormatAuthoring(v)}");
                }
            }
        }

        private string FormatAuthoring(object v)
        {
            if (v is UnityEngine.Object || v is string || v == null)
            {
                return FormatValue(v);
            }

            if (v is IEnumerable enumerable && !(v is string))
            {
                var items = new List<string>();
                int count = 0;
                foreach (object item in enumerable)
                {
                    if (count < MaxBufferElements)
                    {
                        items.Add(item is UnityEngine.Object || item == null ? FormatValue(item) : FormatStruct(item, 2));
                    }

                    count++;
                }

                return $"[{count}] " + string.Join(" | ", items) + (count > MaxBufferElements ? " | ..." : string.Empty);
            }

            return FormatStruct(v, 1);
        }

        private static bool IsSimple(Type t) =>
            t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t == typeof(Entity)
            || typeof(UnityEngine.Object).IsAssignableFrom(t)
            || t.Namespace == "Unity.Mathematics" || t == typeof(UnityEngine.Color) || t == typeof(UnityEngine.Vector3);

        // ---------------------------------------------------------------- summary helpers

        private static readonly HashSet<string> s_GenericComponents = new HashSet<string>(StringComparer.Ordinal)
        {
            "PrefabData", "VehicleData", "ObjectData", "ObjectGeometryData", "MovingObjectData", "SubMesh", "SubObject",
            "Locked", "UnlockRequirement", "PlaceableObjectData", "SpawnableObjectData", "ObjectRequirementElement",
            "LoadedIndex", "MeshData", "LodMesh", "ActivityLocationElement", "SubMeshGroup", "CharacterElement",
        };

        private static bool IsInterestingForSignature(string n) => n.EndsWith("Data", StringComparison.Ordinal) && !s_GenericComponents.Contains(n);

        private static bool IsKeyComponent(string n) => IsInterestingForSignature(n);

        private static void Increment(SortedDictionary<string, int> dict, string key)
        {
            dict.TryGetValue(key, out int c);
            dict[key] = c + 1;
        }

        private static readonly string[] TsvColumns =
        {
            "Name", "ListOrder", "Category", "DisplayName", "Parent", "PulledBy", "Origin", "Dlc", "Icon", "PrefabClass", "Moving", "Parked", "Locked", "KeyComponents",
            "CarData.m_SizeClass", "CarData.m_EnergyType", "CarData.m_MaxSpeed", "CarData.m_Acceleration", "CarData.m_Braking", "CarData.m_Turning",
            "prefab.m_MaxSpeed", "prefab.m_Acceleration", "prefab.m_Braking", "prefab.m_Turning", "prefab.m_Stiffness",
            "TrainData.m_MaxSpeed", "TrainData.m_Acceleration", "TrainData.m_Braking",
            "WatercraftData.m_MaxSpeed", "AirplaneData.m_FlyingSpeed", "HelicopterData.m_FlyingMaxSpeed",
            "PersonalCarData.m_Probability", "PersonalCarData.m_PassengerCapacity",
            "PublicTransportVehicleData.m_TransportType", "PublicTransportVehicleData.m_PassengerCapacity",
            "CargoTransportVehicleData.m_Resources", "CargoTransportVehicleData.m_CargoCapacity",
            "DeliveryTruckData.m_TransportedResources", "DeliveryTruckData.m_CargoCapacity",
            "TaxiData.m_PassengerCapacity", "GarbageTruckData.m_GarbageCapacity", "PostVanData.m_MailCapacity",
            "FireEngineData.m_ExtinguishingCapacity", "PoliceCarData.m_CriminalCapacity", "MaintenanceVehicleData.m_MaintenanceCapacity", "WorkVehicleData.m_MaxWorkAmount",
            "MeshColorVariations",
        };

        private string TsvValue(Dictionary<string, object> values, string column)
        {
            if (!values.TryGetValue(column, out object v))
            {
                return string.Empty;
            }

            string s = v is bool b ? (b ? "1" : "0") : FormatValue(v);
            return s.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
        }
    }
}
