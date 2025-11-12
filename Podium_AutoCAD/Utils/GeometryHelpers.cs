using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json.Linq;
using System.Text;
using System.Security.Cryptography;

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
    }
}