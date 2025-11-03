using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Constants;

namespace Podium_AutoCAD.Utils
{
    public struct OriginalPlacementData
    {
        public string Id { get; set; }
        public Point3d Center { get; set; }
        public Point3d P0 { get; set; }
        public Point3d P1 { get; set; }
        public bool IsValid { get; set; }
    }

    public class PlacementHelpers
    {
        public static bool HasPlacementChanged(
            Polyline poly,
            OriginalPlacementData originalData,
            double tolerance = 1e-6
        )
        {
            if (!originalData.IsValid) return true;

            // 1. CHECK TRANSLATION (Centroid Comparison)
            Point3d currentCenter = GetCentroidWCS(poly);

            // Use tolerance to compare distances (fastest check)
            if (currentCenter.DistanceTo(originalData.Center) > tolerance)
            {
                // ed.WriteMessage($"\nDEBUG: Translation changed for {originalData.Id}");
                return true;
            }

            // 2. CHECK ROTATION and SCALE (P0-P1 Vector Comparison)

            // Get the current P0 and P1 points. These must exist if the polyline was created correctly.
            Point3d currentP0 = poly.GetPoint3dAt(0);
            Point3d currentP1 = poly.GetPoint3dAt(1);

            // Calculate original and current vectors (P1 - P0)
            Vector3d originalVector = originalData.P1.GetVectorTo(originalData.P0);
            Vector3d currentVector = currentP1.GetVectorTo(currentP0);

            // Check for rotation (Angle)
            if (Math.Abs(originalVector.GetAngleTo(currentVector)) > tolerance)
            {
                // ed.WriteMessage($"\nDEBUG: Rotation changed for {originalData.Id}");
                return true;
            }

            // Check for scale (Length)
            if (Math.Abs(originalVector.Length - currentVector.Length) > tolerance)
            {
                // ed.WriteMessage($"\nDEBUG: Scale changed for {originalData.Id}");
                return true;
            }

            // No significant change detected
            return false;
        }

        public static Point3d GetCentroidWCS(Polyline poly)
        {
            // 1. Calculate the Centroid in Local/Object Space (OCS)

            double area = 0.0;
            double sumX = 0.0;
            double sumY = 0.0;

            // Iterate over vertices using 2D geometry for polyline
            for (int i = 0; i < poly.NumberOfVertices; i++)
            {
                // Get the vertex coordinates in OCS (no transform applied)
                Point2d p_i = poly.GetPoint2dAt(i);
                Point2d p_i_plus_1 = poly.GetPoint2dAt((i + 1) % poly.NumberOfVertices);

                double term = p_i.X * p_i_plus_1.Y - p_i_plus_1.X * p_i.Y;
                area += term;
                sumX += (p_i.X + p_i_plus_1.X) * term;
                sumY += (p_i.Y + p_i_plus_1.Y) * term;
            }

            area /= 2.0;

            if (Math.Abs(area) < 1e-6)
            {
                // Handle zero area (e.g., return the first point as a fallback)
                return poly.GetPoint3dAt(0);
            }

            double cx_local = sumX / (6.0 * area);
            double cy_local = sumY / (6.0 * area);

            // Centroid in local space (Z is 0 for 2D polyline)
            Point3d localCentroid = new Point3d(cx_local, cy_local, 0.0);

            // 2. Transform the Local Centroid to WCS using the Polyline's ECS matrix
            Matrix3d ecsToWcs = poly.Ecs;

            Point3d wcsCentroid = localCentroid.TransformBy(ecsToWcs);

            return wcsCentroid;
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

        public static void AttachOriginalPlacementData(
            Polyline poly,
            string elementId,
            Point3d centerPoint,
            Point3d p0Orig,
            Point3d p1Orig
        )
        {
            // 1. Start the ResultBuffer for the XData chain
            using (ResultBuffer rb = new ResultBuffer())
            {
                // RegApp entry
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataRegAppName, GlobalConstants.PODIUM_APP_NAME));

                // --- Element ID ---
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, "ID"));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, elementId));

                // --- Center Point (Translation Reference) ---
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, "CENTER"));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, centerPoint.X));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, centerPoint.Y));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, centerPoint.Z));

                // --- P0 Point (Rotation/Scale Reference Start) ---
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, "P0_ORIG"));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p0Orig.X));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p0Orig.Y));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p0Orig.Z));

                // --- P1 Point (Rotation/Scale Reference End) ---
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, "P1_ORIG"));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p1Orig.X));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p1Orig.Y));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p1Orig.Z));

                // 2. Attach the XData to the entity (Polyline must be open for write)
                poly.XData = rb;
            }
        }

        public static OriginalPlacementData GetOriginalPlacementData(Entity entity, Transaction tr)
        {
            OriginalPlacementData data = new OriginalPlacementData { IsValid = false };

            ResultBuffer rb = entity.GetXDataForApplication(GlobalConstants.PODIUM_APP_NAME);
            if (rb == null)
            {
                return data;
            }

            try
            {
                TypedValue[] values = rb.AsArray();
                int index = 0;

                // Skip the RegAppName (index 0)
                if (values.Length < 13 || (int)values[index++].TypeCode != (int)DxfCode.ExtendedDataRegAppName)
                {
                    return data;
                }

                // 1. Element ID (Tags: ID, [ID Value])
                if ((string)values[index++].Value != "ID") return data;
                data.Id = (string)values[index++].Value;

                // 2. Center Point (Tags: CENTER, X, Y, Z)
                if ((string)values[index++].Value != "CENTER") return data;
                data.Center = new Point3d(
                    (double)values[index++].Value, // X
                    (double)values[index++].Value, // Y
                    (double)values[index++].Value  // Z
                );

                // 3. P0 Point (Tags: P0_ORIG, X, Y, Z)
                if ((string)values[index++].Value != "P0_ORIG") return data;
                data.P0 = new Point3d(
                    (double)values[index++].Value, // X
                    (double)values[index++].Value, // Y
                    (double)values[index++].Value  // Z
                );

                // 4. P1 Point (Tags: P1_ORIG, X, Y, Z)
                if ((string)values[index++].Value != "P1_ORIG") return data;
                data.P1 = new Point3d(
                    (double)values[index++].Value, // X
                    (double)values[index++].Value, // Y
                    (double)values[index++].Value  // Z
                );

                data.IsValid = true;
            }
            finally
            {
                rb.Dispose();
            }

            return data;
        }
    }
}
