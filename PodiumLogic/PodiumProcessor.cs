using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace PodiumLogic
{
    public class DetailedExtrusionData
    {
        public string Id { get; set; }
        public string Type { get; set; }
        public string Nature { get; set; }
        public string Name { get; set; }
        public JToken OuterLoop { get; set; }
        public string Color { get; set; }
        public List<string> ParentIds { get; set; } = new();
        public List<JToken> PlacementDataList { get; set; } = new List<JToken>();
        public double Depth { get; set; }
        public string ProductVariant { get; set; }
    }

    public static class ColorHelper
    {
        public static Color HexToAcadColor(string hexString)
        {
            if (string.IsNullOrEmpty(hexString) || hexString.Length < 6)
            {
                return Color.FromColorIndex(ColorMethod.ByColor, 256);
            }

            string hex = hexString.TrimStart('#');

            try
            {
                byte r = byte.Parse(hex.Substring(0, 2), NumberStyles.HexNumber);
                byte g = byte.Parse(hex.Substring(2, 2), NumberStyles.HexNumber);
                byte b = byte.Parse(hex.Substring(4, 2), NumberStyles.HexNumber);

                return Color.FromRgb(r, g, b);
            }
            catch (FormatException)
            {
                return Color.FromColorIndex(ColorMethod.ByColor, 256);
            }
        }
    }

    public static class PodiumProcessor
    {
        // ----------------------------------------------------------------------------------------------------------------
        // Placement Data Processing
        // ----------------------------------------------------------------------------------------------------------------

        // Traverse relationships to find parent elements and placement data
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
        
        // Determine if an element should be excluded based on prototype status or other criteria
        public static bool ExcludePrototypeElements(JObject element)
        {
            string type = element.Value<string>("type");

            if (!element.ContainsKey("prototype"))
            {
                if (type == "podium" || type == "basement" || type == "storey" || type == "corridor")
                {
                    return false;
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

        // ----------------------------------------------------------------------------------------------------------------
        // Extrusion Data Processing
        // ----------------------------------------------------------------------------------------------------------------

        // read the file, parse JSON, filter for extrusion2d, map to DetailedExtrusionData
        public static IEnumerable<DetailedExtrusionData> GetMappedExtrusionData(string filePath)
        {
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

                        if (geomType != null && geomType.Equals("extrusion2d", System.StringComparison.OrdinalIgnoreCase))
                        {
                            DetailedExtrusionData mappedData = MapDetailedExtrusion(data, element);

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

        // Map a JObject element to a DetailedExtrusionData object, applying filtering rules
        public static DetailedExtrusionData MapDetailedExtrusion(JObject data, JObject element)
        {
            try
            {
                string type = element.Value<string>("type");
                string elementId = element.Value<string>("id");

                if (type != "distributionElement" && type != "corridor")
                {
                    if (ExcludePrototypeElements(element) && type != "corridor")
                    {
                        return null;
                    }
                }

                if (type == "distributionZone")
                {
                    return null;
                }

                var (parentIds, placementDataList) = GetPlacementData(data, elementId);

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

        // Convert the JSON OUterlLoop array to a list of AutoCAD Point3d
        public static List<Point3d> ConvertOuterLoopToPoints(JToken outerLoopToken)
        {
            var points = new List<Point3d>();

            if (outerLoopToken is JArray outerLoopArray)
            {
                foreach (JObject pointObj in outerLoopArray.OfType<JObject>())
                {
                    double x = pointObj.Value<double>("x");
                    double y = pointObj.Value<double>("y");
                    points.Add(new Point3d(x, y, 0.0));
                }
            }
            return points;
        }

        public static Matrix3d CalculateCompositeMatrix(List<JToken> placementList)
        {
            Matrix3d composedTransform = Matrix3d.Identity;

            foreach (JToken placementToken in placementList)
            {
                if (placementToken is JObject placementData)
                {
                    JObject originObj = placementData.SelectToken("origin") as JObject;
                    Point3d origin = new Point3d(
                        originObj.Value<double>("x"),
                        originObj.Value<double>("y"),
                        originObj.Value<double>("z")
                    );

                    Vector3d xAxis = new Vector3d(
                        placementData.SelectToken("xAxis").Value<double>("x"),
                        placementData.SelectToken("xAxis").Value<double>("y"),
                        placementData.SelectToken("xAxis").Value<double>("z")
                    ).GetNormal();

                    Vector3d yAxis = new Vector3d(
                        placementData.SelectToken("yAxis").Value<double>("x"),
                        placementData.SelectToken("yAxis").Value<double>("y"),
                        placementData.SelectToken("yAxis").Value<double>("z")
                    ).GetNormal();

                    Vector3d zAxis = new Vector3d(
                        placementData.SelectToken("zAxis").Value<double>("x"),
                        placementData.SelectToken("zAxis").Value<double>("y"),
                        placementData.SelectToken("zAxis").Value<double>("z")
                    ).GetNormal();

                    Matrix3d localTransform = Matrix3d.AlignCoordinateSystem(
                        Point3d.Origin,      // From Origin (0,0,0)
                        Vector3d.XAxis,      // From X-Axis (1,0,0)
                        Vector3d.YAxis,      // From Y-Axis (0,1,0)
                        Vector3d.ZAxis,      // From Z-Axis (0,0,1)
                        origin,              // To Origin
                        xAxis,               // To X-Axis
                        yAxis,               // To Y-Axis
                        zAxis                // To Z-Axis
                    );

                    composedTransform = composedTransform * localTransform;
                }
            }

            return composedTransform;
        }
    }
}