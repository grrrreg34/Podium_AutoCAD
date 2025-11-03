using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Data;

namespace Podium_AutoCAD.Utils
{
    using AcColor = Autodesk.AutoCAD.Colors.Color;
    using AcRegion = Autodesk.AutoCAD.DatabaseServices.Region;

    public static class PodiumProcessor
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

        public static bool CreatePodiumElement(
            DetailedExtrusionData extrusionData,
            BlockTableRecord btr,
            Transaction tr,
            Database db
        )
        {
            var ed = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument.Editor;

            List<Point3d> points = ConvertOuterLoopToPoints(extrusionData.OuterLoop)
                .Select(p => new Point3d(p.X, p.Y, 0.0))
                .ToList();

            if (points.Count < 3) return false;

            try
            {
                using (Polyline poly = new Polyline())
                {
                    for (int i = 0; i < points.Count; i++)
                    {
                        poly.AddVertexAt(i, new Point2d(points[i].X, points[i].Y), 0.0, 0.0, 0.0);
                    }

                    if (poly.Area == 0) return false;
                    poly.Closed = true;

                    DBObjectCollection curves = new DBObjectCollection();
                    curves.Add(poly);

                    DBObjectCollection regions = AcRegion.CreateFromCurves(curves);

                    if (regions.Count == 0)
                    {
                        return false;
                    }

                    using (AcRegion profileRegion = (AcRegion)regions[0])
                    {
                        using (Solid3d solid = new Solid3d())
                        {
                            Vector3d extrusionVector = Vector3d.ZAxis * (double)extrusionData.Depth;

                            // 1. Create Solid
                            using (SweepOptions sweepOpts = new SweepOptions())
                            {
                                solid.CreateExtrudedSolid(profileRegion, extrusionVector, sweepOpts);
                            }

                            // 2. Apply Transform
                            Matrix3d finalTransform = Matrix3d.Identity;
                            if (extrusionData.PlacementDataList != null && extrusionData.PlacementDataList.Any())
                            {
                                finalTransform = CalculateCompositeMatrix(extrusionData.PlacementDataList);
                                solid.TransformBy(finalTransform);
                            }

                            // 3. Apply Layer and Color
                            AcColor layerColor = AcColor.FromColorIndex(ColorMethod.ByAci, 1);
                            string layerName = "Podium_" + ((string)extrusionData.Type ?? "Default");

                            ObjectId layerId = PropertyHelper.CheckOrCreateLayer(tr, db, layerName, layerColor);
                            solid.LayerId = layerId;
                            string colorHex = extrusionData.Color ?? "#FFFFFF";
                            solid.Color = ColorHelper.HexToAcadColor(colorHex);

                            // 4. Add to Database
                            btr.AppendEntity(solid);
                            tr.AddNewlyCreatedDBObject(solid, true);

                            return true;
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n*** DEBUG CRASH: FAILED: {ex.Message} ***");
                return false;
            }
        }

        public static bool CreateTrackingPolyline(
            DetailedExtrusionData extrusionData,
            BlockTableRecord btr,
            Transaction tr,
            Database db
        )
        {
            var ed = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument.Editor;

            if (extrusionData?.OuterLoop == null)
            {
                ed.WriteMessage($"\nDEBUG FAIL: {extrusionData?.Id ?? "Unknown"} - Null Extrusion Data.");
                return false;
            }

            // 1. GET RAW POINTS (still projecting to Z=0)
            List<Point3d> rawPoints = ConvertOuterLoopToPoints(extrusionData.OuterLoop)
                .Select(p => new Point3d(p.X, p.Y, 0.0))
                .ToList();

            if (rawPoints.Count < 2)
            {
                ed.WriteMessage($"\nDEBUG FAIL: {extrusionData.Id} - Less than 3 points ({rawPoints.Count}). Anchor at index 2 cannot be found.");
                return false;
            }

            //// --- UPDATED LOGIC: ANCHOR IS ALWAYS AT INDEX 2 ---
            //const int ANCHOR_INDEX = 2;

            //// The WCS coordinates of the true anchor point (the 3rd item in the raw list)
            //Point3d wcsAnchor = rawPoints[ANCHOR_INDEX];

            //// Rotate the list so the point at index 2 is now the first element (index 0)
            //List<Point3d> canonicalPoints = rawPoints.Skip(ANCHOR_INDEX)
            //                                         .Concat(rawPoints.Take(ANCHOR_INDEX))
            //                                         .ToList();

            // The first point in canonicalPoints is now the WCS anchor (index 2 from rawPoints)
            // --- END UPDATED LOGIC ---

            Polyline? poly = null;
            try
            {
                poly = new Polyline();

                poly.Elevation = 0.0;
                bool insertStartPoint = false;

                // Check if rawPoints already contains (0,0). We only need to check the first point for simplicity
                // if the profile is guaranteed to be ordered. If not, a full list check is required.
                // We'll assume the profile is ordered, so we check rawPoints[0].
                if (rawPoints.Count == 0 || rawPoints[0].X != 0.0 || rawPoints[0].Y != 0.0)
                {
                    // The profile does not start at (0,0) or is empty. We must insert (0,0).
                    insertStartPoint = true;
                }

                int currentPolyIndex = 0;
                int rawPointStartIndex = 0;

                if (insertStartPoint)
                {
                    // Scenario 2: Profile is offset. Start at (0,0).
                    // The polyline starts with the extra vertex.
                    poly.AddVertexAt(0, new Point2d(0.0, 0.0), 0.0, 0.0, 0.0);

                    // Subsequent rawPoints will be added starting at index 1.
                    currentPolyIndex = 1;
                    rawPointStartIndex = 0;
                }
                else
                {
                    // Scenario 1: rawPoints[0] is (0,0). Start with rawPoints[0].
                    // The polyline starts directly with the first raw point.
                    // NOTE: This handles the case where rawPoints is empty (Count=0) by falling through to the loop and failing the < 2 check.
                    currentPolyIndex = 0;
                    rawPointStartIndex = 0;
                }
                // This loop handles both scenarios correctly based on the initialized currentPolyIndex and rawPointStartIndex
                for (int i = rawPointStartIndex; i < rawPoints.Count; i++)
                {
                    poly.AddVertexAt(currentPolyIndex, new Point2d(rawPoints[i].X, rawPoints[i].Y), 0.0, 0.0, 0.0);
                    currentPolyIndex++; // Increment the index for the next vertex
                }


                poly.Closed = true;

                if (poly.NumberOfVertices < 2)
                {
                    ed.WriteMessage($"\nDEBUG FAIL: {extrusionData.Id} - Polyline creation failed (Vertices < 2).");
                    poly.Dispose();
                    return false;
                }

                // 3. Apply Transform
                Matrix3d finalTransform = Matrix3d.Identity;
                if (extrusionData.PlacementDataList != null && extrusionData.PlacementDataList.Any())
                {
                    finalTransform = CalculateCompositeMatrix(extrusionData.PlacementDataList);
                }

                // The polyline's P0 is currently at 'wcsAnchor' WCS coordinates.
                // We need to translate the whole shape so its P0 is at WCS (0,0,0) before applying the transform.

                // Translation to Origin: Move the polyline's P0 (at wcsAnchor) to WCS (0,0,0)
                //Matrix3d translationToOrigin = Matrix3d.Displacement(Point3d.Origin - wcsAnchor);
                //poly.TransformBy(translationToOrigin);

                // Final Transform: Apply the full placement matrix from the JSON (rotation/scale/translation)
                poly.TransformBy(finalTransform);

                // 4. Apply Layer, Color, and Add to Database
                AcColor layerColor = AcColor.FromColorIndex(ColorMethod.ByAci, 1);
                string layerName = "Podium_" + ((string)extrusionData.Type ?? "Default");

                ObjectId layerId = PropertyHelper.CheckOrCreateLayer(tr, db, layerName, layerColor);
                poly.LayerId = layerId;
                poly.Color = ColorHelper.HexToAcadColor("#32CD32");

                btr.AppendEntity(poly);
                tr.AddNewlyCreatedDBObject(poly, true);

                // 5. Attach Tracking Data
                string elementId = extrusionData.Id;

                // ORIGINAL XData MUST BE THE WCS values of the entity *after* placement
                Point3d currentP0 = poly.GetPoint3dAt(0);
                Point3d currentP1 = poly.GetPoint3dAt(1);
                Point3d currentCenter = currentP0;

                PolylineHelpers.AttachOriginalPlacementData(poly, elementId, currentCenter, currentP0, currentP1);

                return true;
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n*** DEBUG CRASH: {extrusionData.Id} FAILED: {ex.Message} ***");
                if (poly != null && poly.ObjectId.IsNull) poly.Dispose();
                return false;
            }
            finally
            {
                if (poly != null && poly.ObjectId.IsNull) poly.Dispose();
            }
        }

        public static void DrawPolyline3dWithTransforms(
            DetailedPolyline3dData polylineData,
            JObject jsonData,
            BlockTableRecord btr,
            Transaction tr,
            Database db
        )
        {
            Matrix3d totalTransform = Matrix3d.Identity;
            if (polylineData.PlacementDataList.Any())
            {
                totalTransform = CalculateCompositeMatrix(polylineData.PlacementDataList);
            }

            JArray jsonCoords = polylineData.Coordinates as JArray;

            if (jsonCoords == null || !jsonCoords.Any())
            {
                return;
            }

            string layerName = "Podium_Site_Boundary";
            AcColor layerColor = AcColor.FromColorIndex(ColorMethod.ByAci, 2);
            ObjectId layerId = PropertyHelper.CheckOrCreateLayer(tr, db, layerName, layerColor);

            using (Polyline3d poly3d = new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection(), true))
            {
                poly3d.LayerId = layerId;

                btr.AppendEntity(poly3d);
                tr.AddNewlyCreatedDBObject(poly3d, true);

                foreach (JObject coord in jsonCoords.OfType<JObject>())
                {
                    double x = coord.Value<double>("x");
                    double y = coord.Value<double>("y");
                    double z = coord.Value<double>("z");

                    Point3d pt = new Point3d(x, y, z);

                    pt = pt.TransformBy(totalTransform);

                    using (PolylineVertex3d vertex = new PolylineVertex3d(pt))
                    {
                        poly3d.AppendVertex(vertex);
                        tr.AddNewlyCreatedDBObject(vertex, true);
                    }
                }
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

    }
}