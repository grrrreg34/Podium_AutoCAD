using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PodiumLogic.Utils
{
    internal class GeometryFilter
    {
        public static bool ExcludePrototypeElements(JObject element)
        {
            string type = element.Value<string>("type");
            string nature = element.Value<string>("nature");

            if (!element.ContainsKey("prototype"))
            {
                if (type == "podium" || type == "basement" || type == "storey" || type == "corridor")
                {
                    return false;
                }

                if (type == "buildingSection" || nature == "criteria")
                {
                    return true;
                }

                if (element.SelectToken("geometry.primary.style.value.opacity")?.Value<int>() == 0)
                {
                    return true;
                }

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
