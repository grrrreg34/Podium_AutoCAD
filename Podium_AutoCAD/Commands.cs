using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Newtonsoft.Json.Linq;
using PodiumLogic.Data;
using PodiumLogic.Processing;
using PodiumLogic.Utils;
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

            if (string.IsNullOrEmpty(Commands.SelectedJsonPath))
            {
                ed.WriteMessage("\nError: No Json filepath has been set yet. Please run PODIUM_SETFILEPATH.");
                return;
            }

            ed.WriteMessage($"\n--- DEBUG: Starting {mode} Creation ---");
            AcadApp.UpdateScreen();

            ProgressMeter dataLoadProgress = new ProgressMeter();
            List<IDrawableData> allDataToDraw = null;
            JObject data = null;
            try
            {
                dataLoadProgress.Start("Reading and Mapping JSON Data...");
                AcadApp.UpdateScreen();
                allDataToDraw = JsonDataExtractor.GetMappedData(Commands.SelectedJsonPath).ToList();
                if (!allDataToDraw.Any())
                {
                    ed.WriteMessage("\nNo drawable elements found in JSON file.");
                    return;
                }
                string jsonContent = System.IO.File.ReadAllText(Commands.SelectedJsonPath);
                data = JObject.Parse(jsonContent);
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

            ed.WriteMessage("\n--- Starting Placement Check ---");

            try
            {
                // 1. Acquire the Document Lock
                using (DocumentLock docLock = doc.LockDocument())
                {
                    // 2. Start a Transaction (Read/Write is needed to check entity properties)
                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        // Get Model Space for Read (we may need to open entities for Write later)
                        BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                        BlockTableRecord btr = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                        // 3. Iterate through all entities in Model Space
                        foreach (ObjectId objId in btr)
                        {
                            if (objId.ObjectClass.Name != "AcDbPolyline")
                                continue;

                            // Open the Polyline for Read
                            Polyline poly = tr.GetObject(objId, OpenMode.ForRead) as Polyline;
                            if (poly == null) continue;

                            // 4. Retrieve Original Placement Data (from XData)
                            OriginalPlacementData originalData = PolylineHelpers.GetOriginalPlacementData(poly, tr);

                            if (!originalData.IsValid) continue;
                            Point3d currentCenter = PolylineHelpers.GetCentroidWCS(poly);
                            Point3d currentP0 = poly.GetPoint3dAt(0);
                            Point3d currentP1 = poly.GetPoint3dAt(1);

                            // 5. Compare Current Placement to Original XData
                            if (PolylineHelpers.HasPlacementChanged(poly, originalData))
                            {
                                // Placement has changed!
                                changedCount++;

                                // =========================================================
                                // 1. CALCULATE DELTAS
                                // =========================================================

                                // A. Translation Delta (Difference vector)
                                Vector3d translationDelta = originalData.Center.GetVectorTo(currentCenter);

                                // B. Rotation Delta (Angle difference)
                                Vector3d originalVector = originalData.P1.GetVectorTo(originalData.P0);
                                Vector3d currentVector = currentP1.GetVectorTo(currentP0);
                                double rotationDelta = currentVector.GetAngleTo(originalVector); // Angle in radians
                                double rotationDeltaDeg = rotationDelta * (180.0 / System.Math.PI); // Angle in degrees

                                // C. Scale Delta (Length difference)
                                double lengthOriginal = originalVector.Length;
                                double lengthCurrent = currentVector.Length;
                                double scaleDelta = lengthCurrent - lengthOriginal;

                                // =========================================================
                                // 2. LOG DELTAS
                                // =========================================================

                                ed.WriteMessage($"\n\n!!! PLACEMENT CHANGED: {originalData.Id} (Handle: {poly.Handle}) !!!");

                                // Log Translation
                                ed.WriteMessage($"\n  TRANSLATION DELTA (X, Y, Z): ({translationDelta.X:F6}, {translationDelta.Y:F6}, {translationDelta.Z:F6})");

                                // Log Rotation
                                ed.WriteMessage($"\n  ROTATION DELTA (Degrees): {rotationDeltaDeg:F4}");

                                // Log Scale
                                ed.WriteMessage($"\n  SCALE DELTA (Length Change): {scaleDelta:F6}");

                                poly.UpgradeOpen();
                                poly.Color = ColorHelper.HexToAcadColor("#FF0000");
                                poly.DowngradeOpen();
                            }
                        }

                        tr.Commit();
                    }
                }
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\nFATAL ERROR during placement check: {ex.Message}");
            }
            finally
            {
                ed.WriteMessage($"\n--- Finished Placement Check: Found {changedCount} changed elements. ---");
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