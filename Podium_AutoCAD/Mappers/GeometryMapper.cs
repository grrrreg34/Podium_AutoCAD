using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Data;
using Podium_AutoCAD.Utils;
using Podium_AutoCAD.Filters;
using Podium_AutoCAD.Json;

namespace Podium_AutoCAD.Mappers
{
    internal class GeometryMapper
    {
        public static DetailedPolyline3dData MapDetailedPolylineExtrusion(
            JObject data,
            JObject element,
            ILookup<string, JObject> relationshipsByTargetId)
        {
            string? elementId = element.SelectToken("id")?.Value<string>();
            if (string.IsNullOrEmpty(elementId)) return null;

            var (parentIds, placementDataList) = JsonDataExtractor.GetPlacementData(
                data,
                elementId,
                relationshipsByTargetId
            );

            JArray? coordinates = JsonDataExtractor.GetPolylineCoords(element);
            if (coordinates == null) return null;

            var mappedData = new DetailedPolyline3dData
            {
                Id = elementId!,
                Type = element.SelectToken("type")?.Value<string>() ?? string.Empty,
                Nature = element.SelectToken("nature")?.Value<string>() ?? string.Empty,
                Name = element.SelectToken("name")?.Value<string>() ?? string.Empty,
                Coordinates = coordinates,                                   
                Color = element.SelectToken("geometry.primary.style.value.color")?.Value<string>() ?? string.Empty,
                ParentIds = parentIds,
                PlacementDataList = placementDataList
            };

            return mappedData;
        }

