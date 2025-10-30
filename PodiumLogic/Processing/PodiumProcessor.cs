using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Newtonsoft.Json.Linq;
using PodiumLogic.Constants;
using PodiumLogic.Constants;
using PodiumLogic.Data;
using PodiumLogic.Mappers;
using PodiumLogic.Utils;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static PodiumLogic.Utils.FilterHelpers;
using AcadApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace PodiumLogic.Processing
{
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

        public static bool CreatePodiumElement(
            DetailedExtrusionData extrusionData,
            JObject jsonData,
            BlockTableRecord btr,
            Transaction tr,
            Database db
        )
        {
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

                    DBObjectCollection regions = Region.CreateFromCurves(curves);

                    if (regions.Count == 0)
                    {
                        return false;
                    }

                    using (Region profileRegion = (Region)regions[0])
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
                            Color layerColor = Color.FromColorIndex(ColorMethod.ByAci, 1);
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
                return false;
            }
        }

        public static bool CreateTrackingPolyline(
            DetailedExtrusionData extrusionData,
            JObject jsonData,
            BlockTableRecord btr,
            Transaction tr,
            Database db
        )
        {
            var ed = AcadApp.DocumentManager.MdiActiveDocument.Editor;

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
                ed.WriteMessage($"\nDEBUG FAIL: {extrusionData.Id} - Less than 2 points ({rawPoints.Count}).");
                return false;
            }

            // --- NEW LOGIC: ROTATE THE LIST ---
            // The WCS coordinates of the true anchor point (e.g., (0, 0, 0) in the raw data)
            Point3d wcsAnchor = Point3d.Origin;

            // Find the index of the desired (0,0) point in the raw data
            int anchorIndex = rawPoints.FindIndex(p =>
                Math.Abs(p.X) < 1e-6 && Math.Abs(p.Y) < 1e-6 && Math.Abs(p.Z) < 1e-6);

            if (anchorIndex == -1)
            {
                // If (0,0) is not found, use the first point as the anchor (as a fallback)
                anchorIndex = 0;
            }

            // The WCS coordinates of the point that will now become P0
            wcsAnchor = rawPoints[anchorIndex];

            // Rotate the list so the point at anchorIndex is now the first element (index 0)
            List<Point3d> canonicalPoints = rawPoints.Skip(anchorIndex)
                                                     .Concat(rawPoints.Take(anchorIndex))
                                                     .ToList();

            // The first point in canonicalPoints is now the WCS anchor (e.g., (0, 0, 0) from the raw data)
            // --- END NEW LOGIC ---

            Polyline poly = null;
            try
            {
                poly = new Polyline();

                // 2. Create canonical Polyline (P0 is the WCS anchor)
                for (int i = 0; i < canonicalPoints.Count; i++)
                {
                    // Now, we use the raw point list directly, since the rotation ensures P0 is the desired anchor
                    poly.AddVertexAt(i, new Point2d(canonicalPoints[i].X, canonicalPoints[i].Y), 0.0, 0.0, 0.0);
                }

                poly.Closed = true;
                poly.Elevation = 0.0;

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
                    // Calculate the composite rotation/scale/translation from the JSON
                    finalTransform = CalculateCompositeMatrix(extrusionData.PlacementDataList);
                }

                // The polyline's P0 is currently at wcsAnchor (e.g., 0,0,0 from the raw data).
                // We MUST translate this canonical profile to the WCS origin first 
                // before applying the full placement matrix.

                // Translation to Origin: Move the canonical P0 (which is at wcsAnchor) to WCS (0,0,0)
                Matrix3d translationToOrigin = Matrix3d.Displacement(Point3d.Origin - wcsAnchor);
                poly.TransformBy(translationToOrigin);

                // Final Transform: Apply the full placement matrix from the JSON (rotation/scale/translation)
                poly.TransformBy(finalTransform);


                // 4. Apply Layer, Color, and Add to Database
                Color layerColor = Color.FromColorIndex(ColorMethod.ByAci, 1);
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
                Point3d currentCenter = currentP0; // PolylineHelpers.GetCentroidWCS(poly);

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
            Color layerColor = Color.FromColorIndex(ColorMethod.ByAci, 2);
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
    }
}