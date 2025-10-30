using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using PodiumLogic.Constants;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PodiumLogic.Utils
{
    public struct OriginalPlacementData
    {
        public string Id { get; set; }
        public Point3d Center { get; set; }
        public Point3d P0 { get; set; }
        public Point3d P1 { get; set; }
        public bool IsValid { get; set; }
    }

    public class PolylineHelpers
    {
        public static (Point3d p1Local, Point3d p2Local) GetProfilePoints(Region profileRegion)
        {
            return (new Point3d(1.0, 0.0, 0.0), new Point3d(0.0, 1.0, 0.0));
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

                double term = (p_i.X * p_i_plus_1.Y) - (p_i_plus_1.X * p_i.Y);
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

        public static Polyline CreateNormalizedPolyline(List<Point3d> originalPoints, out Point3d wcsAnchor)
        {
            wcsAnchor = Point3d.Origin; // Default initialization

            if (originalPoints == null || originalPoints.Count < 2)
            {
                return null;
            }

            // 1. FIND THE WCS ANCHOR POINT
            // We search for the point in the raw data that has local coordinates (0, 0, 0).
            // Based on the raw data: { "x": 0, "y": 0 }

            // Find the coordinates of the raw point that is at (0,0) locally.
            Point3d? canonicalAnchor = originalPoints.FirstOrDefault(p =>
                Math.Abs(p.X) < 1e-6 && Math.Abs(p.Y) < 1e-6 && Math.Abs(p.Z) < 1e-6);

            if (!canonicalAnchor.HasValue)
            {
                // Fallback: If no (0,0) point exists, default to the first point in the list.
                // This is important to ensure wcsAnchor is a valid point.
                canonicalAnchor = originalPoints[0];
            }

            // This is the WCS coordinate that needs to be subtracted from all points
            wcsAnchor = canonicalAnchor.Value;

            Polyline poly = null;
            try
            {
                poly = new Polyline();

                // 2. NORMALIZE AND ADD VERTICES
                for (int i = 0; i < originalPoints.Count; i++)
                {
                    // Subtract the anchor's coordinates from all points
                    // This translates the point corresponding to the green dot (0,0) to WCS (0,0,0).
                    double normalizedX = originalPoints[i].X - wcsAnchor.X;
                    double normalizedY = originalPoints[i].Y - wcsAnchor.Y;

                    poly.AddVertexAt(i, new Point2d(normalizedX, normalizedY), 0.0, 0.0, 0.0);
                }

                poly.Closed = true;
                poly.Elevation = 0.0;

                if (poly.NumberOfVertices < 2)
                {
                    poly.Dispose();
                    return null;
                }

                // Return a clone of the polyline since it was created outside the transaction.
                return poly.Clone() as Polyline;
            }
            catch (Exception)
            {
                if (poly != null) poly.Dispose();
                return null;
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
