using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Commands;
using Podium_AutoCAD.Constants;
using Podium_AutoCAD.Data;
using Podium_AutoCAD.Filters;
using Podium_AutoCAD.Json;
using Podium_AutoCAD.Services.Data;
using System.Windows.Automation;

namespace Podium_AutoCAD.Utils
{
    using AcColor = Autodesk.AutoCAD.Colors.Color;
    using AcFace = Autodesk.AutoCAD.DatabaseServices.PolyFaceMesh;
    using AcFaceRecord = Autodesk.AutoCAD.DatabaseServices.FaceRecord;
    using AcRegion = Autodesk.AutoCAD.DatabaseServices.Region;

    public static class GeometryCreators
    {
        public static void ApiGenerateElementsCore(ElementFilter filter, GenerationMode mode, JObject data)
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;

            Autodesk.AutoCAD.ApplicationServices.Core.Application.UpdateScreen();

            List<IDrawableData>? allDataToDraw = null;

            if (filter == FilterHelpers.SolidCreationFilter)
            {
               allDataToDraw = DataService.Instance.GetAllDrawableData()?.ToList() ?? new List<IDrawableData>();
            }
            else if (filter == FilterHelpers.SpatialCreationFilter)
            {
                allDataToDraw = DataService.Instance.GetSpatialData()?.ToList() ?? new List<IDrawableData>();
            }
            else if (filter == FilterHelpers.StructureCreationFilter)
            {
                allDataToDraw = DataService.Instance.GetStructuralData()?.ToList() ?? new List<IDrawableData>();
            }
            else if (filter == FilterHelpers.ServicesCreationFilter)
            {
                allDataToDraw = DataService.Instance.GetServicesData()?.ToList() ?? new List<IDrawableData>();
            }

            if (allDataToDraw.Count == 0)
            {
                ed.WriteMessage("\nNo drawable elements found.");
                return;
            }

