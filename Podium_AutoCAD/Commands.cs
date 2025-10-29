using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using PodiumLogic.Data;
using PodiumLogic.Processing;
using PodiumLogic.Utils;
using static Podium_AutoCAD.JsonHelper;
using AcadApp = Autodesk.AutoCAD.ApplicationServices.Application;
using OpenMode = Autodesk.AutoCAD.DatabaseServices.OpenMode;

[assembly: CommandClass(typeof(Podium_AutoCAD.Commands))]
[assembly: ExtensionApplication(typeof(Podium_AutoCAD.Commands))]

namespace Podium_AutoCAD
{
    public enum GenerationMode
    {
        // Mode 1: Creates solids for all elements
        Solid = 1,
        // Mode 2: Create polylines for building sections only
        PolylineOnly = 2
    }

    public delegate bool ElementFilter(IDrawableData item);

    public class Commands : IExtensionApplication
    {
        // Static fields for state management
        private static string _selectedJsonPath = string.Empty;
        private static string _bearerToken = string.Empty;
        private const double PositionTolerance = 1e-4;

        public static string SelectedJsonPath
        {
            get { return _selectedJsonPath; }
            private set { _selectedJsonPath = value; }
        }

        public static string BearerToken
        {
            get { return _bearerToken; }
            private set { _bearerToken = value; }
        }

        // --- IExtensionApplication Members ---
        public void Initialize()
        {
            var palette = PodiumPalette.Instance;
        }

        public void Terminate() { }

        // ----------------------------------------------------------------------------------
        // COMMAND METHOD DEFINITIONS
        // ----------------------------------------------------------------------------------

        [CommandMethod("PODIUM_SHOWPANEL", CommandFlags.Modal)]
        public static void ShowPodiumPanelCommand()
        {
            PodiumPalette.Instance.Visible = true;
        }

        [CommandMethod("PODIUM_HIDEPANEL", CommandFlags.Modal)]
        public static void HidePodiumPanelCommand()
        {
            PodiumPalette.Instance.Visible = false;
        }

        [CommandMethod("PODIUM_SETFILEPATH")]
        public static void SetJsonFilePath()
        {
            OpenFileDialog openDialog = new OpenFileDialog
            {
                Filter = "JSON Files (*.json)|*.json|All Files (*.*)|*.*"
            };

            var ed = AcadApp.DocumentManager.MdiActiveDocument.Editor;
            System.Windows.Forms.IWin32Window acadOwner = new AcadWin32Window(AcadApp.MainWindow.Handle);

            if (openDialog.ShowDialog(acadOwner) == DialogResult.OK)
            {
                SelectedJsonPath = openDialog.FileName;
                ed.WriteMessage($"\nFile selected successfully: {SelectedJsonPath}");
            }
            else
            {
                ed.WriteMessage("\nJSON file selection cancelled.");
                SelectedJsonPath = string.Empty;
            }
        }

