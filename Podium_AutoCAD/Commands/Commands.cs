using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Commands;
using Podium_AutoCAD.Constants;
using Podium_AutoCAD.Data;
using Podium_AutoCAD.Filters;
using Podium_AutoCAD.Filters;
using Podium_AutoCAD.Json;
using Podium_AutoCAD.Services;
using Podium_AutoCAD.Services.Data;
using Podium_AutoCAD.UI;
using Podium_AutoCAD.Utils;
using Podium_AutoCAD.ViewModels;
using Podium_AutoCAD.Views;
using System;
using System.Windows;
using System.Windows.Interop;
using static Autodesk.AutoCAD.DatabaseServices.OpenMode;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using OpenMode = Autodesk.AutoCAD.DatabaseServices.OpenMode;

[assembly: CommandClass(typeof(Commands))]
[assembly: ExtensionApplication(typeof(Commands))]

namespace Podium_AutoCAD.Commands
{
    public enum GenerationMode
    {
        // Mode 1: Creates solids for all elements
        Solid = 1,
        // Mode 2: Create polylines for building sections only
        PolylineOnly = 2
    }

    public delegate bool ElementFilter(IDrawableData element);

    public class Commands : IExtensionApplication
    {
        private static string _selectedJsonPath = string.Empty;
        private static string _bearerToken = string.Empty;
        private const double PositionTolerance = 1e-4;

        public static string SelectedJsonPath
        {
            get { return _selectedJsonPath; }
            private set { _selectedJsonPath = value; }
        }

        //public static string SelectedModelId { get; set; } = string.Empty;

        private bool _ribbonInitialized = false;
        public void Initialize()
        {
            AcApp.Idle += Application_Idle;
        }

        private void Application_Idle(object sender, EventArgs e)
        {
            if (!_ribbonInitialized)
            {
                AcApp.Idle -= Application_Idle;
                RibbonIntegration.InitializeRibbon();
                _ribbonInitialized = true;
            }
        }

        public void Terminate() { }

        [CommandMethod("PODIUM_LOGIN")]
        public static void LaunchLoginWindow()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            try
            {
                IntPtr acadHandle = AcApp.MainWindow.Handle;
                var mainVm = new MainViewModel(ed);
                MainView loginUserControl = new MainView(mainVm);
                var view = new MainView(mainVm);
                view.ShowDialog();
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\nError launching WPF window: {ex.Message}");
            }
        }

        [CommandMethod("PODIUM_SETFILEPATH")]
        public static void SetJsonFilePath()
        {
            System.Windows.Forms.OpenFileDialog openDialog = new ()
            {
                Filter = "JSON Files (*.json)|*.json|All Files (*.*)|*.*"
            };

            var ed = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument.Editor;
            System.Windows.Forms.IWin32Window acadOwner =
                (System.Windows.Forms.IWin32Window)new AcadWin32Window(
                    Autodesk.AutoCAD.ApplicationServices.Core.Application.MainWindow.Handle
                );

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

        [CommandMethod("PODIUM_SET_MODEL_ID")]
        public static void SetModelId()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            PromptStringOptions pso = new PromptStringOptions("\nEnter Podium Model ID: ");
            pso.AllowSpaces = false;

            PromptResult pr = ed.GetString(pso);
            
            if (pr.Status == PromptStatus.OK)
            {
                Services.Data.DataService.Instance.SelectedModelId = pr.StringResult.Trim();
                ed.WriteMessage($"\nPodium Model ID set successfully: {pr.StringResult.Trim()}");

                JObject? podiumModelData = null;
                podiumModelData = PodiumHelpers.GetDataFromModelId();
                DataService.Instance.LoadModelData(podiumModelData);
                ed.WriteMessage($"\nPodium Model Data retrieved successfully");
            }
            else
            {
                ed.WriteMessage("\nModel ID input cancelled.");
                Services.Data.DataService.Instance.SelectedModelId = string.Empty;
            }
        }

