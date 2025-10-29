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

            if (extrusionData == null || extrusionData.OuterLoop == null)
            {
                ed.WriteMessage($"\nDEBUG FAIL: {extrusionData?.Id ?? "Unknown"} - Null Extrusion Data.");
                return false;
            }

            if (extrusionData == null)
            {
                return false;
            }

            // Use the same profile points
            List<Point3d> points = ConvertOuterLoopToPoints(extrusionData.OuterLoop)
                .Select(p => new Point3d(p.X, p.Y, 0.0))
                .ToList();

            if (points.Count < 2)
            {
                ed.WriteMessage($"\nDEBUG FAIL: {extrusionData.Id} - Less than 2 points ({points.Count}).");
                return false;
            }

            if (points.Count < 2) return false;

            try
            {
                using (Polyline poly = new Polyline())
                {
                    // 1. Create Polyline from the profile
                    for (int i = 0; i < points.Count; i++)
                    {
                        poly.AddVertexAt(i, new Point2d(points[i].X, points[i].Y), 0.0, 0.0, 0.0);
                    }
                    poly.Closed = true;
                    poly.Elevation = points[0].Z;

                    if (poly.NumberOfVertices < 2)
                    {
                        ed.WriteMessage($"\nDEBUG FAIL: {extrusionData.Id} - Polyline creation failed (Vertices < 2).");
                        return false;
                    }

                    // 2. Apply Transform
                    Matrix3d finalTransform = Matrix3d.Identity;
                    if (extrusionData.PlacementDataList != null && extrusionData.PlacementDataList.Any())
                    {
                        finalTransform = CalculateCompositeMatrix(extrusionData.PlacementDataList);
                        poly.TransformBy(finalTransform);
                    }

                    // 3. Apply Layer and Color
                    Color layerColor = Color.FromColorIndex(ColorMethod.ByAci, 1);
                    string layerName = "Podium_" + ((string)extrusionData.Type ?? "Default");

                    ObjectId layerId = PropertyHelper.CheckOrCreateLayer(tr, db, layerName, layerColor);
                    poly.LayerId = layerId;
                    poly.Color = ColorHelper.HexToAcadColor("#32CD32");

                    // 4. Add to Database
                    btr.AppendEntity(poly);
                    tr.AddNewlyCreatedDBObject(poly, true);

                    // 5. Attach Tracking Data
                    string elementId = extrusionData.Id;

                    Point3d p0Orig = poly.GetPoint3dAt(0);
                    Point3d p1Orig = poly.GetPoint3dAt(1);
                    Point3d centerPoint = PolylineHelpers.GetCentroidWCS(poly);

                    PolylineHelpers.AttachOriginalPlacementData(poly, elementId, centerPoint, p0Orig, p1Orig);

                    return true;
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n*** DEBUG CRASH: {extrusionData.Id} FAILED: {ex.Message} ***");
                AcadApp.UpdateScreen();
                return false;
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