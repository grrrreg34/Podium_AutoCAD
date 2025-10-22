using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Newtonsoft.Json.Linq;
using PodiumLogic.Data;
using PodiumLogic.Constants;
using PodiumLogic.Mappers;
using PodiumLogic.Utils;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AcadApp = Autodesk.AutoCAD.ApplicationServices.Application;
using PodiumLogic.Constants;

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

        public static bool CreatePodiumElement(DetailedExtrusionData data, BlockTableRecord btr, Transaction tr, Database db)
        {
            List<Point3d> points = ConvertOuterLoopToPoints(data.OuterLoop)
                .Select(p => new Point3d(p.X, p.Y, 0.0)) // Explicitly set Z=0 for planarity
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
                        AcadApp.DocumentManager.MdiActiveDocument.Editor.WriteMessage(
                            "\nWarning: Profile failed Region creation (likely self-intersecting or invalid curve). Skipping element.");
                        return false;
                    }

                    using (Region profileRegion = (Region)regions[0])
                    {
                        using (Solid3d solid = new Solid3d())
                        {
                            Vector3d extrusionVector = Vector3d.ZAxis * (double)data.Depth;

                            using (SweepOptions sweepOpts = new SweepOptions())
                            {
                                solid.CreateExtrudedSolid(profileRegion, extrusionVector, sweepOpts);
                            }

                            if (data.PlacementDataList != null && data.PlacementDataList.Any())
                            {
                                Matrix3d finalTransform = CalculateCompositeMatrix(data.PlacementDataList);
                                solid.TransformBy(finalTransform);
                            }

                            Color layerColor = Color.FromColorIndex(ColorMethod.ByAci, 1);
                            string layerName = "Podium_" + ((string)data.Type ?? "Default");

                            ObjectId layerId = PropertyHelper.CheckOrCreateLayer(tr, db, layerName, layerColor);
                            solid.LayerId = layerId;
                            string colorHex = data.Color ?? "#FFFFFF";
                            solid.Color = ColorHelper.HexToAcadColor(colorHex);

                            btr.AppendEntity(solid);
                            tr.AddNewlyCreatedDBObject(solid, true);

                            ResultBuffer xdata = PropertyHelper.CreateXData(GlobalConstants.PODIUM_APP_NAME, data);
                            solid.XData = xdata;

                            return true;
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                AcadApp.DocumentManager.MdiActiveDocument.Editor.WriteMessage(
                    $"\nFATAL ERROR during Solid Creation: {ex.Message}. Skipping element.");

                return false;
            }
        }
    }
}