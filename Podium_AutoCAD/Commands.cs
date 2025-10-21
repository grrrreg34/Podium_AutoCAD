using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Windows;
using Microsoft.VisualBasic;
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

            ProgressMeter dataLoadProgress = new ProgressMeter();
            ProgressMeter elementCreationProgress = new ProgressMeter();

            if (string.IsNullOrEmpty(Commands.SelectedJsonPath))
            {
                ed.WriteMessage("\nError: No Json filepath has been set yet. Please run PODIUM_SETFILEPATH.");
                return;
            }

            List<DetailedExtrusionData> extrusionDataList;
            try
            {
                dataLoadProgress.Start("Reading and Mapping JSON Data...");
                AcadApp.UpdateScreen();
                extrusionDataList = JsonDataExtractor.GetMappedExtrusionData(Commands.SelectedJsonPath).ToList();

                if (!extrusionDataList.Any())
                {
                    ed.WriteMessage("\nNo extrusion data found in JSON file.");
                    return;
                }
            }
            catch (System.Exception ex)
            {
                dataLoadProgress.Stop();
                //ed.WriteMessage($"\nFATAL ERROR reading JSON data: {ex.Message}");
                return;
            }
            finally
            {
                dataLoadProgress.Stop();
            }

            int totalItems = extrusionDataList.Count;
            int processedCount = 0;

            elementCreationProgress.Start("Creating AutoCAD Elements");
            elementCreationProgress.SetLimit(totalItems);

            try
            {
                using (DocumentLock docLock = doc.LockDocument())
                {
                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        RegAppTable rat = (RegAppTable)tr.GetObject(db.RegAppTableId, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead);
                        if (!rat.Has(GlobalConstants.PODIUM_APP_NAME))
                        {
                            rat.UpgradeOpen();
                            RegAppTableRecord regApp = new RegAppTableRecord();
                            regApp.Name = GlobalConstants.PODIUM_APP_NAME;
                            rat.Add(regApp);
                            tr.AddNewlyCreatedDBObject(regApp, true);
                        }
                        tr.Commit();
                    }

                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead);
                        BlockTableRecord btr = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], Autodesk.AutoCAD.DatabaseServices.OpenMode.ForWrite);

                        foreach (DetailedExtrusionData data in extrusionDataList)
                        {
                            try
                            {
                                if (PodiumProcessor.CreatePodiumElement(data, btr, tr, db))
                                {
                                    processedCount++;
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
                                //ed.WriteMessage($"\nWarning: Skipping element due to error: {ex.Message}");
                                continue;
                            }
                        }

                        tr.Commit();
                        ed.WriteMessage($"\n--- AutoCAD Geometry Creation Finished ---");
                        ed.WriteMessage($"\nSuccessfully processed and created {processedCount} solids.");
                    }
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