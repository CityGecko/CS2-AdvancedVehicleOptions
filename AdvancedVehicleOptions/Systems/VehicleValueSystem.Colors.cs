// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.Globalization;
using AdvancedVehicleOptions.Data;
using Game.Prefabs;
using Game.Rendering;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// Vehicle colours. CS2 keeps them on the mesh prefabs of a vehicle (SubMesh -> ColorVariation): a list of colour sets
    /// with three channels each; every vehicle in the city picks one set at random. Service vehicles have one set,
    /// private cars up to 89. AVO replaces the list of every mesh of the vehicle and keeps the game's list to restore it.
    /// Channels the game takes from the line or company colour (external channels) stay with the game.
    /// </summary>
    public partial class VehicleValueSystem
    {
        /// <summary>Most colour sets one vehicle may have.</summary>
        public const int MaxColorSets = 100;

        /// <summary>The game's colour list of every mesh AVO has changed (mesh prefab -> vanilla list).</summary>
        private readonly Dictionary<Entity, ColorVariation[]> m_OriginalColors = new Dictionary<Entity, ColorVariation[]>();

        /// <summary>Mesh prefabs whose colour list AVO has replaced right now.</summary>
        private readonly HashSet<Entity> m_ColoredMeshes = new HashSet<Entity>();

        /// <summary>Vehicle prefabs whose vehicles in the city need new colours after this apply.</summary>
        private readonly HashSet<Entity> m_RecolorPrefabs = new HashSet<Entity>();

        /// <summary>Colours of a vehicle for the window.</summary>
        public class ColorInfo
        {
            /// <summary>Colour sets as "#RRGGBB" per channel.</summary>
            public List<string[]> Sets = new List<string[]>();

            /// <summary>Channels the game takes from the line or company colour.</summary>
            public bool[] External = new bool[3];

            public bool Changed;

            /// <summary>AVO's colours also replace the line or company colour.</summary>
            public bool OwnLineColor;

            /// <summary>Channels that are pure white in every set of the game: the model most likely does not use them.</summary>
            public bool[] WhiteInGame = new bool[3];
        }

        /// <summary>Mesh prefabs of a vehicle that have a colour list.</summary>
        private List<Entity> ColorMeshes(Entity prefab)
        {
            var meshes = new List<Entity>();
            if (!EntityManager.HasBuffer<SubMesh>(prefab))
            {
                return meshes;
            }

            DynamicBuffer<SubMesh> subMeshes = EntityManager.GetBuffer<SubMesh>(prefab, true);
            for (int i = 0; i < subMeshes.Length; i++)
            {
                Entity mesh = subMeshes[i].m_SubMesh;
                if (mesh != Entity.Null && !meshes.Contains(mesh) && EntityManager.HasBuffer<ColorVariation>(mesh)
                    && EntityManager.GetBuffer<ColorVariation>(mesh, true).Length > 0)
                {
                    meshes.Add(mesh);
                }
            }

            return meshes;
        }

        /// <summary>The game's colour list of a mesh (captured before AVO changes it the first time).</summary>
        private ColorVariation[] VanillaColors(Entity mesh)
        {
            if (!m_OriginalColors.TryGetValue(mesh, out ColorVariation[] colors))
            {
                DynamicBuffer<ColorVariation> buffer = EntityManager.GetBuffer<ColorVariation>(mesh, true);
                colors = new ColorVariation[buffer.Length];
                for (int i = 0; i < buffer.Length; i++)
                {
                    colors[i] = buffer[i];
                }

                m_OriginalColors[mesh] = colors;
            }

            return colors;
        }

        /// <summary>Colours of a vehicle (null = the vehicle has no colours AVO can change).</summary>
        public ColorInfo GetColors(string prefabName, bool vanilla)
        {
            Entity e = FindPrefab(prefabName);
            if (e == Entity.Null)
            {
                return null;
            }

            List<Entity> meshes = ColorMeshes(e);
            if (meshes.Count == 0)
            {
                return null;
            }

            ColorVariation[] game = VanillaColors(meshes[0]);
            var info = new ColorInfo();
            // External colour i (line or company colour) goes to mesh channel GetExternalChannelIndex(i).
            for (int i = 0; i < 3; i++)
            {
                int channel = game[0].GetExternalChannelIndex(i);
                if (channel >= 0 && channel < 3)
                {
                    info.External[channel] = true;
                }
            }

            for (int c = 0; c < 3; c++)
            {
                bool white = true;
                foreach (ColorVariation v in game)
                {
                    Color32 rgb = v.m_ColorSet[c];
                    white &= rgb.r == 255 && rgb.g == 255 && rgb.b == 255;
                }

                info.WhiteInGame[c] = white;
            }

            List<ColorSet> sets = null;
            if (!vanilla && m_Applied.TryGetValue(e, out VehicleValueEntry entry))
            {
                info.OwnLineColor = entry.OwnLineColorSpecified && entry.OwnLineColor;
                if (entry.Colors != null && entry.Colors.Count > 0)
                {
                    sets = ParseColors(entry.Colors, game);
                    info.Changed = true;
                }
            }

            if (sets == null)
            {
                sets = new List<ColorSet>();
                foreach (ColorVariation v in game)
                {
                    sets.Add(v.m_ColorSet);
                }
            }

            foreach (ColorSet set in sets)
            {
                info.Sets.Add(new[] { ToHex(set.m_Channel0, false), ToHex(set.m_Channel1, false), ToHex(set.m_Channel2, false) });
            }

            return info;
        }

        /// <summary>Changes the colour list of a vehicle and applies it.</summary>
        /// <param name="action">"set" (set, channel, "#RRGGBB"), "add" (copy of set), "remove" (set) or "reset".</param>
        public string EditColors(string prefabName, string action, int set, int channel, string hex)
        {
            Entity e = FindPrefab(prefabName);
            ColorInfo current = GetColors(prefabName, vanilla: false);
            if (e == Entity.Null || current == null)
            {
                return Localization.Get("ERROR_NO_COLORS");
            }

            try
            {
                ColorVariation[] game = VanillaColors(ColorMeshes(e)[0]);
                VehicleValueFile file = LoadActiveValues() ?? new VehicleValueFile();
                VehicleValueEntry entry = file.Vehicles.Find(x => x != null && x.Name == prefabName);
                List<string> stored = entry?.Colors != null && entry.Colors.Count > 0 ? new List<string>(entry.Colors) : StoreColors(game);

                if (action == "ownLine")
                {
                    bool own = set != 0;
                    if (entry == null)
                    {
                        if (!own)
                        {
                            return null;
                        }

                        entry = new VehicleValueEntry { Name = prefabName };
                        file.Vehicles.Add(entry);
                    }

                    entry.OwnLineColor = own;
                    entry.OwnLineColorSpecified = own;
                    if (entry.IsEmpty)
                    {
                        file.Vehicles.Remove(entry);
                    }

                    SaveActiveValues(file, "from the AVO window", backupAlways: false);
                    Mod.log.Info($"Window: {prefabName} own colour instead of line or company colour: {own} ({ActiveSourceName})");
                    ApplyFromFile("window");
                    return null;
                }

                switch (action)
                {
                    case "set":
                        if (set < 0 || set >= stored.Count || channel < 0 || channel > 2 || !TryParseHex(hex, out Color rgb))
                        {
                            return Localization.Get("ERROR_COLOR");
                        }

                        string[] parts = stored[set].Split(' ');
                        Color old = ParseHex(parts[channel]);
                        rgb.a = old.a;
                        parts[channel] = ToHex(rgb, true);
                        stored[set] = string.Join(" ", parts);
                        break;
                    case "add":
                        if (stored.Count >= MaxColorSets)
                        {
                            return Localization.Get("ERROR_MAX_SETS", MaxColorSets);
                        }

                        stored.Insert(Math.Min(set + 1, stored.Count), stored[Math.Max(0, Math.Min(set, stored.Count - 1))]);
                        break;
                    case "remove":
                        if (stored.Count <= 1 || set < 0 || set >= stored.Count)
                        {
                            return Localization.Get("ERROR_MIN_SETS");
                        }

                        stored.RemoveAt(set);
                        break;
                    case "reset":
                        stored = null;
                        break;
                    default:
                        return $"unknown colour action '{action}'";
                }

                // Equal to the game's list: nothing to store.
                if (stored != null && SameColors(stored, StoreColors(game)))
                {
                    stored = null;
                }

                if (entry == null)
                {
                    if (stored == null)
                    {
                        return null;
                    }

                    entry = new VehicleValueEntry { Name = prefabName };
                    file.Vehicles.Add(entry);
                }

                entry.Colors = stored;
                if (action == "reset")
                {
                    entry.OwnLineColor = false;
                    entry.OwnLineColorSpecified = false;
                }
                if (entry.IsEmpty)
                {
                    file.Vehicles.Remove(entry);
                }

                SaveActiveValues(file, "from the AVO window", backupAlways: false);
                Mod.log.Info($"Window: {prefabName} colours {action}{(action == "set" ? $" set {set} channel {channel} = {hex}" : action == "reset" ? string.Empty : $" set {set}")} ({ActiveSourceName}, {(stored == null ? "game colours" : stored.Count + " sets")})");
                ApplyFromFile("window");
                return null;
            }
            catch (Exception ex)
            {
                Mod.log.Error(ex, $"Changing colours of {prefabName} failed");
                return ex.Message;
            }
        }

        /// <summary>
        /// Shows one colour on the vehicles in the city right away, without storing it (while the picker is open).
        /// The colour is stored when the picker closes (EditColors "set"); the next apply sets everything right again.
        /// </summary>
        public void PreviewColor(string prefabName, int set, int channel, string hex)
        {
            Entity e = FindPrefab(prefabName);
            if (e == Entity.Null || channel < 0 || channel > 2 || !TryParseHex(hex, out Color rgb))
            {
                return;
            }

            bool changed = false;
            foreach (Entity mesh in ColorMeshes(e))
            {
                VanillaColors(mesh);
                DynamicBuffer<ColorVariation> buffer = EntityManager.GetBuffer<ColorVariation>(mesh);
                if (set < 0 || set >= buffer.Length)
                {
                    continue;
                }

                ColorVariation v = buffer[set];
                rgb.a = v.m_ColorSet[channel].a;
                v.m_ColorSet[channel] = rgb;
                buffer[set] = v;
                m_ColoredMeshes.Add(mesh);
                changed = true;
            }

            if (changed)
            {
                RecolorInstances(new HashSet<Entity> { e }, quiet: true);
            }
        }

        /// <summary>Puts the colour list of an entry on every mesh of the vehicle.</summary>
        private void ApplyColors(Entity e, VehicleValueEntry v, List<string> changes)
        {
            bool ownLine = v.OwnLineColorSpecified && v.OwnLineColor;
            if ((v.Colors == null || v.Colors.Count == 0) && !ownLine)
            {
                return;
            }

            List<Entity> meshes = ColorMeshes(e);
            if (meshes.Count == 0)
            {
                changes.Add("colours ignored: the vehicle has no colour list");
                return;
            }

            int count = 0;
            foreach (Entity mesh in meshes)
            {
                ColorVariation[] game = VanillaColors(mesh);
                List<ColorSet> sets = v.Colors != null && v.Colors.Count > 0 ? ParseColors(v.Colors, game) : GameSets(game);
                DynamicBuffer<ColorVariation> buffer = EntityManager.GetBuffer<ColorVariation>(mesh);
                buffer.Clear();
                for (int i = 0; i < sets.Count; i++)
                {
                    // Probability, colour group, external channels and random ranges come from the game's set at the same place.
                    ColorVariation variation = game[Math.Min(i, game.Length - 1)];
                    variation.m_ColorSet = sets[i];
                    if (ownLine)
                    {
                        // No external channels: the game keeps AVO's colour instead of the line or company colour.
                        variation.m_ExternalChannel0 = -1;
                        variation.m_ExternalChannel1 = -1;
                        variation.m_ExternalChannel2 = -1;
                    }
                    buffer.Add(variation);
                }

                m_ColoredMeshes.Add(mesh);
                count = sets.Count;
            }

            m_RecolorPrefabs.Add(e);
            changes.Add($"colours: {count} set(s) on {meshes.Count} mesh(es){(ownLine ? ", own colour instead of line or company colour" : string.Empty)}");
        }

        /// <summary>Gives every changed mesh its game colours back.</summary>
        private void RestoreColors()
        {
            foreach (Entity mesh in m_ColoredMeshes)
            {
                if (!EntityManager.Exists(mesh) || !m_OriginalColors.TryGetValue(mesh, out ColorVariation[] game))
                {
                    continue;
                }

                DynamicBuffer<ColorVariation> buffer = EntityManager.GetBuffer<ColorVariation>(mesh);
                buffer.Clear();
                foreach (ColorVariation v in game)
                {
                    buffer.Add(v);
                }
            }

            m_ColoredMeshes.Clear();
        }

        /// <summary>Vehicle prefabs that use one of the changed meshes (to recolour them after a reset).</summary>
        private void AddColoredPrefabs(HashSet<Entity> prefabs)
        {
            foreach (var kv in m_Applied)
            {
                if ((kv.Value.Colors != null && kv.Value.Colors.Count > 0) || (kv.Value.OwnLineColorSpecified && kv.Value.OwnLineColor))
                {
                    prefabs.Add(kv.Key);
                }
            }
        }

        /// <summary>The game picks a new colour set for every vehicle of these prefabs in the city.</summary>
        private void RecolorInstances(HashSet<Entity> prefabs, bool quiet = false)
        {
            if (prefabs.Count == 0)
            {
                return;
            }

            int marked = 0;
            using (NativeArray<Entity> vehicles = m_InstanceQuery.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity v in vehicles)
                {
                    if (prefabs.Contains(EntityManager.GetComponentData<PrefabRef>(v).m_Prefab)
                        && EntityManager.HasBuffer<MeshColor>(v) && !EntityManager.HasComponent<Game.Common.BatchesUpdated>(v))
                    {
                        EntityManager.AddComponent<Game.Common.BatchesUpdated>(v);
                        marked++;
                    }
                }
            }

            if (!quiet)
            {
                Mod.log.Info($"Colours: {marked} vehicles in the city of {prefabs.Count} prefab(s) get new colours");
            }
        }

        // ------------------------------------------------------------------ text form "RRGGBBAA RRGGBBAA RRGGBBAA"

        private static List<ColorSet> GameSets(ColorVariation[] game)
        {
            var sets = new List<ColorSet>();
            foreach (ColorVariation v in game)
            {
                sets.Add(v.m_ColorSet);
            }

            return sets;
        }

        private static List<string> StoreColors(ColorVariation[] game)
        {
            var list = new List<string>();
            foreach (ColorVariation v in game)
            {
                list.Add($"{ToHex(v.m_ColorSet.m_Channel0, true)} {ToHex(v.m_ColorSet.m_Channel1, true)} {ToHex(v.m_ColorSet.m_Channel2, true)}");
            }

            return list;
        }

        private static bool SameColors(List<string> a, List<string> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (int i = 0; i < a.Count; i++)
            {
                if (!string.Equals(a[i].Trim(), b[i], StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Reads stored colour sets; a missing alpha comes from the game's set at the same place.</summary>
        private static List<ColorSet> ParseColors(List<string> stored, ColorVariation[] game)
        {
            var sets = new List<ColorSet>();
            for (int i = 0; i < stored.Count && i < MaxColorSets; i++)
            {
                ColorSet template = game[Math.Min(i, game.Length - 1)].m_ColorSet;
                string[] parts = (stored[i] ?? string.Empty).Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                var set = template;
                for (int c = 0; c < 3 && c < parts.Length; c++)
                {
                    if (TryParseHex(parts[c], out Color color))
                    {
                        if (parts[c].TrimStart('#').Length == 6)
                        {
                            color.a = template[c].a;
                        }

                        set[c] = color;
                    }
                }

                sets.Add(set);
            }

            return sets;
        }

        private static string ToHex(Color c, bool alpha)
        {
            Color32 b = c;
            return alpha ? $"{b.r:X2}{b.g:X2}{b.b:X2}{b.a:X2}" : $"#{b.r:X2}{b.g:X2}{b.b:X2}";
        }

        private static Color ParseHex(string hex) => TryParseHex(hex, out Color c) ? c : Color.white;

        private static bool TryParseHex(string hex, out Color color)
        {
            color = Color.white;
            if (string.IsNullOrWhiteSpace(hex))
            {
                return false;
            }

            string h = hex.Trim().TrimStart('#');
            if ((h.Length != 6 && h.Length != 8) || !uint.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint value))
            {
                return false;
            }

            if (h.Length == 6)
            {
                value = (value << 8) | 0xFF;
            }

            color = new Color32((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value);
            return true;
        }
    }
}
