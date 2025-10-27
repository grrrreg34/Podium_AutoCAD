using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Windows;
using Microsoft.VisualBasic;
using Newtonsoft.Json.Linq;
using PodiumLogic.Constants;
using PodiumLogic.Data;
using PodiumLogic.Processing;
using PodiumLogic.Utils;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Web;
using System.Windows.Forms;
using System.Windows.Media.Imaging;
using AcadApp = Autodesk.AutoCAD.ApplicationServices.Application;
using ColorHelper = PodiumLogic.Utils.ColorHelper;
using Constants = PodiumLogic.Constants;
using PropertyHelper = PodiumLogic.Utils.PropertyHelper;
using OpenMode = Autodesk.AutoCAD.DatabaseServices.OpenMode;

[assembly: CommandClass(typeof(Podium_AutoCAD.Commands))]
[assembly: ExtensionApplication(typeof(Podium_AutoCAD.Commands))]

namespace Podium_AutoCAD
{
    // --------------------------------------------------------------------------
    // AUTHENTICATION LISTENER
    // --------------------------------------------------------------------------
    public static class AuthListener
    {
        public const string RedirectUrl = "http://localhost:54321/callback/";

        public static async Task<string> StartListenerAndGetTokenAsync()
        {
            var listener = new HttpListener();
            listener.Prefixes.Add(RedirectUrl);
            listener.Start();

            var context = await listener.GetContextAsync();

            // Send simple response to close browser tab
            var response = context.Response;
            string responseString = "<html><body>Login successful. You may close this window.</body></html>";
            byte[] buffer = System.Text.Encoding.UTF8.GetBytes(responseString);
            response.ContentLength64 = buffer.Length;
            response.OutputStream.Write(buffer, 0, buffer.Length);
            response.OutputStream.Close();

            listener.Stop();

            // Extract the token
            var query = System.Web.HttpUtility.ParseQueryString(context.Request.Url.Query);
            string token = query.Get("token");

            return token;
        }
    }

    // --------------------------------------------------------------------------
    // SETUP AND COMMANDS
    // --------------------------------------------------------------------------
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

        [CommandMethod("PODIUM_LOGIN", CommandFlags.Modal)]
        public static void PodiumLoginCommand()
        {
            var doc = AcadApp.DocumentManager.MdiActiveDocument;
            var ed = doc.Editor;

            // Use RunAsync to safely execute asynchronous network code
            // Assumes AcApSrv.dll is referenced (or a NuGet package providing RunAsync)
            //doc.RunAsync(async () =>
            //{
            //    try
            //    {
            //        ed.WriteMessage("\nStarting web login process. Please check your browser...");

            //        // 1. Start the listener in the background
            //        var listenerTask = AuthListener.StartListenerAndGetTokenAsync();

            //        // 2. Launch the browser (using a generic URL for now)
            //        string loginUrl = $"https://your.webtool.com/login?redirect_uri={AuthListener.RedirectUrl}";
            //        Process.Start(loginUrl);

            //        // 3. Wait for the token
            //        string token = await listenerTask;

            //        if (!string.IsNullOrEmpty(token))
            //        {
            //            BearerToken = token; // Store the token
            //            ed.WriteMessage("\nLogin successful. Bearer Token acquired.");
            //        }
            //        else
            //        {
            //            ed.WriteMessage("\nLogin failed or token not received.");
            //        }
            //    }
            //    catch (System.Exception ex)
            //    {
            //        ed.WriteMessage($"\nLogin error: {ex.Message}");
            //    }
            //});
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

        [CommandMethod("PODIUM_GENERATEALLELEMENTS", CommandFlags.Modal | CommandFlags.Session)]
        public static void GenerateAllElements()
        {
            var doc = AcadApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;

            if (string.IsNullOrEmpty(Commands.SelectedJsonPath))
            {
                ed.WriteMessage("\nError: No Json filepath has been set yet. Please run PODIUM_SETFILEPATH.");
                return;
            }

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
                    ed.WriteMessage("\nNo drawable elements found in JSON file (extrusions, polylines, etc.).");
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
            int processedSolidsCount = 0;

            elementCreationProgress.Start("Creating AutoCAD Elements");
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
                            try
                            {
                                if (item is DetailedExtrusionData extrusionData)
                                {
                                    if (PodiumProcessor.CreatePodiumElement(extrusionData, data, btr, tr, db))
                                    {
                                        processedSolidsCount++;
                                    }
                                }
                                else if (item is DetailedPolyline3dData polylineData)
                                {
                                    PodiumProcessor.DrawPolyline3dWithTransforms(polylineData, data, btr, tr, db);
                                }

                                elementCreationProgress.MeterProgress();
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
                                ed.WriteMessage($"\nWarning: Skipping element {item.Id} due to error: {ex.Message}");
                                continue;
                            }
                        }

                        tr.Commit();
                    }

