using Autodesk.AutoCAD.ApplicationServices;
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

        [CommandMethod("PROCESSPODIUMDATA")]
        public static void ProcessPodiumData()
        {
            var ed = AcadApp.DocumentManager.MdiActiveDocument.Editor;

            if (string.IsNullOrEmpty(RibbonSetup.SelectedJsonPath))
            {
                ed.WriteMessage("\nError: No JSON file has been loaded yet. Please use the LOADJSON command first.");
                return;
            }

            string filePath = RibbonSetup.SelectedJsonPath;

            IEnumerable<DetailedExtrusionData> extrusionDataList = PodiumProcessor.GetMappedExtrusionData(filePath);

            int elementCount = extrusionDataList.Count();

            if (elementCount > 0)
            {
                ed.WriteMessage($"\n--- Processing successful: Starting AutoCAD Geometry Creation ---");
                ed.WriteMessage($"\nFound {elementCount} elements ready for extrusion.");

                foreach (DetailedExtrusionData data in extrusionDataList)
                {
                    ed.WriteMessage($"\nProcessing Element ID: {data.Id}, Type: {data.Type}");
                    ed.WriteMessage($"  Depth: {data.Depth}, Color: {data.Color}");
                }

                ed.WriteMessage("\n--- AutoCAD Geometry Creation Finished ---");
            }
            else
            {
                ed.WriteMessage("\nWarning: JSON file processed, but no valid extrusion elements were found after filtering.");
            }
        }
    }
}