        public static DetailedExtrusionData MapDetailedExtrusion(
            JObject? data,
            JObject? element,
            ILookup<string, JObject> relationshipsByTargetId
        )
        {
            try
            {
                string? type = element.Value<string>("type");
                string? elementId = element.Value<string>("id");
                string? nature = element.Value<string>("nature") ?? "-";

                //if (type != "distributionElement" && type != "corridor")
                //{
                //    if (FilterHelpers.ExcludePrototypeElements(element) && type != "corridor")
                //    {
                //        return null;
                //    }
                //}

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
                JToken? outerLoop = element.SelectToken("geometry.primary.value.profile.outerLoop");

                JToken colorToken = element.SelectToken("geometry.primary.style.value.color");
                string colorHex = ColorHelper.JTokenToHexString(colorToken);

                return new DetailedExtrusionData
                {
                    Id = elementId,
                    Type = type,
                    Nature = nature,
                    Name = name,
                    OuterLoop = outerLoop ?? new JObject(),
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

        public static DetailedExtrusion3dAlongPolylineData MapDetailedExtrusion3dAlongPolyline(
            JObject? data,
            JObject? element,
            ILookup<string, JObject> relationshipsByTargetId
        )
        {
            try
            {
                string? type = element.Value<string>("type");
                string? elementId = element.Value<string>("id");
                string? nature = element.Value<string>("nature") ?? "-";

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
                JToken? outerLoop = element.SelectToken("geometry.primary.value.profile.outerLoop");
                JToken? extrusionPath = element.SelectToken("geometry.primary.value.extrusionPath");

                JToken colorToken = element.SelectToken("geometry.primary.style.value.color");
                string colorHex = ColorHelper.JTokenToHexString(colorToken);

                return new DetailedExtrusion3dAlongPolylineData
                {
                    Id = elementId,
                    Type = type,
                    Nature = nature,
                    Name = name,
                    OuterLoop = outerLoop ?? new JObject(),
                    ExtrusionPath = extrusionPath ?? new JObject(),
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

        public static DetailedExtrusion3dAlongPolylineData MapTemplateExtrusion3dAlongPolyline(
            JObject? data,
            JObject? element,
            JObject? templateDefinition,
            string templateId,
            ILookup<string, JObject> relationshipsByTargetId
        )
        {
            try
            {
                string? type = element.Value<string>("type");
                string? elementId = element.Value<string>("id");
                string? nature = element.Value<string>("nature") ?? "-";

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

                //if (depth == 0.0)
                //{
                //    return null;
                //}

                string name = element.Value<string>("name") ?? "-";
                string productVariant = element.SelectToken("dynamicFacets.productVariantID")?.Value<string>() ?? "";
                JToken? outerLoop = templateDefinition.SelectToken("value.profile.outerLoop");
                JToken? extrusionPath = templateDefinition.SelectToken("value.extrusionPath");

                JToken colorToken = element.SelectToken("geometry.primary.style.value.color");
                string colorHex = ColorHelper.JTokenToHexString(colorToken);

                return new DetailedExtrusion3dAlongPolylineData
                {
                    Id = elementId,
                    Type = type,
                    Nature = nature,
                    Name = name + "-" + templateId,
                    OuterLoop = outerLoop ?? new JObject(),
                    ExtrusionPath = extrusionPath ?? new JObject(),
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

        public static DetailedExtrusionFacetedBrepData MapDetailedExtrusionFacetedBrep(
            JObject? data,
            JObject? element,
            ILookup<string, JObject> relationshipsByTargetId
        )
        {
            try
            {
                string? type = element.Value<string>("type");
                string? elementId = element.Value<string>("id");
                string? nature = element.Value<string>("nature") ?? "-";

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
                JToken? outerLoop = element.SelectToken("geometry.primary.value.profile.outerLoop");
                JToken? faces = element.SelectToken("geometry.primary.value.faces");

                JToken colorToken = element.SelectToken("geometry.primary.style.value.color");
                string colorHex = ColorHelper.JTokenToHexString(colorToken);

                return new DetailedExtrusionFacetedBrepData
                {
                    Id = elementId,
                    Type = type,
                    Nature = nature,
                    Name = name,
                    Faces = faces ?? new JObject(),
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

        public static DetailedArc2dData MapDetailedArc2dData(
            JObject? data,
            JObject? element,
            ILookup<string, JObject> relationshipsByTargetId
        )
        {
            try
            {
                string? type = element.Value<string>("type");
                string? elementId = element.Value<string>("id");
                string? nature = element.Value<string>("nature") ?? "-";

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
                JToken? center = element.SelectToken("geometry.primary.value.profile.outerLoop.value[0].value.centerPoint");
                double radius = element.SelectToken("geometry.primary.value.profile.outerLoop.value[0].value.radius")?.Value<double>() ?? 0.0;

                JToken colorToken = element.SelectToken("geometry.primary.style.value.color");
                string colorHex = ColorHelper.JTokenToHexString(colorToken);

                return new DetailedArc2dData
                {
                    Id = elementId,
                    Type = type,
                    Nature = nature,
                    Name = name,
                    Center = center ?? new JObject(),
                    Radius = radius,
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

        public static DetailedSweptDiscData MapDetailedSweptDiscData(
            JObject? data,
            JObject? element,
            ILookup<string, JObject> relationshipsByTargetId
        )
        {
            try
            {
                string? type = element.Value<string>("type");
                string? elementId = element.Value<string>("id");
                string? nature = element.Value<string>("nature") ?? "-";

                var (parentIds, placementDataList) = JsonDataExtractor.GetPlacementData(
                    data,
                    elementId,
                    relationshipsByTargetId
                );

                if (placementDataList.Count == 0)
                {
                    return null;
                }

                string name = element.Value<string>("name") ?? "-";
                string productVariant = element.SelectToken("dynamicFacets.productVariantID")?.Value<string>() ?? "";
                JToken? startPoint = element.SelectToken("geometry.primary.value.directrix.value[0]");
                JToken? endPoint = element.SelectToken("geometry.primary.value.directrix.value[1]");
                double radius = element.SelectToken("geometry.primary.value.radius")?.Value<double>() ?? 0.0;

                JToken colorToken = element.SelectToken("geometry.primary.style.value.color");
                string colorHex = ColorHelper.JTokenToHexString(colorToken);

                return new DetailedSweptDiscData
                {
                    Id = elementId,
                    Type = type,
                    Nature = nature,
                    Name = name,
                    StartPoint = startPoint ?? new JObject(),
                    EndPoint = endPoint ?? new JObject(),
                    Radius = radius,
                    Color = colorHex,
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

        public static DetailedSweptDiscData MapTemplateSweptDiscData(
        JObject? data,
        JObject? element,
        JObject? templateDefinition,
        string templateId,
        ILookup<string, JObject> relationshipsByTargetId
        )
        {
            try
            {
                string? type = element.Value<string>("type");
                string? elementId = element.Value<string>("id");
                string? nature = element.Value<string>("nature") ?? "-";

                var (parentIds, placementDataList) = JsonDataExtractor.GetPlacementData(
                    data,
                    elementId,
                    relationshipsByTargetId
                );

                if (placementDataList.Count == 0)
                {
                    return null;
                }

                string name = element.Value<string>("name") ?? "-";
                string productVariant = element.SelectToken("dynamicFacets.productVariantID")?.Value<string>() ?? "";
                JToken? startPoint = templateDefinition.SelectToken("value.directrix.value[0]");
                JToken? endPoint = templateDefinition.SelectToken("value.directrix.value[1]");
                double radius = templateDefinition.SelectToken("value.radius") ?.Value<double>() ?? 0.0;

                JToken colorToken = element.SelectToken("geometry.primary.style.value.color");
                string colorHex = ColorHelper.JTokenToHexString(colorToken);

                return new DetailedSweptDiscData
                {
                    Id = elementId,
                    Type = type,
                    Nature = nature,
                    Name = name + "-" + templateId,
                    StartPoint = startPoint ?? new JObject(),
                    EndPoint = endPoint ?? new JObject(),
                    Radius = radius,
                    Color = colorHex,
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
    }
}