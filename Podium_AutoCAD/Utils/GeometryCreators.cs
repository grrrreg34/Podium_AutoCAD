using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Commands;
using Podium_AutoCAD.Data;
using Podium_AutoCAD.Json;
using System.Windows.Automation;

namespace Podium_AutoCAD.Utils
{
    using AcColor = Autodesk.AutoCAD.Colors.Color;
    using AcRegion = Autodesk.AutoCAD.DatabaseServices.Region;

    public static class GeometryCreators
    {
        public static void GenerateElementsCore(ElementFilter filter, GenerationMode mode)
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;

            ed.WriteMessage($"\n--- DEBUG: Starting {mode} Creation ---");
            Autodesk.AutoCAD.ApplicationServices.Core.Application.UpdateScreen();

            ProgressMeter dataLoadProgress = new();
            List<IDrawableData> allDataToDraw = new() { };
            JObject? data = null;

            try
            {
                dataLoadProgress.Start("Reading and Mapping JSON Data...");
                Autodesk.AutoCAD.ApplicationServices.Core.Application.UpdateScreen();

                data = JsonDataLoader.LoadRootJson(ed);
                if (data == null)
                {
                    return;
                }

                // Assign result of GetMappedData to the list
                allDataToDraw = JsonDataExtractor.GetMappedData(data).ToList();

                if (allDataToDraw.Count == 0)
                {
                    ed.WriteMessage("\nNo drawable elements found in JSON file.");
                    return;
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\nFATAL ERROR during data mapping: {ex.Message}");
                return;
            }
            finally
            {
                dataLoadProgress.Stop();
            }

            ProgressMeter elementCreationProgress = new();
            int totalItems = allDataToDraw.Count;
            int processedCount = 0;

            string entityType = mode == GenerationMode.Solid ? "Solids" : "Polylines";

            elementCreationProgress.Start($"Creating AutoCAD {entityType}");
            elementCreationProgress.SetLimit(totalItems);

            try
            {
                using DocumentLock docLock = doc.LockDocument();
                {
                    PropertyHelpers.EnsureRegAppExists(db, ed);

                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                        BlockTableRecord btr = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                        foreach (IDrawableData item in allDataToDraw)
                        {
                            if (!filter(item))
                            {
                                elementCreationProgress.MeterProgress();
                                continue;
                            }

                            try
                            {
                                if (item is DetailedExtrusionData extrusionData)
                                {
                                    if (mode == GenerationMode.Solid)
                                    {
                                        if (CreatePodiumElement(extrusionData, btr, tr, db)) { processedCount++; }
                                    }
                                    else if (mode == GenerationMode.PolylineOnly)
                                    {
                                        if (extrusionData.OuterLoop == null || extrusionData.Id == null)
                                        {
                                            //doc.Editor.WriteMessage($"\nWARNING: Skipping element due to missing outer loop or ID.");
                                            continue;
                                        }
                                        //if (CreateTrackingPolyline(extrusionData, btr, tr, db)) { processedCount++; }
                                        if (CreateBlockElement(extrusionData, btr, tr, db)) { processedCount++; }
                                    }
                                }
                                else if (item is DetailedPolyline3dData polylineData)
                                {
                                    if (mode != GenerationMode.Solid)
                                    {
                                        DrawPolyline3dWithTransforms(polylineData, data, btr, tr, db);
                                    }
                                }
                            }
                            catch (Autodesk.AutoCAD.Runtime.Exception aex) when ((int)aex.ErrorStatus == -5005)
                            {
                                ed.WriteMessage("\nOperation cancelled by user (ESC). Changes aborted.");
                                tr.Abort();
                                elementCreationProgress.Stop();
                                return;
                            }
                            catch
                            {
                                continue;
                            }
                            finally
                            {
                                elementCreationProgress.MeterProgress();
                            }
                        }
                        tr.Commit();
                    }

                    ed.WriteMessage($"\n--- AutoCAD Geometry Creation Finished ---");
                    ed.WriteMessage($"\nSuccessfully created {processedCount} {entityType}.");
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\nFATAL ERROR during element creation: {ex.Message}\n{ex.StackTrace}");
            }
            finally
            {
                elementCreationProgress.Stop();
            }
        }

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
        
        public static ObjectId CreateBlockDefinition(
            DetailedExtrusionData extrusionData,
            Transaction tr,
            Database db
        )
        {
            var ed = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument.Editor;

            List<Point3d> rawPoints = GeometryHelpers
                .ConvertOuterLoopToPoints(extrusionData.OuterLoop)
                .Select(p => new Point3d(p.X, p.Y, 0.0))
                .ToList();

            if (rawPoints.Count < 3)
            {
                ed.WriteMessage($"\nDEBUG FAIL: {extrusionData.Id} - Less than 3 points ({rawPoints.Count}). Block skipped.");
                return ObjectId.Null;
            }

            string geometryHash = GeometryHelpers.CalculatePolylineHash(rawPoints);
            string blockName = $"PODIUM_PROF_{geometryHash}";

            BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);

            if (bt.Has(blockName))
            {
                return bt[blockName];
            }

            bt.UpgradeOpen();

            BlockTableRecord newBlockDef = new BlockTableRecord
            {
                Name = blockName,
                Origin = Point3d.Origin
            };

            ObjectId blockDefId = bt.Add(newBlockDef);
            tr.AddNewlyCreatedDBObject(newBlockDef, true);

            Polyline poly = new Polyline();
            for (int i = 0; i < rawPoints.Count; i++)
            {
                poly.AddVertexAt(i, new Point2d(rawPoints[i].X, rawPoints[i].Y), 0, 0, 0);
            }
            poly.Closed = true;

            newBlockDef.AppendEntity(poly);
            tr.AddNewlyCreatedDBObject(poly, true);

            return blockDefId;
        }

        public static bool CreateBlockElement(
            DetailedExtrusionData extrusionData,
            BlockTableRecord btr,
            Transaction tr,
            Database db
        )
        {
            ObjectId blockDefId = CreateBlockDefinition(extrusionData, tr, db);

            if (blockDefId.IsNull)
            {
                return false;
            }

            AcColor layerColor = AcColor.FromColorIndex(ColorMethod.ByAci, 1);
            string layerName = "Podium_" + (extrusionData.Type ?? "Default");
            ObjectId layerId = PropertyHelpers.CheckOrCreateLayer(tr, db, layerName, layerColor);

            Matrix3d finalTransform = Matrix3d.Identity;
            if (extrusionData.PlacementDataList != null && extrusionData.PlacementDataList.Any())
            {
                finalTransform = PlacementHelpers.CalculateCompositeMatrix(extrusionData.PlacementDataList);
            }

            string elementId = extrusionData.Id;

            BlockReference blockRef = new BlockReference(Point3d.Origin, blockDefId);
            {
                blockRef.LayerId = layerId;
                blockRef.Color = AcColor.FromRgb(0, 255, 0);

                blockRef.TransformBy(finalTransform);

                btr.AppendEntity(blockRef);
                tr.AddNewlyCreatedDBObject(blockRef, true);

                PlacementHelpers.SaveOriginalMatrix(blockRef, tr, finalTransform, elementId);
            }

            return true;
        }
    }
}