            Database dbH = HostApplicationServices.WorkingDatabase;
            HashSet<string> existingIds = AcadFilterHelpers.GetExistingElementIds(dbH);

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
                            try
                            {
                                string elementId = item.Id;
                                if (string.IsNullOrEmpty(elementId) || existingIds.Contains(elementId))
                                {
                                    continue;
                                }

                                if (!filter(item))
                                {
                                    continue;
                                }

                                // deal with polyline3d data
                                if (item is DetailedPolyline3dData polylineData)
                                {
                                    if (mode != GenerationMode.Solid)
                                    {
                                        DrawPolyline3dWithTransforms(polylineData, data, btr, tr, db);
                                    }
                                }

                                // deal with extrusion data
                                else if (item is DetailedExtrusionData extrusionData)
                                {
                                    if (mode == GenerationMode.Solid)
                                    {
                                        if (Create2dExtrusionElement(extrusionData, btr, tr, db)) { processedCount++; }
                                    }
                                    else if (mode == GenerationMode.PolylineOnly)
                                    {
                                        if (extrusionData.OuterLoop == null || extrusionData.Id == null)
                                        {
                                            continue;
                                        }
                                        if (CreateBlockElement(extrusionData, btr, tr, db)) { processedCount++; }
                                    }
                                }

                                // deal with extrusion3dAlongPolyline data
                                else if (item is DetailedExtrusion3dAlongPolylineData extrusion3dAlongPolylineData)
                                {
                                    if (mode == GenerationMode.Solid)
                                    {
                                        if (Create3dExtrusionAlongPolylineElement(extrusion3dAlongPolylineData, btr, tr, db)) { processedCount++; }
                                    }
                                }

                                // deal with facetedBrep data
                                else if (item is DetailedExtrusionFacetedBrepData facetedBrepData)
                                {
                                    if (mode == GenerationMode.Solid)
                                    {
                                        if (CreateFacetedBrepElement(facetedBrepData, btr, tr, db)) { processedCount++; }
                                    }
                                }

                                // deal with arc2d data
                                else if (item is DetailedArc2dData arc2dData)
                                {
                                    if (mode == GenerationMode.Solid)
                                    {
                                        if (CreateArc2dElement(arc2dData, btr, tr, db)) { processedCount++; }
                                    }
                                }

                                // deal with sweptDisc data
                                else if (item is DetailedSweptDiscData sweptDiscData)
                                {
                                    if (mode == GenerationMode.Solid)
                                    {
                                        if (CreateSweptDiscElement(sweptDiscData, btr, tr, db)) { processedCount++; }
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
                //ed.WriteMessage($"\nFATAL ERROR during element creation: {ex.Message}\n{ex.StackTrace}");
            }
            finally
            {
                elementCreationProgress.Stop();
            }
        }


        public static void GenerateElementsCore(ElementFilter filter, GenerationMode mode)
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;

            Autodesk.AutoCAD.ApplicationServices.Core.Application.UpdateScreen();

            List<IDrawableData> allDataToDraw = new() { };
            JObject? data = null;

            try
            {
                data = JsonDataLoader.LoadRootJson(ed);
                if (data == null)
                {
                    return;
                }

                //allDataToDraw = JsonDataExtractor.GetMappedData(data, filter).ToList();
                allDataToDraw = JsonDataExtractor.GetMappedData(data).ToList();

                if (allDataToDraw.Count == 0)
                {
                    ed.WriteMessage("\nNo drawable elements found in JSON file.");
                    return;
                }
            }
            catch (System.Exception ex)
            {
                return;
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
                            try
                            {
                                // deal with polyline3d data
                                if (item is DetailedPolyline3dData polylineData)
                                {
                                    if (mode != GenerationMode.Solid)
                                    {
                                        DrawPolyline3dWithTransforms(polylineData, data, btr, tr, db);
                                    }
                                }

                                // deal with extrusion data
                                else if (item is DetailedExtrusionData extrusionData)
                                {
                                    if (mode == GenerationMode.Solid)
                                    {
                                        if (Create2dExtrusionElement(extrusionData, btr, tr, db)) { processedCount++; }
                                    }
                                    else if (mode == GenerationMode.PolylineOnly)
                                    {
                                        if (extrusionData.OuterLoop == null || extrusionData.Id == null)
                                        {
                                            continue;
                                        }
                                        if (CreateBlockElement(extrusionData, btr, tr, db)) { processedCount++; }
                                    }
                                }

                                // deal with extrusion3dAlongPolyline data
                                else if (item is DetailedExtrusion3dAlongPolylineData extrusion3dAlongPolylineData)
                                {
                                    if (mode == GenerationMode.Solid)
                                    {
                                        if (Create3dExtrusionAlongPolylineElement(extrusion3dAlongPolylineData, btr, tr, db)) { processedCount++; }
                                    }
                                }

                                // deal with facetedBrep data
                                else if (item is DetailedExtrusionFacetedBrepData facetedBrepData)
                                {
                                    if (mode == GenerationMode.Solid)
                                    {
                                        if (CreateFacetedBrepElement(facetedBrepData, btr, tr, db)) { processedCount++; }
                                    }
                                }

                                // deal with arc2d data
                                else if (item is DetailedArc2dData arc2dData)
                                {
                                    if (mode == GenerationMode.Solid)
                                    {
                                        if (CreateArc2dElement(arc2dData, btr, tr, db)) { processedCount++; }
                                    }
                                }

                                // deal with sweptDisc data
                                else if (item is DetailedSweptDiscData sweptDiscData)
                                {
                                    if (mode == GenerationMode.Solid)
                                    {
                                        if (CreateSweptDiscElement(sweptDiscData, btr, tr, db)) { processedCount++; }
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
                //ed.WriteMessage($"\nFATAL ERROR during element creation: {ex.Message}\n{ex.StackTrace}");
            }
            finally
            {
                elementCreationProgress.Stop();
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

            //string geometryHash = GeometryHelpers.CalculatePolylineHash(rawPoints);
            //string blockName = $"PODIUM_PROF_{geometryHash}";
            string blockName = $"PODIUM_BLOCK_{extrusionData.Id}";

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

                Point3d currentOrigin = Point3d.Origin + finalTransform.Translation;
                double zCorrection = -currentOrigin.Z;
                Matrix3d correctionMatrix = Matrix3d.Displacement(new Vector3d(0.0, 0.0, zCorrection));

                finalTransform = correctionMatrix * finalTransform;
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

        public static bool Create2dExtrusionElement(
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

                            using (SweepOptions sweepOpts = new SweepOptions())
                            {
                                solid.CreateExtrudedSolid(profileRegion, extrusionVector, sweepOpts);
                            }

                            Matrix3d finalTransform = Matrix3d.Identity;
                            if (extrusionData.PlacementDataList != null && extrusionData.PlacementDataList.Any())
                            {
                                finalTransform = PlacementHelpers.CalculateCompositeMatrix(extrusionData.PlacementDataList);
                                solid.TransformBy(finalTransform);
                            }

                            string nature = extrusionData.Nature ?? "Default";
                            string type = extrusionData.Type ?? "Default";

                            AcColor layerColor = AcColor.FromColorIndex(ColorMethod.ByAci, 1);
                            string layerName = $"Podium_{nature}_{type}";

                            ObjectId layerId = PropertyHelpers.CheckOrCreateLayer(tr, db, layerName, layerColor);
                            solid.LayerId = layerId;
                            string colorHex = extrusionData.Color ?? "#FFFFFF";
                            solid.Color = ColorHelper.HexToAcadColor(colorHex);

                            btr.AppendEntity(solid);
                            tr.AddNewlyCreatedDBObject(solid, true);

                            ResultBuffer xdata = PropertyHelpers.CreateXData(GlobalConstants.PODIUM_APP_NAME, extrusionData);
                            solid.XData = xdata;

                            return true;
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                //ed.WriteMessage($"\n*** DEBUG CRASH: FAILED: {ex.Message} ***");
                return false;
            }
        }

        public static bool Create3dExtrusionAlongPolylineElement(
            DetailedExtrusion3dAlongPolylineData extrusion3dAlongPolylineData,
            BlockTableRecord btr,
            Transaction tr,
            Database db
        )
            {
                var ed = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument.Editor;

                Matrix3d finalTransform = Matrix3d.Identity;
                if (extrusion3dAlongPolylineData.PlacementDataList != null && extrusion3dAlongPolylineData.PlacementDataList.Any())
                {
                    finalTransform = PlacementHelpers.CalculateCompositeMatrix(extrusion3dAlongPolylineData.PlacementDataList);
                }

                List<Point3d> points = GeometryHelpers.ConvertOuterLoopToPoints(extrusion3dAlongPolylineData.OuterLoop)
                    .Select(p => new Point3d(p.X, p.Y, 0.0))
                    .ToList();

                if (points.Count < 3)
                {
                    return false;
                }

                List<Point3d> pathPoints = GeometryHelpers.ConvertPathTo3DPoints(extrusion3dAlongPolylineData.ExtrusionPath)
                    .Select(p => new Point3d(p.X, p.Y, p.Z))
                    .ToList();

                if (pathPoints.Count < 2)
                {
                    return false;
                }

                for (int i = 0; i < pathPoints.Count; i++)
                {
                    pathPoints[i] = pathPoints[i].TransformBy(finalTransform);
                }

                if (pathPoints[0].IsEqualTo(pathPoints[1]))
                {
                    return false;
                }

                Point3d ptStartTransformed = pathPoints[0];
                Vector3d directionVector = (pathPoints[1] - ptStartTransformed).GetNormal();
                Vector3d worldX = Vector3d.XAxis;
                Vector3d worldZ = Vector3d.ZAxis;

                if (Math.Abs(directionVector.DotProduct(worldX)) > 0.999)
                {
                    Matrix3d correctionMatrix = Matrix3d.Rotation(Math.PI / 2.0, worldZ, Point3d.Origin);

                    for (int i = 0; i < points.Count; i++)
                    {
                        points[i] = points[i].TransformBy(correctionMatrix);
                    }
                }

                Vector3d newZ = directionVector;
                Vector3d upVector = worldZ;

                if (Math.Abs(newZ.DotProduct(worldZ)) > 0.999)
                {
                    upVector = Vector3d.YAxis;
                }

                Vector3d newX = upVector.CrossProduct(newZ).GetNormal();
                Vector3d newY = newZ.CrossProduct(newX).GetNormal();

                Matrix3d profilePlacementMatrix = Matrix3d.AlignCoordinateSystem(
                    Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                    ptStartTransformed, newX, newY, newZ
                );

                try
                {
                    for (int i = 0; i < points.Count; i++)
                    {
                        points[i] = points[i].TransformBy(profilePlacementMatrix);
                    }

                    using (Polyline3d poly3dProfile = new Polyline3d(
                        Poly3dType.SimplePoly,
                        new Point3dCollection(points.ToArray()),
                        true)
                    )
                    {
                        DBObjectCollection curves = new DBObjectCollection();
                        curves.Add((DBObject)poly3dProfile.Clone());

                        DBObjectCollection regions = AcRegion.CreateFromCurves(curves);
                        curves.Dispose();

                        if (regions.Count == 0)
                        {
                            return false;
                        }

                        using (AcRegion profileRegion = (AcRegion)regions[0])
                        using (Polyline3d sweepPath = new Polyline3d(
                            Poly3dType.SimplePoly,
                            new Point3dCollection(pathPoints.ToArray()),
                            false)
                        )
                        using (Solid3d solid = new Solid3d())
                        {
                            SweepOptionsBuilder sob = new SweepOptionsBuilder
                            {
                                BasePoint = ptStartTransformed,
                                Bank = true
                            };

                            using (SweepOptions sweepOpts = sob.ToSweepOptions())
                            {
                                solid.CreateSweptSolid(profileRegion, sweepPath, sweepOpts);
                            }

                            string nature = extrusion3dAlongPolylineData.Nature ?? "Default";
                            string type = extrusion3dAlongPolylineData.Type ?? "Default";
                            string layerName = $"Podium_{nature}_{type}";

                            AcColor layerColor = AcColor.FromColorIndex(ColorMethod.ByAci, 1);
                            ObjectId layerId = PropertyHelpers.CheckOrCreateLayer(tr, db, layerName, layerColor);
                            solid.LayerId = layerId;

                            string colorHex = extrusion3dAlongPolylineData.Color ?? "#FFFFFF";
                            solid.Color = ColorHelper.HexToAcadColor(colorHex);

                            // 9. Add Entity to Database
                            btr.AppendEntity(solid);
                            tr.AddNewlyCreatedDBObject(solid, true);

                            ResultBuffer xdata = PropertyHelpers.CreateXData(GlobalConstants.PODIUM_APP_NAME, extrusion3dAlongPolylineData);
                            solid.XData = xdata;

                            regions.Dispose();
                            return true;
                        }
                    }
                }
                catch (System.Exception ex)
                {
                    // Re-throw or log the error carefully
                    ed.WriteMessage($"\n*** ERROR Creating 3D Extrusion ({extrusion3dAlongPolylineData.Id}): {ex.Message} ***");
                    return false;
                }
            }

            public static bool CreateFacetedBrepElement(
            DetailedExtrusionFacetedBrepData facetedBrepData,
            BlockTableRecord btr,
            Transaction tr,
            Database db
        )
        {
            var ed = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument.Editor;

            try
            {
                PolyFaceData polyFaceData = GeometryHelpers.ConvertFacesToPolyFaceData(facetedBrepData.Faces);
                if (polyFaceData.Vertices.Count == 0)
                {
                    ed.WriteMessage($"\n*** Skipping FacetedBrep ({facetedBrepData.Id}): no vertices ***");
                    return false;
                }

                using (PolyFaceMesh pfm = new PolyFaceMesh())
                {
                    btr.AppendEntity(pfm);
                    tr.AddNewlyCreatedDBObject(pfm, true);

                    foreach (Point3d pt in polyFaceData.Vertices)
                    {
                        PolyFaceMeshVertex pfmv = new PolyFaceMeshVertex(pt);
                        pfm.AppendVertex(pfmv);
                        tr.AddNewlyCreatedDBObject(pfmv, true);
                    }

                    foreach (int[] indices in polyFaceData.FaceIndices)
                    {
                        if (indices.Length < 3) continue;

                        FaceRecord fr = new FaceRecord(
                            (short)indices[0],
                            (short)indices[1],
                            (short)indices[2],
                            indices.Length > 3 ? (short)indices[3] : (short)0
                        );

                        pfm.AppendFaceRecord(fr);
                        tr.AddNewlyCreatedDBObject(fr, true);
                    }

                    if (facetedBrepData.PlacementDataList?.Any() == true)
                    {
                        Matrix3d finalTransform = PlacementHelpers.CalculateCompositeMatrix(facetedBrepData.PlacementDataList);
                        pfm.TransformBy(finalTransform);
                    }

                    string nature = facetedBrepData.Nature ?? "Default";
                    string type = facetedBrepData.Type ?? "Default";
                    string layerName = $"Podium_{nature}_{type}";
                    AcColor layerColor = AcColor.FromColorIndex(ColorMethod.ByAci, 1);
                    ObjectId layerId = PropertyHelpers.CheckOrCreateLayer(tr, db, layerName, layerColor);
                    pfm.LayerId = layerId;

                    string colorHex = facetedBrepData.Color ?? "#FFFFFF";
                    pfm.Color = ColorHelper.HexToAcadColor(colorHex);

                    ResultBuffer xdata = PropertyHelpers.CreateXData(GlobalConstants.PODIUM_APP_NAME, facetedBrepData);
                    pfm.XData = xdata;

                    return true;
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n*** ERROR Creating Faceted Brep ({facetedBrepData.Id}): {ex.Message} ***");
                return false;
            }

            return false;
        }

        public static bool CreateArc2dElement(
            DetailedArc2dData arc2DData,
            BlockTableRecord btr,
            Transaction tr,
            Database db
        )
        {
            var ed = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument.Editor;

            try
            {
                Point3d centerPt = GeometryHelpers.ConvertJTokenToPoint3d(arc2DData.Center);

                Point3d center2D = new Point3d(centerPt.X, centerPt.Y, 0.0);
                double radius = arc2DData.Radius;
                double depth = arc2DData.Depth;
                Vector3d extrusionVector = Vector3d.ZAxis * depth;

                DBObjectCollection regions = new DBObjectCollection();
                using (Circle circle = new Circle(center2D, Vector3d.ZAxis, radius))
                {
                    DBObjectCollection curves = new DBObjectCollection();
                    curves.Add(circle);

                    regions = AcRegion.CreateFromCurves(curves);
                    curves.Dispose();
                }

                if (regions.Count == 0)
                {
                    ed.WriteMessage($"\nWarning: Could not create region from arc profile for ID: {arc2DData.Id}");
                    if (regions != null) regions.Dispose();
                    return false;
                }

                using (AcRegion profileRegion = (AcRegion)regions[0])
                {
                    using (Solid3d solid = new Solid3d())
                    {
                        using (SweepOptions sweepOpts = new SweepOptions())
                        {
                            solid.CreateExtrudedSolid(profileRegion, extrusionVector, sweepOpts);
                        }

                        Matrix3d finalTransform = Matrix3d.Identity;
                        if (arc2DData.PlacementDataList != null && arc2DData.PlacementDataList.Any())
                        {
                            finalTransform = PlacementHelpers.CalculateCompositeMatrix(arc2DData.PlacementDataList);
                            solid.TransformBy(finalTransform);
                        }

                        string nature = arc2DData.Nature ?? "Default";
                        string type = arc2DData.Type ?? "Default";
                        string layerName = $"Podium_{nature}_{type}";

                        AcColor layerColor = AcColor.FromColorIndex(ColorMethod.ByAci, 1);
                        ObjectId layerId = PropertyHelpers.CheckOrCreateLayer(tr, db, layerName, layerColor);
                        solid.LayerId = layerId;

                        string colorHex = arc2DData.Color ?? "#FFFFFF";
                        solid.Color = ColorHelper.HexToAcadColor(colorHex);

                        btr.AppendEntity(solid);
                        tr.AddNewlyCreatedDBObject(solid, true);

                        ResultBuffer xdata = PropertyHelpers.CreateXData(GlobalConstants.PODIUM_APP_NAME, arc2DData);
                        solid.XData = xdata;

                        return true;
                    }
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n*** ERROR Creating Arc2D Element ({arc2DData.Id}): {ex.Message} ***");
                return false;
            }
        }

        public static bool CreateSweptDiscElement(
            DetailedSweptDiscData sweptDiscData,
            BlockTableRecord btr,
            Transaction tr,
            Database db
        )
        {
            var ed = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument.Editor;

            try
            {
                Matrix3d finalTransform = Matrix3d.Identity;
                if (sweptDiscData.PlacementDataList != null && sweptDiscData.PlacementDataList.Any())
                {
                    finalTransform = PlacementHelpers.CalculateCompositeMatrix(sweptDiscData.PlacementDataList);
                }

                Point3d startPoint = GeometryHelpers.ConvertJTokenToPoint3d(sweptDiscData.StartPoint);
                Point3d endPoint = GeometryHelpers.ConvertJTokenToPoint3d(sweptDiscData.EndPoint);

                startPoint = startPoint.TransformBy(finalTransform);
                endPoint = endPoint.TransformBy(finalTransform);

                if (startPoint.IsEqualTo(endPoint))
                {
                    ed.WriteMessage($"\n*** ERROR Creating SweptDisc Element ({sweptDiscData.Id}): Path length is zero (StartPoint == EndPoint). ***");
                    return false;
                }

                Vector3d pathDir = endPoint - startPoint;

                double radius = sweptDiscData.Radius;
                if (radius <= 0.0)
                {
                    ed.WriteMessage($"\n*** ERROR Creating SweptDisc Element ({sweptDiscData.Id}): Radius is zero or negative. ***");
                    return false;
                }

                using (Line pathCurve = new Line(startPoint, endPoint))
                {
                    using (Circle profileCircle = new Circle(startPoint, pathDir, radius))
                    {
                        DBObjectCollection curves = new DBObjectCollection();
                        curves.Add((DBObject)profileCircle.Clone());
                        DBObjectCollection regions = AcRegion.CreateFromCurves(curves);

                        curves.Dispose();

                        if (regions.Count == 0)
                        {
                            ed.WriteMessage($"\nWarning: Could not create region from circle profile for ID: {sweptDiscData.Id}");
                            if (regions != null) regions.Dispose();
                            return false;
                        }

                        using (AcRegion profileRegion = (AcRegion)regions[0])
                        {
                            using (Solid3d solid = new Solid3d())
                            {
                                using (SweepOptions sweepOpts = new SweepOptions())
                                {
                                    solid.CreateSweptSolid(profileRegion, pathCurve, sweepOpts);
                                }

                                string nature = sweptDiscData.Nature ?? "Default";
                                string type = sweptDiscData.Type ?? "Default";
                                string layerName = $"Podium_{nature}_{type}";

                                AcColor layerColor = AcColor.FromColorIndex(ColorMethod.ByAci, 1);
                                ObjectId layerId = PropertyHelpers.CheckOrCreateLayer(tr, db, layerName, layerColor);
                                solid.LayerId = layerId;

                                string colorHex = sweptDiscData.Color ?? "#FFFFFF";
                                solid.Color = ColorHelper.HexToAcadColor(colorHex);

                                btr.AppendEntity(solid);
                                tr.AddNewlyCreatedDBObject(solid, true);

                                ResultBuffer xdata = PropertyHelpers.CreateXData(GlobalConstants.PODIUM_APP_NAME, sweptDiscData);
                                solid.XData = xdata;

                                regions.Dispose();

                                return true;
                            }
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\n*** ERROR Creating SweptDisc Element ({sweptDiscData.Id}): {ex.Message} ***");
                return false;
            }
        }
    }
}