        private static void GenerateElementsCore(ElementFilter filter, GenerationMode mode)
        {
            var doc = AcadApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;

            ed.WriteMessage($"\n--- DEBUG: Starting {mode} Creation ---");
            AcadApp.UpdateScreen();

            ProgressMeter dataLoadProgress = new ProgressMeter();
            List<IDrawableData> allDataToDraw = null;
            JObject data = null;

            try
            {
                dataLoadProgress.Start("Reading and Mapping JSON Data...");
                AcadApp.UpdateScreen();

                data = JsonDataLoader.LoadRootJson(ed);
                if (data == null)
                {
                    return;
                }

                allDataToDraw = JsonDataExtractor.GetMappedData(data).ToList();

                if (!allDataToDraw.Any())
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

            ProgressMeter elementCreationProgress = new ProgressMeter();
            int totalItems = allDataToDraw.Count;
            int processedCount = 0;

            string entityType = mode == GenerationMode.Solid ? "Solids" : "Polylines";

            elementCreationProgress.Start($"Creating AutoCAD {entityType}");
            elementCreationProgress.SetLimit(totalItems);

            try
            {
                using (DocumentLock docLock = doc.LockDocument())
                {
                    PropertyHelper.EnsureRegAppExists(db, ed);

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
                                bool success = false;

                                if (item is DetailedExtrusionData extrusionData)
                                {
                                    if (mode == GenerationMode.Solid)
                                    {
                                        if (PodiumProcessor.CreatePodiumElement(extrusionData, data, btr, tr, db)) { processedCount++; success = true; }
                                    }
                                    else if (mode == GenerationMode.PolylineOnly)
                                    {
                                        if (PodiumProcessor.CreateTrackingPolyline(extrusionData, data, btr, tr, db)) { processedCount++; success = true; }
                                    }
                                }
                                else if (item is DetailedPolyline3dData polylineData)
                                {
                                    if (mode != GenerationMode.Solid)
                                    {
                                        PodiumProcessor.DrawPolyline3dWithTransforms(polylineData, data, btr, tr, db);
                                    }
                                }

                                //if (success)
                                //{
                                //    ed.WriteMessage($"\nDEBUG: Element {item.Id} SUCCEEDED.");
                                //}
                                //else
                                //{
                                //    ed.WriteMessage($"\nDEBUG: Element {item.Id} FAILED silently (check inner logic).");
                                //}
                                //AcadApp.UpdateScreen();
                            }
                            catch (Autodesk.AutoCAD.Runtime.Exception aex) when ((int)aex.ErrorStatus == -5005)
                            {
                                ed.WriteMessage("\nOperation cancelled by user (ESC). Changes aborted.");
                                tr.Abort();
                                elementCreationProgress.Stop();
                                return;
                            }
                            catch (System.Exception ex)
                            {
                                //ed.WriteMessage($"\nWarning: Skipping element {item.Id} due to error: {ex.Message}");
                                continue;
                            }
                            finally
                            {
                                elementCreationProgress.MeterProgress();
                            }
                        }

                        //ed.WriteMessage("\nDEBUG: Attempting Transaction Commit...");
                        //AcadApp.UpdateScreen();

                        tr.Commit();

                        //ed.WriteMessage("\nDEBUG: Transaction Committed successfully.");
                        //AcadApp.UpdateScreen();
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
                //AcadApp.UpdateScreen();
            }
        }

        [CommandMethod("PODIUM_GENERATEALLELEMENTS", CommandFlags.Modal | CommandFlags.Session)]
        public static void GenerateAllElements()
        {
            GenerateElementsCore(FilterHelpers.SolidCreationFilter, GenerationMode.Solid);
        }

        [CommandMethod("PODIUM_GENERATEBUILDINGSECTIONS", CommandFlags.Modal | CommandFlags.Session)]
        public static void GenerateTrackingPolylines()
        {
            GenerateElementsCore(FilterHelpers.TrackingFilter, GenerationMode.PolylineOnly);
        }

        [CommandMethod("PODIUM_CHECKPLACEMENT", CommandFlags.Modal)]
        public static void CheckPlacement()
        {
            var doc = AcadApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;
            int changedCount = 0;

            ed.WriteMessage("\n--- Starting Placement Check & JSON Update ---");

            // 1. LOAD JSON using the shared loader
            JObject jsonRoot = JsonDataLoader.LoadRootJson(ed);
            if (jsonRoot == null) return;

            using (DocumentLock docLock = doc.LockDocument())
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = tr.GetObject(db.BlockTableId, OpenMode.ForRead) as BlockTable;
                BlockTableRecord btr = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead) as BlockTableRecord;

