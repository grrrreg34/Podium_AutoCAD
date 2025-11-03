using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Data;

namespace Podium_AutoCAD.Utils
{
    using AcColor = Autodesk.AutoCAD.Colors.Color;
    using AcRegion = Autodesk.AutoCAD.DatabaseServices.Region;

    public static class GeometryCreators
    {
        public static bool CreatePodiumElement(
            DetailedExtrusionData extrusionData,
            BlockTableRecord btr,
            Transaction tr,
            Database db
        )
        {
            var ed = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument.Editor;

            List<Point3d> points = GeometryHelpers.ConvertOuterLoopToPoints(extrusionData.OuterLoop)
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
                                finalTransform = PlacementHelpers.CalculateCompositeMatrix(extrusionData.PlacementDataList);
                                solid.TransformBy(finalTransform);
                            }

                            // 3. Apply Layer and Color
                            AcColor layerColor = AcColor.FromColorIndex(ColorMethod.ByAci, 1);
                            string layerName = "Podium_" + ((string)extrusionData.Type ?? "Default");

                            ObjectId layerId = PropertyHelpers.CheckOrCreateLayer(tr, db, layerName, layerColor);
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
            List<Point3d> rawPoints = GeometryHelpers.ConvertOuterLoopToPoints(extrusionData.OuterLoop)
                .Select(p => new Point3d(p.X, p.Y, 0.0))
                .ToList();

            if (rawPoints.Count < 2)
            {
                ed.WriteMessage($"\nDEBUG FAIL: {extrusionData.Id} - Less than 3 points ({rawPoints.Count}). Anchor at index 2 cannot be found.");
                return false;
            }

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
                    finalTransform = PlacementHelpers.CalculateCompositeMatrix(extrusionData.PlacementDataList);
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

                ObjectId layerId = PropertyHelpers.CheckOrCreateLayer(tr, db, layerName, layerColor);
                poly.LayerId = layerId;
                poly.Color = ColorHelper.HexToAcadColor("#32CD32");

                btr.AppendEntity(poly);
                tr.AddNewlyCreatedDBObject(poly, true);

                // 5. Attach Tracking Data
                string elementId = extrusionData.Id;

                Point3d currentP0 = poly.GetPoint3dAt(0);
                Point3d currentP1 = poly.GetPoint3dAt(1);
                Point3d currentCenter = currentP0;

                PlacementHelpers.AttachOriginalPlacementData(poly, elementId, currentCenter, currentP0, currentP1);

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
                totalTransform = PlacementHelpers.CalculateCompositeMatrix(polylineData.PlacementDataList);
            }

            JArray jsonCoords = polylineData.Coordinates as JArray;

            if (jsonCoords == null || !jsonCoords.Any())
            {
                return;
            }

            string layerName = "Podium_Site_Boundary";
            AcColor layerColor = AcColor.FromColorIndex(ColorMethod.ByAci, 2);
            ObjectId layerId = PropertyHelpers.CheckOrCreateLayer(tr, db, layerName, layerColor);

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