                    ed.WriteMessage($"\n--- AutoCAD Geometry Creation Finished ---");
                    ed.WriteMessage($"\nSuccessfully created {processedSolidsCount} solids and {totalItems - processedSolidsCount} polylines.");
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

        [CommandMethod("PODIUM", "PODIUM_MOVEDCHECK", CommandFlags.Modal)]
        public static void MovedSolidPositions()
        {
            var doc = AcadApp.DocumentManager.MdiActiveDocument;
            var ed = doc.Editor;
            var db = doc.Database;
            int movedCount = 0;
            int checkedCount = 0;

            ed.WriteMessage("\n--- Starting Moved Element Check (Reporting X/Y Displacement) ---");

            using (doc.LockDocument())
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord btr = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                foreach (ObjectId id in btr)
                {
                    if (id.ObjectClass.DxfName != "3DSOLID")
                    {
                        continue;
                    }

                    Entity entity = (Entity)tr.GetObject(id, OpenMode.ForRead);

                    try
                    {
                        // 1. Get Original Position from XData (We assume PropertyHelper is available)
                        (string elementId, Point3d originalCenter) = PropertyHelper.GetOriginalCenterData(entity);

                        if (string.IsNullOrEmpty(elementId))
                        {
                            continue;
                        }
                        checkedCount++;

                        // 2. Get Current Position from the Bounding Box
                        Point3d currentCenterWCS = PropertyHelper.GetCenterPointWCS(entity);

                        // 3. Compare the two points
                        Tolerance tolerance = new Tolerance(PositionTolerance, PositionTolerance);

                        if (!originalCenter.IsEqualTo(currentCenterWCS, tolerance))
                        {
                            // --- Movement detected! Calculate displacement vector ---

                            // The vector from the original point to the current point
                            Vector3d displacement = originalCenter.GetVectorTo(currentCenterWCS);

                            // Only report if the magnitude of displacement is greater than the tolerance
                            // This handles cases where IsEqualTo might be fooled by rounding.
                            if (displacement.Length > PositionTolerance)
                            {
                                movedCount++;
                                ed.WriteMessage($"\n[MOVED] Element ID: {elementId}");
                                ed.WriteMessage($"  X Displacement: {displacement.X:F4}"); // Report X component
                                ed.WriteMessage($"  Y Displacement: {displacement.Y:F4}"); // Report Y component
                                                                                           // ed.WriteMessage($"  Z Displacement: {displacement.Z:F4}"); // Z is available too
                            }
                        }
                    }
                    catch (System.Exception ex)
                    {
                        ed.WriteMessage($"\nError checking entity {entity.Handle}: {ex.Message}");
                    }
                } // END foreach loop

                // 4. Report Results
                ed.WriteMessage($"\n--- Check Complete ---");
                ed.WriteMessage($"\nTotal elements checked: {checkedCount}.");
                ed.WriteMessage($"\nFound {movedCount} elements that have been moved.");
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