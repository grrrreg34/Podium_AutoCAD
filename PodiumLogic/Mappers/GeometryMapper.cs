using Newtonsoft.Json.Linq;
using PodiumLogic.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PodiumLogic.Utils;

namespace PodiumLogic.Mappers
{
    internal class GeometryMapper
    {
        public static DetailedExtrusionData MapDetailedExtrusion(JObject data, JObject element)
        {
            try
            {
                string type = element.Value<string>("type");
                string elementId = element.Value<string>("id");

                if (type != "distributionElement" && type != "corridor")
                {
                    if (GeometryFilter.ExcludePrototypeElements(element) && type != "corridor")
                    {
                        return null;
                    }
                }

                if (type == "distributionZone")
                {
                    return null;
                }

                var (parentIds, placementDataList) = JsonDataExtractor.GetPlacementData(data, elementId);

                if (placementDataList.Count == 0)
                {
                    return null;
                }

                double depth = element.SelectToken("geometry.primary.value.depth")?.Value<double>() ?? 0.0;

                if (depth == 0.0)
                {
                    return null;
                }

                string name = element.Value<string>("name") ?? "-";
                string productVariant = element.SelectToken("dynamicFacets.productVariantID")?.Value<string>() ?? "";
                JToken outerLoop = element.SelectToken("geometry.primary.value.profile.outerLoop");

                JToken colorToken = element.SelectToken("geometry.primary.style.value.color");
                string colorHex;
                if (colorToken != null && colorToken.Type == JTokenType.Array)
                {
                    JArray colorArray = (JArray)colorToken;

                    if (colorArray.Count >= 3)
                    {
                        double r = colorArray[0].Value<double>();
                        double g = colorArray[1].Value<double>();
                        double b = colorArray[2].Value<double>();

                        int rInt = (int)Math.Round(r * 255.0);
                        int gInt = (int)Math.Round(g * 255.0);
                        int bInt = (int)Math.Round(b * 255.0);

                        colorHex = $"{rInt:X2}{gInt:X2}{bInt:X2}";
                    }
                    else
                    {
                        colorHex = "000000";
                    }
                }
                else
                {
                    colorHex = "000000";
                }


                return new DetailedExtrusionData
                {
                    Id = elementId,
                    Type = type,
                    Nature = element.Value<string>("nature") ?? "-",
                    Name = name,
                    OuterLoop = outerLoop,
                    Color = colorHex,
                    Depth = depth,
                    ProductVariant = productVariant,

                    ParentIds = parentIds,
                    PlacementDataList = placementDataList
                };
            }
            catch
            {
                return null;
            }
        }
    }
}
