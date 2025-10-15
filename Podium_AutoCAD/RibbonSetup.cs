using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Windows;
using Newtonsoft.Json.Linq;
using PodiumLogic;
using System;
using System.IO;
using System.Linq;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using static PodiumLogic.PodiumProcessor;
using AcadApp = Autodesk.AutoCAD.ApplicationServices.Application;
using WpfControls = System.Windows.Controls;

namespace Podium_AutoCAD
{
    public class RibbonSetup : IExtensionApplication
    {
        public void Initialize()
        {
        }

        public void Terminate() { }

        private static string _selectedJsonPath = string.Empty;
        public static string SelectedJsonPath
        {
            get { return _selectedJsonPath; }
            private set { _selectedJsonPath = value; }
        }

        [CommandMethod("LOADJSON")]
        public static void LoadJson()
        {
            OpenFileDialog openDialog = new OpenFileDialog();

            var ed = AcadApp.DocumentManager.MdiActiveDocument.Editor;

            System.Windows.Forms.IWin32Window acadOwner = new AcadWin32Window(Autodesk.AutoCAD.ApplicationServices.Application.MainWindow.Handle);

            if (openDialog.ShowDialog(acadOwner) == System.Windows.Forms.DialogResult.OK)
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

        public class AcadWin32Window : System.Windows.Forms.IWin32Window
        {
            private readonly System.IntPtr _handle;
            public AcadWin32Window(System.IntPtr handle)
            {
                _handle = handle;
            }
            public System.IntPtr Handle => _handle;
        }

        [CommandMethod("SHOWPODIUMPANEL")]
        public static void ShowPodiumPanel()
        {
            PodiumPalette palette = PodiumPalette.Instance;
            if (palette.Visible)
            {
                palette.Visible = false;
            }
            else
            {
                palette.Visible = true;
                palette.Activate(0);
            }
        }

        [CommandMethod("HIDEPODIUMPANEL")]
        public static void HidePodiumPanel()
        {
            PodiumPalette palette = PodiumPalette.Instance;

            if (palette != null)
            {
                palette.Visible = false;
            }
        }

        [CommandMethod("PROCESSPODIUMDATA", CommandFlags.Modal | CommandFlags.Session | CommandFlags.NoTileMode)]
        public static void ProcessPodiumData()
        {
            var doc = AcadApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;

            if (string.IsNullOrEmpty(RibbonSetup.SelectedJsonPath))
            {
                ed.WriteMessage("\nError: No JSON file has been loaded yet.");
                return;
            }

            using (DocumentLock docLock = doc.LockDocument())
            {
                try
                {
                    IEnumerable<DetailedExtrusionData> extrusionDataList =
                        PodiumProcessor.GetMappedExtrusionData(RibbonSetup.SelectedJsonPath);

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
                                    if (points.Count < 3 || poly.Area == 0)
                                    {
                                        ed.WriteMessage($"\nSkipping ID {data.Id}: Invalid polyline (points < 3 or zero area).");
                                        continue;
                                    }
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
                }
                catch (System.Exception ex)
                {
                    ed.WriteMessage($"\nFATAL ERROR in Command Initialization: {ex.Message}\n{ex.StackTrace}");
                }
            }
        }
    }
}