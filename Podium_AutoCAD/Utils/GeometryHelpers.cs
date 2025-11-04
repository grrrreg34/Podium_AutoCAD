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

        public static string CalculatePolylineHash(List<Point3d> points)
        {
            if (points == null || points.Count == 0) return "EMPTY";

            StringBuilder sb = new StringBuilder();
            foreach (Point3d p in points)
            {
                sb.AppendFormat("{0:F6},{1:F6}|", p.X, p.Y);
            }

            using (SHA256 sha256Hash = SHA256.Create())
            {
                byte[] bytes = sha256Hash.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));

                StringBuilder builder = new StringBuilder();
                for (int i = 0; i < 6; i++)
                {
                    builder.Append(bytes[i].ToString("x2"));
                }
                return builder.ToString().ToUpper();
            }
        }
    }
}