        [CommandMethod("PODIUM_GENERATE_ALL_ELEMENTS", CommandFlags.Modal | CommandFlags.Session)]
        public static void GenerateAllElements()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            JObject? podiumModelData = DataService.Instance.RawModelData;

            if (podiumModelData == null)
            {
                ed.WriteMessage($"\nNo Podium data detected. Set Model ID first.");
                return;
            }

            GeometryCreators.ApiGenerateElementsCore(FilterHelpers.SolidCreationFilter, GenerationMode.Solid, podiumModelData);
        }

        [CommandMethod("PODIUM_GENERATE_SPATIAL_ELEMENTS", CommandFlags.Modal | CommandFlags.Session)]
        public static void GenerateSpatialElements()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            JObject? podiumModelData = DataService.Instance.RawModelData;

            if (podiumModelData == null)
            {
                ed.WriteMessage($"\nNo Podium data detected. Set Model ID first.");
                return;
            }

            GeometryCreators.ApiGenerateElementsCore(FilterHelpers.SpatialCreationFilter, GenerationMode.Solid, podiumModelData);
        }

        [CommandMethod("PODIUM_GENERATE_STRUCTURAL_ELEMENTS", CommandFlags.Modal | CommandFlags.Session)]
        public static void GenerateStructuralElements()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            JObject? podiumModelData = DataService.Instance.RawModelData;

            if (podiumModelData == null)
            {
                ed.WriteMessage($"\nNo Podium data detected. Set Model ID first.");
                return;
            }

            GeometryCreators.ApiGenerateElementsCore(FilterHelpers.StructureCreationFilter, GenerationMode.Solid, podiumModelData);
        }

        [CommandMethod("PODIUM_GENERATE_SERVICES_ELEMENTS", CommandFlags.Modal | CommandFlags.Session)]
        public static void GenerateServicesElements()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            JObject? podiumModelData = DataService.Instance.RawModelData;

            if (podiumModelData == null)
            {
                ed.WriteMessage($"\nNo Podium data detected. Set Model ID first.");
                return;
            }

            GeometryCreators.ApiGenerateElementsCore(FilterHelpers.ServicesCreationFilter, GenerationMode.Solid, podiumModelData);
        }

        [CommandMethod("PODIUM_GENERATE_BUILDING_SECTIONS", CommandFlags.Modal | CommandFlags.Session)]
        public static void GenerateTrackingPolylines()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            JObject? podiumModelData = DataService.Instance.RawModelData;

            if (podiumModelData == null)
            {
                ed.WriteMessage($"\nNo Podium data detected. Set Model ID first.");
                return;
            }

            GeometryCreators.ApiGenerateElementsCore(FilterHelpers.TrackingFilter, GenerationMode.PolylineOnly, podiumModelData);
        }

        [CommandMethod("PODIUM_CHECK_PLACEMENT", CommandFlags.Modal)]
        public static void CheckPlacement()
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;
            int changedCount = 0;

            ed.WriteMessage("\n--- Starting Placement Check & JSON Update ---");

            JObject jsonRoot = JsonDataLoader.LoadRootJson(ed);
            if (jsonRoot == null) return;

            using (DocumentLock docLock = doc.LockDocument())
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable? bt = tr.GetObject(db.BlockTableId, ForRead) as BlockTable;

                if (bt == null)
                {
                    ed.WriteMessage("\nFATAL ERROR: Could not open Block Table.");
                    return;
                }

                BlockTableRecord? btr = tr.GetObject(bt[BlockTableRecord.ModelSpace], ForRead) as BlockTableRecord;

                if (btr == null)
                {
                    ed.WriteMessage("\nFATAL ERROR: Could not open Block Table Record.");
                    return;
                }

                foreach (ObjectId objId in btr)
                {
                    var objClass = objId.ObjectClass;
                    if (objClass == null || objClass.Name != "AcDbBlockReference") continue;

                    BlockReference? blockRef = null;
                    try
                    {
                        blockRef = tr.GetObject(objId, ForRead) as BlockReference;
                        if (blockRef == null) continue;

                        BlockTableRecord blockDef = (BlockTableRecord)tr.GetObject(blockRef.BlockTableRecord, OpenMode.ForRead);
                        if (!blockDef.Name.StartsWith("PODIUM_")) continue;

                        OriginalPlacementData originalData = PlacementHelpers.GetOriginalPlacementData(blockRef, tr);
                        Matrix3d currentTransform = blockRef.BlockTransform;

                        if (PlacementHelpers.HasPlacementChanged(currentTransform, originalData.OriginalMatrix))
                        {
                            changedCount++;

                            Matrix3d deltaTransform = currentTransform * originalData.OriginalMatrix.Inverse();

                            // Extract rotation part from the current transform
                            CoordinateSystem3d cs = currentTransform.CoordinateSystem3d;
                            Matrix3d rotationOnly = Matrix3d.AlignCoordinateSystem(
                                Point3d.Origin,
                                Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                                Point3d.Origin,
                                cs.Xaxis, cs.Yaxis, cs.Zaxis
                            );

                            bool jsonUpdated = JsonHelper.UpdateElementPlacementInJson(
                                ref jsonRoot,
                                originalData.Id,
                                deltaTransform,
                                rotationOnly,
                                ed
                            );

                            if (jsonUpdated)
                            {
                                ed.WriteMessage($"\n  -> JSON Placement successfully updated for {originalData.Id}.");
                            }
                            else
                            {
                                ed.WriteMessage($"\n  -> WARNING: Failed to find/update JSON placement for {originalData.Id}.");
                            }

                            blockRef.UpgradeOpen();
                            blockRef.Color = Autodesk.AutoCAD.Colors.Color.FromColorIndex(Autodesk.AutoCAD.Colors.ColorMethod.ByAci, 1);
                            blockRef.DowngradeOpen();
                        }
                    }
                    catch (System.Exception ex)
                    {
                        ed.WriteMessage($"\nError processing BlockReference {objId.Handle}: {ex.Message}");
                    }
                }

                tr.Commit();
            }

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

        [CommandMethod("PODIUM_READ_XDATA")]
        public static void ReadPodiumXDataDirect()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            PromptEntityOptions peo = new PromptEntityOptions("\nSelect an entity with XData:");
            peo.SetRejectMessage("\nInvalid selection.");

            PromptEntityResult per = ed.GetEntity(peo);

            if (per.Status != PromptStatus.OK) return;

            using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
            {
                try
                {
                    Entity entity = tr.GetObject(per.ObjectId, OpenMode.ForRead) as Entity;
                    if (entity == null) return;

                    ed.WriteMessage($"\n--- XData for Entity ID: {entity.ObjectId.Handle} ---");

                    ResultBuffer rb = entity.XData;

                    if (rb == null)
                    {
                        ed.WriteMessage("\nNo XData found on this entity.");
                    }
                    else
                    {
                        foreach (TypedValue tv in rb)
                        {
                            ed.WriteMessage($"\n    {tv.Value}");
                        }
                    }
                    ed.WriteMessage("\n--- End XData ---");
                }
                catch (System.Exception ex)
                {
                    ed.WriteMessage($"\nError reading XData: {ex.Message}");
                }

                tr.Commit();
            }
        }

        [CommandMethod("PODIUM_CREATE_UNIT_LAYERS")]
        public static void CreateUnitLayers()
        {
            ApartmentUnitHelpers.CreateUnitLayers();
        }

        [CommandMethod("PODIUM_CREATE_UNIT_JSON")]
        public static void CreateUnitJson()
        {
            List<UnitPolylineData> allUnitCoordinates = ApartmentUnitHelpers.RunRoomProcessingCommand();
        }

        [CommandMethod("PODIUM_GET_PROPERTIES")]
        public static void GetPodiumMetrics()
        {
            PullPropertyHelpers.GetSelectedElementIds();
        }

        public class AcadWin32Window(nint handle) : System.Windows.Forms.IWin32Window
        {
            public nint Handle
            {
                get { return handle; }
            }
        }
    }
}