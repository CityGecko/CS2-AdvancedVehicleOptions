// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.IO;
using AdvancedVehicleOptions.Data;
using Colossal.IO.AssetDatabase;
using Colossal.UI;
using UnityEngine;

namespace AdvancedVehicleOptions.Systems
{
    /// <summary>
    /// Finds broken pictures of vehicles from mods. A failed editor screenshot shows scraps of the road all over the
    /// picture and the vehicle tiny among them; a usable one shows one object.
    /// </summary>
    public partial class VehicleValueSystem
    {
        private const int IconGrid = 64;

        /// <summary>Share of the largest connected area. Broken vehicle pictures have 0.56-0.66, usable ones 0.99 and more (measured with subscribed mods, 21.12.2026).</summary>
        private const float MinLargestArea = 0.75f;

        /// <summary>Picture address -> broken. Every picture is looked at once per game session.</summary>
        private readonly Dictionary<string, bool> m_BrokenIcons = new Dictionary<string, bool>(StringComparer.Ordinal);

        /// <summary>Replaces a broken picture by the game's icon for this kind of vehicle.</summary>
        private void ReplaceBrokenIcon(VehicleInfo info, ValueSnapshot o)
        {
            if (!IsFromMod(info) || !info.Icon.StartsWith("assetdb://", StringComparison.Ordinal)) return;
            if (!m_BrokenIcons.TryGetValue(info.Icon, out bool broken))
            {
                m_BrokenIcons[info.Icon] = broken = IsBrokenIcon(info.Icon);
                if (broken) Mod.log.Info($"Broken picture, game icon used instead: {info.Name} ({info.Icon})");
            }

            if (!broken) return;
            // Empty: the window shows the icon of the category.
            info.Icon = info.Category == VehicleCategory.PrivateCar ? "Media/Game/Icons/GenericVehicle.svg"
                : info.Category == VehicleCategory.Truck && IsVan(o) ? "Media/Game/Icons/DeliveryVan.svg"
                : string.Empty;
        }

        private static bool IsVan(ValueSnapshot o) =>
            o.HasDeliveryTruck && o.DeliveryTruck.m_CargoCapacity > 0 && o.DeliveryTruck.m_CargoCapacity <= MaxVanCargo;

        private static bool IsBrokenIcon(string uri)
        {
            Texture2D texture = null;
            try
            {
                if (!UIExtensions.TryGetImageAsset(uri, out FileAsset asset)) return true;
                if (!(asset is ImageAsset)) return false;
                byte[] bytes;
                using (Stream stream = asset.GetReadStream())
                using (var memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    bytes = memory.ToArray();
                }

                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                // Other formats than PNG and JPG: the game's UI may still show them.
                if (!texture.LoadImage(bytes)) return false;
                return LargestArea(texture.GetPixels32(), texture.width, texture.height) < MinLargestArea;
            }
            catch (Exception ex)
            {
                Mod.log.Warn(ex, $"Picture {uri} could not be checked");
                return false;
            }
            finally
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
            }
        }

        /// <summary>Share of all visible area that belongs to the largest connected area, on a coarse grid (0 = nothing visible).</summary>
        private static float LargestArea(Color32[] pixels, int width, int height)
        {
            var sum = new long[IconGrid * IconGrid];
            var count = new int[IconGrid * IconGrid];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int cell = (y * IconGrid / height * IconGrid) + (x * IconGrid / width);
                    sum[cell] += pixels[(y * width) + x].a;
                    count[cell]++;
                }
            }

            var open = new bool[IconGrid * IconGrid];
            int total = 0;
            for (int i = 0; i < open.Length; i++)
            {
                open[i] = count[i] > 0 && sum[i] >= 64L * count[i];
                if (open[i]) total++;
            }

            if (total == 0) return 0f;
            int largest = 0;
            var stack = new Stack<int>();
            for (int start = 0; start < open.Length; start++)
            {
                if (!open[start]) continue;
                int size = 0;
                open[start] = false;
                stack.Push(start);
                while (stack.Count > 0)
                {
                    int cell = stack.Pop();
                    size++;
                    int cx = cell % IconGrid;
                    int cy = cell / IconGrid;
                    for (int ny = Math.Max(0, cy - 1); ny <= Math.Min(IconGrid - 1, cy + 1); ny++)
                    {
                        for (int nx = Math.Max(0, cx - 1); nx <= Math.Min(IconGrid - 1, cx + 1); nx++)
                        {
                            int next = (ny * IconGrid) + nx;
                            if (!open[next]) continue;
                            open[next] = false;
                            stack.Push(next);
                        }
                    }
                }

                largest = Math.Max(largest, size);
            }

            return (float)largest / total;
        }
    }
}
