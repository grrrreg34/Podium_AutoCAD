using Autodesk.Windows;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
namespace Podium_AutoCAD.UI
{
    using static System.Windows.Forms.VisualStyles.VisualStyleElement.Button;
    using CommandMethods = Podium_AutoCAD.Commands.Commands;

    public static class RibbonIntegration
    {
        private const string TabName = "Podium Platform";
        private const string PanelName = "Podium Tools";

        public static void InitializeRibbon()
        {
            RibbonControl rc = Autodesk.Windows.ComponentManager.Ribbon;
            if (rc == null)
            {
                return;
            }

            if (rc == null) return;

            RibbonTab existingTab = rc.FindTab(TabName);
            if (existingTab == null)
            {
                CreatePodiumTab(rc);
            }
        }

        private static void CreatePodiumTab(RibbonControl rc)
        {
            RibbonTab tab = new RibbonTab
            {
                Title = TabName,
                Id = TabName,
                Name = TabName
            };
            rc.Tabs.Add(tab);

            RibbonPanelSource panelSource = new RibbonPanelSource
            {
                Title = PanelName,
                Name = PanelName,
            };
            RibbonPanel panel = new RibbonPanel
            {
                Source = panelSource
            };

            tab.Panels.Add(panel);

            RibbonRowPanel setupColumn = new RibbonRowPanel();

            RibbonButton podiumLoginButton = CreateRibbonButton(
                "Podium\nLogin & Pull Data",
                "PODIUM_LOGIN",
                CommandMethods.LaunchLoginWindow,
                "podium_logo_64x64.png"
            );
            panelSource.Items.Add(podiumLoginButton);

            panelSource.Items.Add(new RibbonSeparator());

            RibbonButton setModelIdButton = CreateRibbonButton(
                "Pull Data\nModel ID",
                "PODIUM_SET_MODEL_ID",
                CommandMethods.SetModelId,
                "path_64x64.png"
            );
            panelSource.Items.Add(setModelIdButton);

            panelSource.Items.Add(new RibbonSeparator());

            RibbonButton generatePolylinesButton = CreateRibbonButton(
                "Create\nBoundaries",
                "PODIUM_GENERATE_BUILDING_SECTIONS",
                CommandMethods.GenerateTrackingPolylines,
                "boundaries_64x64.png"
            );
            panelSource.Items.Add(generatePolylinesButton);

            RibbonButton updateModelDataButton = CreateRibbonButton(
                "Create JSON\nBoundaries",
                "PODIUM_CHECK_PLACEMENT",
                CommandMethods.CheckPlacement,
                "boundaries_new_64x64.png"
            );
            panelSource.Items.Add(updateModelDataButton);

            panelSource.Items.Add(new RibbonSeparator());

            RibbonButton generateAllElementsButton = CreateRibbonButton(
                "Create\nAll",
                "PODIUM_GENERATE_ALL_ELEMENTS",
                CommandMethods.GenerateAllElements,
                "all_3d_64x64.png"
            );
            panelSource.Items.Add(generateAllElementsButton);

            RibbonButton generateSpatialButton = CreateRibbonButton(
                "Create\nSpatial",
                "PODIUM_GENERATE_SPATIAL_ELEMENTS",
                CommandMethods.GenerateSpatialElements,
                "spatial_64x64.png"
            );
            panelSource.Items.Add(generateSpatialButton);

            RibbonButton generateStructureButton = CreateRibbonButton(
                "Create\nStructure",
                "PODIUM_GENERATE_STRUCTURAL_ELEMENTS",
                CommandMethods.GenerateStructuralElements,
                "structure_64x64.png"
            );
            panelSource.Items.Add(generateStructureButton);

            RibbonButton generateServicesButton = CreateRibbonButton(
                "Create\nServices",
                "PODIUM_GENERATE_SERVICES_ELEMENTS",
                CommandMethods.GenerateServicesElements,
                "services_64x64.png"
            );
            panelSource.Items.Add(generateServicesButton);

            panelSource.Items.Add(new RibbonSeparator());

            RibbonButton readParametersButton = CreateRibbonButton(
                "Read Solid\nProperties",
                "PODIUM_READ_XDATA",
                CommandMethods.ReadPodiumXDataDirect,
                "info_64x64.png"
            );
            panelSource.Items.Add(readParametersButton);

            RibbonButton readPodiumParametersButton = CreateRibbonButton(
                "Read Model\nProperties",
                "PODIUM_GET_PROPERTIES",
                CommandMethods.GetPodiumMetrics,
                "read_metrics_64x64.png"
            );
            panelSource.Items.Add(readPodiumParametersButton);

            panelSource.Items.Add(new RibbonSeparator());

            RibbonButton createUnitLayersButton = CreateRibbonButton(
                "Create\nUnit Layers",
                "PODIUM_CREATE_UNIT_LAYERS",
                CommandMethods.CreateUnitLayers,
                "layers_64x64.png"
            );
            panelSource.Items.Add(createUnitLayersButton);

            RibbonButton createUnitJsonButton = CreateRibbonButton(
                "Create\nUnit JSON",
                "PODIUM_CREATE_UNIT_JSON",
                CommandMethods.CreateUnitJson,
                "create_64x64.png"
            );
            panelSource.Items.Add(createUnitJsonButton);
        }

        private static RibbonButton CreateRibbonButton(
            string text,
            string commandName,
            System.Action commandMethod,
            string largeImageName)
        {
            ImageSource largeImage = LoadImageSource(largeImageName);

            RibbonButton button = new RibbonButton
            {
                Text = text,
                ShowText = true,
                ShowImage = true,
                Size = RibbonItemSize.Large,
                Orientation = System.Windows.Controls.Orientation.Vertical,
                CommandHandler = new RibbonCommandHandler(commandName, commandMethod),
                CommandParameter = commandName,
                LargeImage = largeImage
            };

            return button;
        }

        private static ImageSource LoadImageSource(string imageName)
        {
            var ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
            try
            {
                string assemblyName = Assembly.GetExecutingAssembly().GetName().Name;
                string uri = $"pack://application:,,,/{assemblyName};component/Resources/{imageName}";

                BitmapImage image = new BitmapImage();
                image.BeginInit();
                image.UriSource = new Uri(uri, UriKind.Absolute);
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.EndInit();
                image.Freeze();

                return image;
            }
            catch (Exception ex)
            {
                ed?.WriteMessage($"\nERROR: Failed to load image '{imageName}': {ex.Message}");
                return null;
            }
        }

        public class RibbonCommandHandler : System.Windows.Input.ICommand
        {
            private readonly System.Action _action;
            private readonly string _commandName;

            public RibbonCommandHandler(string commandName, System.Action action)
            {
                _commandName = commandName;
                _action = action;
            }

            public bool CanExecute(object parameter) => true;

            public event System.EventHandler CanExecuteChanged;

            public void Execute(object parameter)
            {
                Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument.SendStringToExecute(
                    $"{_commandName} ",
                    true,
                    false,
                    true);
            }
        }
    }
}