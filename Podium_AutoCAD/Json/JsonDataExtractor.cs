using Autodesk.AutoCAD.DatabaseServices;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Commands;
using Podium_AutoCAD.Data;
using Podium_AutoCAD.Filters;
using Podium_AutoCAD.Mappers;

namespace Podium_AutoCAD.Json
{
    public class JsonDataExtractor
    {
        //public static IEnumerable<IDrawableData> GetMappedData(JObject data, ElementFilter filter)
        public static IEnumerable<IDrawableData> GetMappedData(JObject data)
        {
            if (data == null)
            {
                return new List<IDrawableData>();
            }

            //Database db = HostApplicationServices.WorkingDatabase;
            //HashSet<string> existingIds = AcadFilterHelpers.GetExistingElementIds(db);

            try
            {
                ILookup<string, JObject?> relationshipsByTargetId = null;
                if (data.TryGetValue("relationships", out JToken? relationshipsToken) && relationshipsToken != null && relationshipsToken.Type == JTokenType.Array)
                {
                    JArray relationshipsArray = (JArray)relationshipsToken;

                    relationshipsByTargetId = relationshipsArray.OfType<JObject>()
                         .ToLookup(r => r.Value<string>("targetId"));
                }

                if (data.TryGetValue("elements", out JToken elementsToken) && elementsToken.Type == JTokenType.Array)
                {
                    JArray elementsArray = (JArray)elementsToken;
                    var finalDrawableDataList = new List<IDrawableData>();

                    foreach (JObject element in elementsArray.OfType<JObject>())
                    {
                        string elementId = element.SelectToken("id")?.Value<string>();
                        //if (string.IsNullOrEmpty(elementId) || existingIds.Contains(elementId))
                        //{
                        //    continue;
                        //}

                        //if (!filter(element))
                        //{
                        //    continue;
                        //}

                        // Determine geometry type
                        string geomType = element.SelectToken("geometry.primary.type")?.Value<string>();
                        if (string.IsNullOrEmpty(geomType))
                        {
                            continue;
                        }

                        // Deal with polyline3d
                        if (geomType.Equals("polyline3d", StringComparison.OrdinalIgnoreCase))
                        {
                            DetailedPolyline3dData mappedData = GeometryMapper.MapDetailedPolylineExtrusion(data, element, relationshipsByTargetId);
                            if (mappedData != null)
                            {
                                finalDrawableDataList.Add(mappedData);
                            }
                        }

                        // Deal with extrusion2d
                        else if (geomType.Equals("extrusion2d", StringComparison.OrdinalIgnoreCase))
                        {
                            DetailedExtrusionData mappedData = GeometryMapper.MapDetailedExtrusion(data, element, relationshipsByTargetId);

                            if (mappedData != null)
                            {
                                finalDrawableDataList.Add(mappedData);
                            }
                        }

                        // Deal with extrusion3dAlongPolyline
                        else if (geomType.Equals("extrusion3dAlongPolyline", StringComparison.OrdinalIgnoreCase))
                        {
                            DetailedExtrusion3dAlongPolylineData mappedData = GeometryMapper.MapDetailedExtrusion3dAlongPolyline(data, element, relationshipsByTargetId);

                            if (mappedData != null)
                            {
                                finalDrawableDataList.Add(mappedData);
                            }
                        }

                        // Deal with facetedBrep
                        else if (geomType.Equals("facetedBrep", StringComparison.OrdinalIgnoreCase))
                        {
                            DetailedExtrusionFacetedBrepData mappedData = GeometryMapper.MapDetailedExtrusionFacetedBrep(data, element, relationshipsByTargetId);

                            if (mappedData != null)
                            {
                                finalDrawableDataList.Add(mappedData);
                            }
                        }

                        // Deal with arc2ds
                        else if (geomType.Equals("extrusion", StringComparison.OrdinalIgnoreCase))
                        {
                            string linearProfileType = element.SelectToken("geometry.linearSectionProfile.type")?.Value<string>();
                            if (string.IsNullOrEmpty(linearProfileType) || linearProfileType != "arc2d")
                            {
                                continue;
                            }

                            DetailedArc2dData mappedData = GeometryMapper.MapDetailedArc2dData(data, element, relationshipsByTargetId);

                            if (mappedData != null)
                            {
                                finalDrawableDataList.Add(mappedData);
                            }
                        }

                        // Deal with sweptDisk
                        else if (geomType.Equals("sweptDisk", StringComparison.OrdinalIgnoreCase))
                        {
                            DetailedSweptDiscData mappedData = GeometryMapper.MapDetailedSweptDiscData(data, element, relationshipsByTargetId);

                            if (mappedData != null)
                            {
                                finalDrawableDataList.Add(mappedData);
                            }
                        }

                        // Deal with geometryCollection
                        else if (geomType.Equals("geometryCollection", StringComparison.OrdinalIgnoreCase))
                        {
                            JObject templates = element.SelectToken("geometry.primary.value.templates") as JObject;
                            if (templates == null)
                            {
                                continue;
                            }

                            foreach (var templatePair in templates)
                            {
                                JObject templateDefinition = templatePair.Value as JObject;
                                if (templateDefinition == null) continue;
                                string geometryType = templateDefinition.Value<string>("type");

                                string templateId = templatePair.Key;
                                string combinedElementId = elementId + "-" + templateId;
                                //if (existingIds.Contains(combinedElementId))
                                //{
                                //    continue;
                                //}

                                switch (geometryType)
                                {
                                    case "sweptDisk":
                                        DetailedSweptDiscData mappedSweptDiscData = GeometryMapper.MapTemplateSweptDiscData(data, element, templateDefinition, templateId, relationshipsByTargetId);

                                        if (mappedSweptDiscData != null)
                                        {
                                            finalDrawableDataList.Add(mappedSweptDiscData);
                                        }

                                        break;

                                    case "extrusion3dAlongPolyline":
                                        DetailedExtrusion3dAlongPolylineData mappedExtrusion3dAlongPolylineData = GeometryMapper.MapTemplateExtrusion3dAlongPolyline(data, element, templateDefinition, templateId, relationshipsByTargetId);

                                        if (mappedExtrusion3dAlongPolylineData != null)
                                        {
                                            finalDrawableDataList.Add(mappedExtrusion3dAlongPolylineData);
                                        }

                                        break;

                                    default:
                                        break;
                                }
                            }
                        }

                    }
                    return finalDrawableDataList;
                }
            }
            catch (Exception)
            {
            }

            return new List<IDrawableData>();
        }

