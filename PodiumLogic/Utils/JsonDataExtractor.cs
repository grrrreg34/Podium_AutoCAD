using Autodesk.AutoCAD.DatabaseServices;
using Newtonsoft.Json.Linq;
using PodiumLogic.Data;
using PodiumLogic.Mappers;
using PodiumLogic.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PodiumLogic.Utils
{
    public class JsonDataExtractor
    {
        public static IEnumerable<IDrawableData> GetMappedData(string filePath)
        {
            Database db = HostApplicationServices.WorkingDatabase;
            HashSet<string> existingIds = FilterHelpers.GetExistingElementIds(db);

            if (!File.Exists(filePath))
            {
                return new List<IDrawableData>();
            }

            try
            {
                // Read and parse the JSON file
                string jsonContent = File.ReadAllText(filePath);
                JObject data = JObject.Parse(jsonContent);

                // Build a lookup for relationships by targetId
                ILookup<string, JObject> relationshipsByTargetId = null;
                if (data.TryGetValue("relationships", out JToken relationshipsToken) && relationshipsToken.Type == JTokenType.Array)
                {
                    JArray relationshipsArray = (JArray)relationshipsToken;

                    relationshipsByTargetId = relationshipsArray.OfType<JObject>()
                        .ToLookup(r => r.Value<string>("targetId"));
                }

                // Process each element
                if (data.TryGetValue("elements", out JToken elementsToken) && elementsToken.Type == JTokenType.Array)
                {
                    JArray elementsArray = (JArray)elementsToken;
                    var finalDrawableDataList = new List<IDrawableData>();

                    foreach (JObject element in elementsArray.OfType<JObject>())
                    {
                        string elementId = element.SelectToken("id")?.Value<string>();
                        if (string.IsNullOrEmpty(elementId) || existingIds.Contains(elementId))
                        {
                            continue;
                        }
                        // Determine geometry type
                        string geomType = element.SelectToken("geometry.primary.type")?.Value<string>();
                        if (string.IsNullOrEmpty(geomType))
                        {
                            continue;
                        }
                        // Deal with extrusion2d
                        if (geomType.Equals("extrusion2d", StringComparison.OrdinalIgnoreCase))
                        {
                            DetailedExtrusionData mappedData = GeometryMapper.MapDetailedExtrusion(data, element, relationshipsByTargetId);

                            if (mappedData != null)
                            {
                                finalDrawableDataList.Add(mappedData);
                            }
                        }
                        // Deal with polyline3d
                        else if (geomType.Equals("polyline3d", StringComparison.OrdinalIgnoreCase))
                        {
                            DetailedPolyline3dData mappedData = GeometryMapper.MapDetailedPolylineExtrusion(data, element, relationshipsByTargetId);
                            if (mappedData != null)
                            {
                                finalDrawableDataList.Add(mappedData);
                            }
                        }
                    }
                    return finalDrawableDataList;
                }
            }
            catch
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

                JObject rel = null;

                rel = parentsOfType.FirstOrDefault(r => r != null && r.SelectToken("dynamicFacets.placement.value") != null);

                if (rel == null)
                {
                    rel = parentsOfType.FirstOrDefault();
                }

                if (rel != null)
                {
                    string sourceId = rel.Value<string>("sourceId");

                    JObject sourceElement = elements
                        .OfType<JObject>()
                        .FirstOrDefault(el => el.Value<string>("id") == sourceId);

                    if (sourceElement != null && sourceElement.ContainsKey("prototype"))
                    {
                        prototypeFound = true;
                        parentIds.Add(sourceId);
                        break;
                    }

                    parentIds.Add(sourceId);

                    JToken placement = rel.SelectToken("dynamicFacets.placement.value");

                    if (placement != null)
                    {
                        placementData.Add(placement);
                    }

                    currentId = sourceId;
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

        public static JArray GetPolylineCoords(JObject polyElement)
        {
            if (polyElement == null) return null;

            JToken valueToken = polyElement.SelectToken("geometry.primary.value");

            if (valueToken != null && valueToken.Type == JTokenType.Array)
            {
                return (JArray)valueToken;
            }
            return null;
        }
    }
}
