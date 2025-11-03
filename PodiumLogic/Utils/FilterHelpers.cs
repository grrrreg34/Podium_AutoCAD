using Newtonsoft.Json.Linq;
using PodiumLogic.Constants;
using PodiumLogic.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace PodiumLogic.Utils
{
    public class FilterHelpers
    {
        private static readonly List<string> ExcludedElementTypes = new List<string>
        {
            "Zone",
            "Room",
            "Podium",
            "Basement",
            "buildingSection",
            "cluster",
            "core",
            "flooring"
        };

        public static bool IsTypeExcluded(string type)
        {
            return ExcludedElementTypes.Contains(type, StringComparer.OrdinalIgnoreCase);
        }

        public static bool SolidCreationFilter(IDrawableData item)
        {
            if (item is not DetailedExtrusionData extrusionData)
            {
                return false;
            }

            //if (extrusionData.OriginalJObject == null) return true;

            string type = extrusionData.Type;
            string nature = extrusionData.Nature;
            string name = extrusionData.Name;
            JObject element = extrusionData.OriginalJObject;

            if (nature != "spatial" & nature != "structural" & nature != "services")
            {
                return false;
            }

            if (name.Contains("Ramp Storey"))
            {
                return false;
            }

            if (IsTypeExcluded(type))
            {
                return false;
            }

            return true;
        }

        public static bool TrackingFilter(IDrawableData item)
        {
            if (item is DetailedPolyline3dData)
            {
                return true;
            }

            if (item is not DetailedExtrusionData extrusionData)
            {
                return false;
            }

            bool matchesTypeFilter = extrusionData.Type != null &&
                                 extrusionData.Type.Equals("buildingSection", StringComparison.OrdinalIgnoreCase);

            return matchesTypeFilter;
        }

        public static bool ExcludePrototypeElements(JObject element)
        {
            string type = element.Value<string>("type");
            string nature = element.Value<string>("nature");

            if (!element.ContainsKey("prototype"))
            {
                string name = element.Value<string>("name")?.ToLower();
                if (!string.IsNullOrEmpty(name) && name.Contains("prototype"))
                {
                    return true;
                }

                return false;
            }

            if (element.ContainsKey("prototype"))
            {
                JToken prototypeToken = element["prototype"];

                if (prototypeToken.Type == JTokenType.Boolean && prototypeToken.Value<bool>())
                {
                    return true;
                }
                if (prototypeToken.Type == JTokenType.Object)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