                foreach (ObjectId objId in btr)
                {
                    if (objId.ObjectClass.Name != "AcDbPolyline") continue;

                    Polyline poly = null;
                    try
                    {
                        poly = tr.GetObject(objId, OpenMode.ForRead) as Polyline;
                        if (poly == null || poly.NumberOfVertices < 2) continue;

                        // 2. RETRIEVE ORIGINAL DATA (from XData)
                        OriginalPlacementData originalData = PolylineHelpers.GetOriginalPlacementData(poly, tr);
                        if (!originalData.IsValid) continue;

                        // 3. CALCULATE CURRENT VALUES
                        Point3d currentCenter = PolylineHelpers.GetCentroidWCS(poly);
                        Point3d currentP0 = poly.GetPoint3dAt(0);
                        Point3d currentP1 = poly.GetPoint3dAt(1);

                        // 4. CHECK FOR CHANGE
                        if (PolylineHelpers.HasPlacementChanged(poly, originalData))
                        {
                            changedCount++;

                            // 5. CALCULATE ALL DELTAS (Translation, Rotation, Scale)

                            // A. Translation Delta (Centroid-based, for stable placement anchoring)
                            Vector3d translationDelta = originalData.Center.GetVectorTo(currentCenter);

                            // B. Orientation Vectors (P0 to P1 - Standard direction)
                            Vector3d originalVector = originalData.P0.GetVectorTo(originalData.P1);
                            Vector3d currentVector = currentP0.GetVectorTo(currentP1);

                            // C. Rotation Delta (SIGNED Angle change in Radians)
                            // 1. Calculate the raw angle required to rotate originalVector TO currentVector (Original Order)
                            double rawDelta = originalVector.GetAngleTo(currentVector, Vector3d.ZAxis);

                            // 2. Flip the sign to correct the inversion that happens when saving/loading.
                            double rotationDeltaRad = -rawDelta;

                            // D. Scale Factor (Length ratio)
                            double lengthOriginal = originalVector.Length;
                            double lengthCurrent = currentVector.Length;

                            double scaleFactor;
                            if (lengthOriginal < 1e-8)
                            {
                                ed.WriteMessage($"\n  !!! WARNING: Original reference vector length is near zero ({lengthOriginal:F8}). Assuming no change. !!!");
                                rotationDeltaRad = 0.0;
                                scaleFactor = 1.0;
                            }
                            else
                            {
                                scaleFactor = lengthCurrent / lengthOriginal;
                            }

                            // 6. LOG CHANGES 
                            ed.WriteMessage($"\n\n!!! PLACEMENT CHANGED: {originalData.Id} (Handle: {poly.Handle}) !!!");
                            ed.WriteMessage($"  Center (ORIGINAL): X:{originalData.Center.X:F3}, Y:{originalData.Center.Y:F3}");
                            ed.WriteMessage($"  Center (CURRENT):  X:{currentCenter.X:F3}, Y:{currentCenter.Y:F3}");
                            ed.WriteMessage($"  TRANSLATION DELTA: X:{translationDelta.X:F6}, Y:{translationDelta.Y:F6}, Z:{translationDelta.Z:F6}");
                            ed.WriteMessage($"  ROTATION DELTA (Deg): {rotationDeltaRad * (180.0 / System.Math.PI):F4}");
                            ed.WriteMessage($"  SCALE FACTOR: {scaleFactor:F6}");

                            // 7. UPDATE THE IN-MEMORY JSON COPY
                            bool jsonUpdated = JsonHelper.UpdateElementPlacementInJson(
                                ref jsonRoot,
                                originalData.Id,
                                translationDelta,
                                rotationDeltaRad,
                                scaleFactor,
                                ed
                            );

                            if (jsonUpdated)
                            {
                                ed.WriteMessage($"  -> JSON Placement successfully updated for {originalData.Id}.");
                            }
                            else
                            {
                                ed.WriteMessage($"  -> WARNING: Failed to find/update JSON placement for {originalData.Id}.");
                            }

                            // 8. Visual Feedback in CAD
                            poly.UpgradeOpen();
                            poly.Color = Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci, 1);
                            poly.DowngradeOpen();
                        }
                    }
                    catch (System.Exception ex)
                    {
                        ed.WriteMessage($"\nError processing entity {objId.Handle}: {ex.Message}");
                    }
                }

                tr.Commit();
            } // End of Transaction

            // 9. SAVE THE MODIFIED JSON (Outside the transaction)
            if (changedCount > 0)
            {
                ed.WriteMessage($"\n\n{changedCount} elements had placement changes. Saving modified JSON...");
                JsonDataLoader.SaveModifiedJson(jsonRoot, ed);
            }
            else
            {
                ed.WriteMessage("\n\nNo element placements were changed. JSON file not modified.");
            }
        }
        public class AcadWin32Window : System.Windows.Forms.IWin32Window
        {
            private readonly System.IntPtr _handle;
            public AcadWin32Window(System.IntPtr handle)
            {
                _handle = handle;
            }
            public System.IntPtr Handle => _handle;
        }
    }
}