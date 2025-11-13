using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Data;
using System.Security.Cryptography;
using System.Text;

namespace Podium_AutoCAD.Utils
{
    public class GeometryHelpers
    {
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

        public static List<Point3d> ConvertPathTo3DPoints(JToken pathToken)
        {
            var points = new List<Point3d>();

            if (pathToken is JArray pathArray)
            {
                foreach (JObject pointObj in pathArray.OfType<JObject>())
                {
                    double x = pointObj.Value<double>("x");
                    double y = pointObj.Value<double>("y");

                    double z = pointObj.Value<double?>("z") ?? 0.0;

                    points.Add(new Point3d(x, y, z));
                }
            }
            return points;
        }

        public static Point3d ConvertJTokenToPoint3d(JToken pointToken)
        {
            if (pointToken is JObject obj)
            {
                double x = obj.Value<double>("x");
                double y = obj.Value<double>("y");
                double z = obj.Value<double?>("z") ?? 0.0;
                return new Point3d(x, y, z);
            }
            return Point3d.Origin;
        }

        public static List<Point3d> ConvertFacePoints(JToken faceOuterLoop)
        {
            var points = new List<Point3d>();

            if (faceOuterLoop is JArray array)
            {
                foreach (JObject pointObj in array.OfType<JObject>())
                {
                    double x = pointObj.Value<double>("x");
                    double y = pointObj.Value<double>("y");
                    double z = pointObj.Value<double?>("z") ?? 0.0;

                    points.Add(new Point3d(x, y, z));
                }
            }
            return points;
        }

        public static PolyFaceData ConvertFacesToPolyFaceData(JToken facesToken)
        {
            var data = new PolyFaceData();
            var vertexMap = new Dictionary<Point3d, int>();
            int vertexCounter = 1;

            if (facesToken is JArray facesArray)
            {
                foreach (JObject faceObj in facesArray.OfType<JObject>())
                {
                    JToken outerLoopToken = faceObj["outerLoop"];
                    if (outerLoopToken == null) continue;

                    List<Point3d> facePoints = GeometryHelpers.ConvertFacePoints(outerLoopToken);
                    var faceIndices = new List<int>();

                    foreach (Point3d pt in facePoints)
                    {
                        if (!vertexMap.ContainsKey(pt))
                        {
                            vertexMap.Add(pt, vertexCounter);
                            data.Vertices.Add(pt);
                            vertexCounter++;
                        }
                        faceIndices.Add(vertexMap[pt]);
                    }
                    data.FaceIndices.Add(faceIndices.ToArray());
                }
            }
            return data;
        }

    }
}