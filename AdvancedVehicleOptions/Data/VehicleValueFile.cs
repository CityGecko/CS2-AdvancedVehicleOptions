// Advanced Vehicle Options evo for Cities: Skylines II
// Copyright (C) 2026 CityGecko
// Licensed under the GNU General Public License v3 or later. See LICENSE.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace AdvancedVehicleOptions.Data
{
    /// <summary>
    /// The AVO evo vehicle file (ModsData\AdvancedVehicleOptions\VehicleData.xml).
    /// Every value is optional: a value that is not in the file keeps the game's (vanilla) value.
    /// Units as shown to the player: km/h for speeds, game units for acceleration/braking.
    /// </summary>
    [XmlRoot("AdvancedVehicleOptionsEvo")]
    public class VehicleValueFile
    {
        public const int CurrentVersion = 1;

        [XmlAttribute("version")]
        public int Version = CurrentVersion;

        /// <summary>Export files only: the player's note what these values are for.</summary>
        [XmlAttribute("tag")]
        public string Tag;

        /// <summary>Export files only: date and time of the export (yyyy-MM-dd HH:mm).</summary>
        [XmlAttribute("exported")]
        public string Exported;

        /// <summary>Export files only: written by AVO before values were replaced. Only these files are ever deleted by AVO itself.</summary>
        [XmlAttribute("automatic")]
        [System.ComponentModel.DefaultValue(false)]
        public bool Automatic;

        [XmlElement("Vehicle")]
        public List<VehicleValueEntry> Vehicles = new List<VehicleValueEntry>();

        public static VehicleValueFile Load(string path)
        {
            var serializer = new XmlSerializer(typeof(VehicleValueFile));
            using (var reader = XmlReader.Create(path, new XmlReaderSettings { IgnoreComments = true }))
            {
                return (VehicleValueFile)serializer.Deserialize(reader);
            }
        }

        /// <summary>The file as XML text (values stored in a savegame).</summary>
        public string ToXml()
        {
            var serializer = new XmlSerializer(typeof(VehicleValueFile));
            var ns = new XmlSerializerNamespaces();
            ns.Add(string.Empty, string.Empty);
            using (var text = new StringWriter())
            {
                serializer.Serialize(text, this, ns);
                return text.ToString();
            }
        }

        public static VehicleValueFile FromXml(string xml)
        {
            var serializer = new XmlSerializer(typeof(VehicleValueFile));
            using (var reader = XmlReader.Create(new StringReader(xml ?? string.Empty), new XmlReaderSettings { IgnoreComments = true }))
            {
                return (VehicleValueFile)serializer.Deserialize(reader);
            }
        }

        public void Save(string path, string headerComment = null)
        {
            var serializer = new XmlSerializer(typeof(VehicleValueFile));
            var settings = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) };
            string tmp = path + ".tmp";
            using (var writer = XmlWriter.Create(tmp, settings))
            {
                if (!string.IsNullOrEmpty(headerComment))
                {
                    writer.WriteComment(" " + headerComment.Replace("--", "-") + " ");
                }

                var ns = new XmlSerializerNamespaces();
                ns.Add(string.Empty, string.Empty);
                serializer.Serialize(writer, this, ns);
            }

            if (File.Exists(path))
            {
                File.Delete(path);
            }

            File.Move(tmp, path);
        }
    }

    public class VehicleValueEntry
    {
        /// <summary>Prefab name, e.g. "Bus01".</summary>
        [XmlAttribute("name")]
        public string Name;

        /// <summary>Maximum speed in km/h (cars, bicycles, trains, ships, helicopters).</summary>
        public float MaxSpeed;
        [XmlIgnore] public bool MaxSpeedSpecified;

        public float Acceleration;
        [XmlIgnore] public bool AccelerationSpecified;

        public float Braking;
        [XmlIgnore] public bool BrakingSpecified;

        /// <summary>
        /// Passengers (public transport, taxi, private car), cargo units (trucks, cargo trains/ships/planes), or what a service
        /// vehicle carries: garbage, mail, extinguishing water, arrested people, maintenance or field work per trip.
        /// </summary>
        public int Capacity;
        [XmlIgnore] public bool CapacitySpecified;

        /// <summary>Spawn probability 0-100 of private cars and bicycles (PersonalCarData).</summary>
        public int Probability;
        [XmlIgnore] public bool ProbabilitySpecified;

        /// <summary>false = the game never picks this vehicle (AVO "Allow this vehicle to spawn"). Works for all vehicle types.</summary>
        public bool Spawn;
        [XmlIgnore] public bool SpawnSpecified;

        /// <summary>Turning in degrees per second at walking pace / at maximum speed (cars, trains, ships).</summary>
        public float TurningSlow;
        [XmlIgnore] public bool TurningSlowSpecified;

        public float TurningFast;
        [XmlIgnore] public bool TurningFastSpecified;

        /// <summary>Suspension stiffness in % of vanilla (higher = the body moves less).</summary>
        public float Springs;
        [XmlIgnore] public bool SpringsSpecified;

        /// <summary>Damping in % of vanilla (higher = swaying stops sooner).</summary>
        public float Dampers;
        [XmlIgnore] public bool DampersSpecified;

        /// <summary>Sideways lean in curves in % of vanilla.</summary>
        public float Lean;
        [XmlIgnore] public bool LeanSpecified;

        /// <summary>Nodding when accelerating / braking in % of vanilla.</summary>
        public float Nod;
        [XmlIgnore] public bool NodSpecified;

        /// <summary>Road wear in % of vanilla.</summary>
        public float RoadWear;
        [XmlIgnore] public bool RoadWearSpecified;

        /// <summary>Noise pollution in % of vanilla.</summary>
        public float Noise;
        [XmlIgnore] public bool NoiseSpecified;

        /// <summary>Air pollution in % of vanilla.</summary>
        public float AirPollution;
        [XmlIgnore] public bool AirPollutionSpecified;

        /// <summary>Small, Medium or Large. Large vehicles obey heavy traffic bans. Not for vehicles their depot picks by size.</summary>
        public string SizeClass;

        /// <summary>Goods a truck or trailer may carry, e.g. "Wood, Timber" (complete list, replaces the vanilla list).</summary>
        public string Goods;

        /// <summary>
        /// Colour sets, each "RRGGBBAA RRGGBBAA RRGGBBAA" (three channels; the alpha is a material value of the game, not transparency).
        /// Replaces the game's list; every vehicle in the city picks one set at random.
        /// </summary>
        [XmlArray("Colors")]
        [XmlArrayItem("Set")]
        public List<string> Colors;

        /// <summary>No empty "Colors" element in the file (XmlSerializer looks for this method).</summary>
        public bool ShouldSerializeColors() => Colors != null && Colors.Count > 0;

        /// <summary>true = the colours above also replace the line or company colour (public transport lines lose their colour).</summary>
        public bool OwnLineColor;
        [XmlIgnore] public bool OwnLineColorSpecified;

        public VehicleValueEntry Copy() => (VehicleValueEntry)MemberwiseClone();

        public bool IsEmpty => !(MaxSpeedSpecified || AccelerationSpecified || BrakingSpecified || CapacitySpecified || ProbabilitySpecified || SpawnSpecified
            || TurningSlowSpecified || TurningFastSpecified || SpringsSpecified || DampersSpecified || LeanSpecified || NodSpecified || RoadWearSpecified || NoiseSpecified || AirPollutionSpecified
            || !string.IsNullOrWhiteSpace(SizeClass) || !string.IsNullOrWhiteSpace(Goods) || (Colors != null && Colors.Count > 0) || (OwnLineColorSpecified && OwnLineColor));
    }
}
