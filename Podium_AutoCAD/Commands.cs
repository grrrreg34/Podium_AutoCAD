using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Windows;
using PodiumLogic.Data;
using PodiumLogic.Processing;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks; // Required for async/await
using System.Web; // Required for HttpUtility.ParseQueryString
using System.Windows.Forms;
using System.Windows.Media.Imaging;
using AcadApp = Autodesk.AutoCAD.ApplicationServices.Application;
using ColorHelper = PodiumLogic.Utils.ColorHelper;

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
    // RIBBON SETUP AND COMMANDS
    // --------------------------------------------------------------------------
    public class Commands : IExtensionApplication
    {
        // Static fields for state management
        private static string _selectedJsonPath = string.Empty;
        private static string _bearerToken = string.Empty;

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

        [CommandMethod("SHOWPODIUMPANEL", CommandFlags.Modal)]
        public static void ShowPodiumPanelCommand()
        {
            PodiumPalette.Instance.Visible = true;
        }

        [CommandMethod("HIDEPODIUMPANEL", CommandFlags.Modal)]
        public static void HidePodiumPanelCommand()
        {
            PodiumPalette.Instance.Visible = false;
        }

        [CommandMethod("PODIUMLOGIN", CommandFlags.Modal)]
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


        // --- LOADJSON Command ---
        [CommandMethod("LOADJSON")]
        public static void LoadJson()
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

        // --- PROCESS DATA Command ---
        [CommandMethod("PROCESSPODIUMDATA", CommandFlags.Modal | CommandFlags.Session)]
        public static void ProcessPodiumData()
        {
            var doc = AcadApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;

            if (string.IsNullOrEmpty(Commands.SelectedJsonPath))
            {
                ed.WriteMessage("\nError: No JSON file has been loaded yet. Please run LOADJSON.");
                return;
            }

            using (DocumentLock docLock = doc.LockDocument())
            {
                try
                {
                    IEnumerable<DetailedExtrusionData> extrusionDataList =
                        PodiumProcessor.GetMappedExtrusionData(Commands.SelectedJsonPath);

                    int processedCount = 0;

                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        BlockTable bt = tr.GetObject(db.BlockTableId, OpenMode.ForRead) as BlockTable;
                        BlockTableRecord btr = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite) as BlockTableRecord;

                        foreach (DetailedExtrusionData data in extrusionDataList)
                        {
                            try
                            {
                                List<Point3d> points = PodiumProcessor.ConvertOuterLoopToPoints(data.OuterLoop);

                                if (points.Count < 3) continue;

                                using (Polyline poly = new Polyline())
                                {
                                    for (int i = 0; i < points.Count; i++)
                                    {
                                        poly.AddVertexAt(i, new Point2d(points[i].X, points[i].Y), 0.0, 0.0, 0.0);
                                    }
                                    if (points.Count < 3 || poly.Area == 0) continue;
                                    poly.Closed = true;

                                    using (Solid3d solid = new Solid3d())
                                    {
                                        Vector3d extrusionVector = Vector3d.ZAxis * (double)data.Depth;
                                        using (SweepOptions sweepOpts = new SweepOptions())
                                        {
                                            solid.CreateExtrudedSolid((Entity)poly, extrusionVector, sweepOpts);
                                        }

                                        if (data.PlacementDataList.Any())
                                        {
                                            Matrix3d finalTransform = PodiumProcessor.CalculateCompositeMatrix(data.PlacementDataList);
                                            solid.TransformBy(finalTransform);
                                        }

                                        solid.Color = ColorHelper.HexToAcadColor(data.Color);

                                        btr.AppendEntity(solid);
                                        tr.AddNewlyCreatedDBObject(solid, true);
                                        processedCount++;
                                    }
                                }
                            }
                            catch (System.Exception ex)
                            {
                                ed.WriteMessage($"\nError processing element ID {data.Id}: {ex.Message}");
                            }
                        }

                        tr.Commit();
                    }
                    ed.WriteMessage($"\n--- AutoCAD Geometry Creation Finished ---");
                    ed.WriteMessage($"\nSuccessfully processed and created {processedCount} solids.");

                    //ed.WriteMessage("\nChanging workspace to '3D Modeling'...");
                    //doc.SendStringToExecute("._WSCURRENT " + "3D Modeling" + "\n", false, false, true);

                    //ed.WriteMessage("\nSetting view to SE Isometric...");
                    //doc.SendStringToExecute("._-VPOINT " + "-1,-1,1" + "\n", false, false, true);

                    //ed.WriteMessage("\nSetting visual style to Shaded...");
                    //doc.SendStringToExecute("._VSCURRENT " + "shadedwithedges" + "\n", false, false, true);

                    //ed.WriteMessage("\nZooming to extents.");
                    //doc.SendStringToExecute("._ZOOM _EXTENTS" + "\n", false, false, true);
                }
                catch (System.Exception ex)
                {
                    ed.WriteMessage($"\nFATAL ERROR in Command Initialization: {ex.Message}\n{ex.StackTrace}");
                }
            }
        }

        // --- Existing ACAD Windows Helper ---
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