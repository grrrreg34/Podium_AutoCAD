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
        public static IEnumerable<DetailedExtrusionData> GetMappedExtrusionData(string filePath)
        {
            Database db = HostApplicationServices.WorkingDatabase;
            HashSet<string> existingIds = GeometryFilter.GetExistingElementIds(db);

            if (!File.Exists(filePath))
            {
                return new List<DetailedExtrusionData>();
            }

            try
            {
                string jsonContent = File.ReadAllText(filePath);
                JObject data = JObject.Parse(jsonContent);

                if (data.TryGetValue("elements", out JToken elementsToken) && elementsToken.Type == JTokenType.Array)
                {
                    JArray elementsArray = (JArray)elementsToken;
                    var finalExtrusionDataList = new List<DetailedExtrusionData>();

                    foreach (JObject element in elementsArray.OfType<JObject>())
                    {
                        string geomType = element.SelectToken("geometry.primary.type")?.Value<string>();

                        string elementId = element.SelectToken("id")?.Value<string>();
                        if (!string.IsNullOrEmpty(elementId))
                        {
                            if (existingIds.Contains(elementId))
                            {
                                continue;
                            }
                        }

                        if (geomType != null && geomType.Equals("extrusion2d", StringComparison.OrdinalIgnoreCase))
                        {
                            DetailedExtrusionData mappedData = GeometryMapper.MapDetailedExtrusion(data, element);

                            if (mappedData != null)
                            {
                                finalExtrusionDataList.Add(mappedData);
                            }
                        }
                    }
                    return finalExtrusionDataList;
                }
            }
            catch
            {
            }

            return new List<DetailedExtrusionData>();
        }
        public static (List<string> parentIds, List<JToken> placementData) GetPlacementData(JObject data, string startId, int depth = 10)
        {
            var parentIds = new List<string>();
            var placementData = new List<JToken>();
            bool prototypeFound = false;
            string currentId = startId;

            JArray relationships = data.SelectToken("relationships") as JArray ?? new JArray();
            JArray elements = data.SelectToken("elements") as JArray ?? new JArray();
            bool foundRelationship = false;

            for (int i = 0; i < depth; i++)
            {
                foreach (JObject rel in relationships.OfType<JObject>())
                {
                    if (rel.Value<string>("targetId") == currentId && rel.Value<string>("type") == "isDecomposedBy")
                    {
                        foundRelationship = true;
                        string sourceId = rel.Value<string>("sourceId");

                        JObject sourceElement = elements
                            .OfType<JObject>()
                            .FirstOrDefault(el => el.Value<string>("id") == sourceId);

                        if (sourceElement != null)
                        {
                            if (sourceElement.ContainsKey("prototype"))
                            {
                                prototypeFound = true;
                                break;
                            }
                        }

                        parentIds.Add(sourceId);

                        JToken placement = rel.SelectToken("dynamicFacets.placement.value");

                        if (placement != null)
                        {
                            placementData.Add(placement);
                            currentId = sourceId;
                            break;
                        }
                        else
                        {
                            currentId = sourceId;
                            break;
                        }
                    }
                }

                if (prototypeFound)
                {
                    break;
                }
                if (!foundRelationship)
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
    }
}