        public static (List<string> parentIds, List<JToken> placementData) GetPlacementData(
            JObject data,
            string startId,
            ILookup<string, JObject> relationshipsByTargetId,
            int depth = 10
        )
        {
            var parentIds = new List<string>();
            var placementData = new List<JToken>();
            bool prototypeFound = false;
            string currentId = startId;

            JArray elements = data.SelectToken("elements") as JArray ?? new JArray();

            for (int i = 0; i < depth; i++)
            {
                if (relationshipsByTargetId == null)
                {
                    break;
                }
                IEnumerable<JObject> parentsOfType = relationshipsByTargetId[currentId]
                    .Where(r => r != null &&
                                r.Value<string>("type") != null &&
                                r.Value<string>("type") == "isDecomposedBy");

                JObject? rel = null;

                rel = parentsOfType.FirstOrDefault(r => r != null && r.SelectToken("dynamicFacets.placement.value") != null);

                if (rel == null)
                {
                    rel = parentsOfType.FirstOrDefault();
                }

                if (rel != null)
                {
                    string? sourceId = rel.Value<string>("sourceId");

                    JObject? sourceElement = elements
                        .OfType<JObject>()
                        .FirstOrDefault(el => el.Value<string>("id") == sourceId);

                    if (sourceId != null && sourceElement != null && sourceElement.ContainsKey("prototype"))
                    {
                        prototypeFound = true;
                        parentIds.Add(sourceId);
                        break;
                    }

                    if (sourceId != null)
                    {
                        parentIds.Add(sourceId);
                        currentId = sourceId;
                    }

                    JToken? placement = rel.SelectToken("dynamicFacets.placement.value");

                    if (placement != null)
                    {
                        placementData.Add(placement);
                    }
                }
                else
                {
                    break;
                }
            }
            placementData.Reverse();

            if (prototypeFound)
            {
                placementData.Clear();
            }

            return (parentIds, placementData);
        }

        public static JArray? GetPolylineCoords(JObject polyElement)
        {
            if (polyElement == null) return null;

            JToken? valueToken = polyElement.SelectToken("geometry.primary.value");

            if (valueToken != null && valueToken.Type == JTokenType.Array)
            {
                return (JArray)valueToken;
            }
            return null;
        }
    }
}
