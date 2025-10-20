using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PodiumLogic.Utils
{
    internal class JsonDataExtractor
    {
        public static (List<string> parentIds, List<JToken> placementData) GetPlacementData(JObject data, string startId, int depth = 15)
        {
            var parentIds = new List<string>();
            var placementData = new List<JToken>();
            bool prototypeFound = false;
            string currentId = startId;

            JArray relationships = data.SelectToken("relationships") as JArray ?? new JArray();
            JArray elements = data.SelectToken("elements") as JArray ?? new JArray();

            for (int i = 0; i < depth; i++)
            {
                bool foundRelationship = false;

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
