using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Constants;

namespace Podium_AutoCAD.Utils
{
    public struct OriginalPlacementData
    {
        public string Id { get; set; }
        public bool IsValid { get; set; }
        public Matrix3d OriginalMatrix { get; set; }
        public static OriginalPlacementData Invalid => new OriginalPlacementData { IsValid = false, OriginalMatrix = Matrix3d.Identity };
    }

    public class PlacementHelpers
    {
        public static bool HasPlacementChanged(Matrix3d currentMatrix, Matrix3d originalMatrix)
        {
            return !(currentMatrix * originalMatrix.Inverse()).IsEqualTo(Matrix3d.Identity);
        }

        public static Matrix3d CalculateCompositeMatrix(List<JToken> placementList)
        {
            Matrix3d composedTransform = Matrix3d.Identity;

            foreach (JToken placementToken in placementList)
            {
                if (placementToken is JObject placementData)
                {
                    JObject originObj = placementData.SelectToken("origin") as JObject;
                    if (originObj == null)
                        continue;

                    Point3d origin = new Point3d(
                        originObj.Value<double>("x"),
                        originObj.Value<double>("y"),
                        originObj.Value<double>("z")
                    );

                    JObject xAxisObj = placementData.SelectToken("xAxis") as JObject;
                    JObject yAxisObj = placementData.SelectToken("yAxis") as JObject;
                    JObject zAxisObj = placementData.SelectToken("zAxis") as JObject;
                    if (zAxisObj == null)
                        continue;

                    if (xAxisObj == null || yAxisObj == null || zAxisObj == null)
                        continue;

                    Vector3d xAxis = new Vector3d(
                        xAxisObj.Value<double>("x"),
                        xAxisObj.Value<double>("y"),
                        xAxisObj.Value<double>("z")
                    ).GetNormal();

                    Vector3d yAxis = new Vector3d(
                        yAxisObj.Value<double>("x"),
                        yAxisObj.Value<double>("y"),
                        yAxisObj.Value<double>("z")
                    ).GetNormal();

                    Vector3d zAxis = new Vector3d(
                        zAxisObj.Value<double>("x"),
                        zAxisObj.Value<double>("y"),
                        zAxisObj.Value<double>("z")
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
        
        public static void SaveOriginalMatrix(
            BlockReference blockRef,
            Transaction tr,
            Matrix3d originalMatrix,
            string elementId
        )
        {
            double[] matrixValues = originalMatrix.ToArray();

            using (ResultBuffer rb = new ResultBuffer())
            {
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataRegAppName, GlobalConstants.PODIUM_APP_NAME));

                rb.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, elementId));

                foreach (double val in matrixValues)
                {
                    rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, val));
                }

                blockRef.XData = rb;
            }
        }

        public static OriginalPlacementData GetOriginalPlacementData(BlockReference blockRef, Transaction tr)
        {
            OriginalPlacementData data = OriginalPlacementData.Invalid;

            using (ResultBuffer? rb = blockRef.GetXDataForApplication(GlobalConstants.PODIUM_APP_NAME))
            {
                if (rb == null) return data;

                TypedValue[] tvArray = rb.AsArray();
                List<double> matrixValues = new List<double>();

                for (int i = 1; i < tvArray.Length; i++)
                {
                    TypedValue tv = tvArray[i];

                    if (i == 1 && tv.TypeCode == (int)DxfCode.ExtendedDataAsciiString)
                    {
                        data.Id = tv.Value.ToString() ?? string.Empty;
                    }
                    else if (tv.TypeCode == (int)DxfCode.ExtendedDataReal)
                    {
                        if (matrixValues.Count < 16)
                        {
                            matrixValues.Add((double)tv.Value);
                        }
                        else
                        {
                            break;
                        }
                    }
                }

                if (matrixValues.Count == 16 && !string.IsNullOrEmpty(data.Id))
                {
                    data.OriginalMatrix = new Matrix3d(matrixValues.ToArray());
                    data.IsValid = true;
                }
            }

            return data;
        }
    }
}
