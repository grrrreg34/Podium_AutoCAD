using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Data;
using System;
using System.Diagnostics.Eventing.Reader;
using System.Text.RegularExpressions;

namespace Podium_AutoCAD.Filters
{
    public class FilterHelpers
    {
        private static readonly List<string> ExcludedElementTypes = new List<string>
        {
            "Zone",
            "Room",
            "Podium",
            "Basement",
            "genericBuilding",
            "buildingSection",
            "cluster",
            "core",
            "flooring"
        };

        public static bool IsTypeExcluded(string type)
        {
            return ExcludedElementTypes.Contains(type, StringComparer.OrdinalIgnoreCase);
        }

        public static bool SolidCreationFilter(JObject element)
        {
            string? type = element.Value<string>("type");
            string? nature = element.Value<string>("nature");
            string? name = element.Value<string>("name");

            if (type == null || nature == null || name == null)
            {
                return false;
            }

            if (nature != "spatial" & nature != "structural" & nature != "services")
            {
                return false;
            }

            string pattern = @"^Ramp Storey\s\d+$";
            if (Regex.IsMatch(name, pattern))
            {
                return false;
            }

            if (name.Contains("Zone"))
            {
                return false;
            }

            if (IsTypeExcluded(type))
            {
                return false;
            }

            return true;
        }

        public static bool StructureCreationFilter(JObject element)
        {
            string? type = element.Value<string>("type");
            string? nature = element.Value<string>("nature");
            string? name = element.Value<string>("name");

            if (type == null || nature == null || name == null)
            {
                return false;
            }

            if ( nature != "structural")
            {
                return false;
            }

            return true;
        }

        public static bool ServicesCreationFilter(JObject element)
        {
            string? type = element.Value<string>("type");
            string? nature = element.Value<string>("nature");
            string? name = element.Value<string>("name");

            if (type == null || nature == null || name == null)
            {
                return false;
            }

            if (nature != "services")
            {
                return false;
            }

            return true;
        }

        public static bool SpatialCreationFilter(JObject element)
        {
            string? type = element.Value<string>("type");
            string? nature = element.Value<string>("nature");
            string? name = element.Value<string>("name");

            if (type == null || nature == null || name == null)
            {
                return false;
            }

            if (nature != "spatial")
            {
                return false;
            }

            string pattern = @"^Ramp Storey\s\d+$";
            if (Regex.IsMatch(name, pattern))
            {
                return false;
            }

            if (name.Contains("Zone"))
            {
                return false;
            }

            if (IsTypeExcluded(type))
            {
                return false;
            }

            return true;
        }

        public static bool TrackingFilter(JObject element)
        {
            string? type = element.Value<string>("type");

            if (string.IsNullOrEmpty(type))
            {
                return false;
            }

            if (type.Equals("buildingSection", StringComparison.OrdinalIgnoreCase) ||
                type.Equals("podium", StringComparison.OrdinalIgnoreCase) ||
                type.Equals("basement", StringComparison.OrdinalIgnoreCase) ||
                type.Equals("genericBuilding", StringComparison.OrdinalIgnoreCase) ||
                type.Equals("site", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            return false;
        }

        public static bool ExcludePrototypeElements(JObject element)
        {
            string? type = element.Value<string>("type");
            string? nature = element.Value<string>("nature");

            if (!element.ContainsKey("prototype"))
            {
                string? name = element.Value<string>("name")?.ToLower();
                if (!string.IsNullOrEmpty(name) && name.Contains("prototype"))
                {
                    return true;
                }

                return false;
            }

            if (element.ContainsKey("prototype"))
            {
                JToken? prototypeToken = element.TryGetValue("prototype", out var token) ? token : null;

                if (prototypeToken != null)
                {
                    if (prototypeToken.Type == JTokenType.Boolean && prototypeToken.Value<bool>())
                    {
                        return true;
                    }
                    if (prototypeToken.Type == JTokenType.Object)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
