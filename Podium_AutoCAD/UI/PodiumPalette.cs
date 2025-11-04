using Autodesk.AutoCAD.Windows;
using System.Windows;
using System.Windows.Media;
using Drawing = System.Drawing;

using Color = System.Windows.Media.Color;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;
using Brushes = System.Windows.Media.Brushes;
using Thickness = System.Windows.Thickness;
using Style = System.Windows.Style;
using Trigger = System.Windows.Trigger;
using ImageBrush = System.Windows.Media.ImageBrush;

namespace Podium_AutoCAD.UI
{
    using CommandMethods = Podium_AutoCAD.Commands.Commands;

    public class PodiumPalette : PaletteSet
    {
        private static PodiumPalette? _instance = null;

        private PodiumPalette() :
             base("PodiumPlatform", "PODIUM_SHOWPANEL", new Guid("7E3F2E4A-B6D9-4C5F-8A91-9F0A3B5C0D7E"))
        {
            {
                const int PaletteStyleValue = 14 | 256;
                Style = (PaletteSetStyles)PaletteStyleValue;

                Color customDarkColor = Color.FromArgb(255, 59, 67, 83);
                SolidColorBrush darkBrush = new SolidColorBrush(customDarkColor);

                Color customLigherColor = Color.FromArgb(255, 46, 52, 64);
                SolidColorBrush lighterBrush = new SolidColorBrush(customLigherColor);

                Style buttonStyle = new Style(typeof(System.Windows.Controls.Button));

                buttonStyle.Setters.Add(new Setter(System.Windows.Controls.Control.BackgroundProperty, darkBrush));
                buttonStyle.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, Brushes.White));
                buttonStyle.Setters.Add(new Setter(System.Windows.Controls.Control.BorderBrushProperty, Brushes.Gray));
                buttonStyle.Setters.Add(new Setter(System.Windows.Controls.Control.BorderThicknessProperty, new Thickness(1)));

                Trigger mouseOverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
                mouseOverTrigger.Setters.Add(new Setter(System.Windows.Controls.Control.BackgroundProperty, lighterBrush));
                mouseOverTrigger.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, Brushes.Black));
                mouseOverTrigger.Setters.Add(new Setter(System.Windows.Controls.Control.BorderBrushProperty, Brushes.LightGray));
                buttonStyle.Triggers.Add(mouseOverTrigger);

                System.Windows.Controls.Button setFilePathButton = new System.Windows.Controls.Button
                {
                    Content = "Set Podium JSON Filepath",
                    Height = 30,
                    Margin = new Thickness(5),
                    Style = buttonStyle
                };
                setFilePathButton.Click += (sender, e) => CommandMethods.SetJsonFilePath();

                System.Windows.Controls.Button generateBuildingSectionsButton = new System.Windows.Controls.Button
                {
                    Content = "Generate Building & Site Polylines",
                    Height = 30,
                    Margin = new Thickness(5),
                    Style = buttonStyle
                };
                generateBuildingSectionsButton.Click += (sender, e) => CommandMethods.GenerateTrackingPolylines();

                System.Windows.Controls.Button updateModelDataButton = new System.Windows.Controls.Button
                {
                    Content = "Update Podium Data",
                    Height = 30,
                    Margin = new Thickness(5),
                    Style = buttonStyle
                };
                updateModelDataButton.Click += (sender, e) => CommandMethods.CheckPlacement();

                System.Windows.Controls.Button generateAllElementsButton = new System.Windows.Controls.Button
                {
                    Content = "Generate Elements as 3D Solids",
                    Height = 30,
                    Margin = new Thickness(5),
                    Style = buttonStyle
                };
                generateAllElementsButton.Click += (sender, e) => CommandMethods.GenerateAllElements();

                Uri resourceUri = new Uri("pack://application:,,,/Podium_AutoCAD;component/Resources/logo_250x250.png", UriKind.Absolute);
                System.Windows.Media.Imaging.BitmapImage logo = new System.Windows.Media.Imaging.BitmapImage(resourceUri);
                ImageBrush logoBrush = new ImageBrush
                {
                    ImageSource = logo,
                    TileMode = TileMode.None,
                    Stretch = Stretch.None,
                    AlignmentX = AlignmentX.Right,
                    AlignmentY = AlignmentY.Bottom,
                    Opacity = 1
                };

                System.Windows.Controls.StackPanel panel = new System.Windows.Controls.StackPanel();
                panel.Background = Brushes.Transparent;

                System.Windows.Controls.Border containerBorder = new System.Windows.Controls.Border
                {
                    Background = logoBrush,
                    Child = panel
                };

                System.Windows.Controls.Grid gridContainer = new System.Windows.Controls.Grid
                {
                    Background = darkBrush
                };

                gridContainer.Children.Add(containerBorder);

                panel.Children.Add(setFilePathButton);
                panel.Children.Add(generateBuildingSectionsButton);
                panel.Children.Add(updateModelDataButton);
                panel.Children.Add(generateAllElementsButton);

                AddVisual("Podium Tools", gridContainer);

                TitleBarLocation = PaletteSetTitleBarLocation.Left;
                MinimumSize = new Drawing.Size(250, 200);
            }
        }

        public static PodiumPalette Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new PodiumPalette();
                }
                return _instance;
            }
        }
    }
}