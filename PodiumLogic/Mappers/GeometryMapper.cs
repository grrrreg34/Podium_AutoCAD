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
        public static DetailedExtrusionData MapDetailedExtrusion(
            JObject data,
            JObject element,
            ILookup<string, JObject> relationshipsByTargetId
        )
        {
            try
            {
                string type = element.Value<string>("type");
                string elementId = element.Value<string>("id");

                if (type != "distributionElement" && type != "corridor")
                {
                    if (FilterHelpers.ExcludePrototypeElements(element) && type != "corridor")
                    {
                        return null;
                    }
                }

                if (type == "distributionZone")
                {
                    return null;
                }

                var (parentIds, placementDataList) = JsonDataExtractor.GetPlacementData(
                    data,
                    elementId,
                    relationshipsByTargetId
                );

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
                string colorHex = ColorHelper.JTokenToHexString(colorToken);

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
                    PlacementDataList = placementDataList,
                    OriginalJObject = element
                };
            }
            catch
            {
                return null;
            }
        }

        public static DetailedPolyline3dData MapDetailedPolylineExtrusion(
            JObject data,
            JObject element,
            ILookup<string, JObject> relationshipsByTargetId)
        {
            string elementId = element.SelectToken("id")?.Value<string>();
            if (string.IsNullOrEmpty(elementId)) return null;

            var (parentIds, placementDataList) = JsonDataExtractor.GetPlacementData(
                data,
                elementId,
                relationshipsByTargetId
            );

            JArray coordinates = JsonDataExtractor.GetPolylineCoords(element);
            if (coordinates == null) return null;

            var mappedData = new DetailedPolyline3dData
            {
                Id = elementId,
                Type = element.SelectToken("type")?.Value<string>(),       
                Nature = element.SelectToken("nature")?.Value<string>(),   
                Name = element.SelectToken("name")?.Value<string>(),     
                Coordinates = coordinates,                                   
                                                                          
                ParentIds = parentIds,
                PlacementDataList = placementDataList
            };

            return mappedData;
        }
    }
}