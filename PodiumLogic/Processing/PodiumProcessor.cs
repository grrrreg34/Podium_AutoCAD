using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using PodiumLogic.Data;
using PodiumLogic.Utils;
using PodiumLogic.Mappers;

namespace PodiumLogic.Processing
{
    public static class PodiumProcessor
    {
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