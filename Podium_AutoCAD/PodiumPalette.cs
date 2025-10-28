using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Windows;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Media;
using static System.Net.Mime.MediaTypeNames;
using Drawing = System.Drawing;

using Color = System.Windows.Media.Color;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;
using Brushes = System.Windows.Media.Brushes;
using Thickness = System.Windows.Thickness;
using Style = System.Windows.Style;
using Trigger = System.Windows.Trigger;
using ImageBrush = System.Windows.Media.ImageBrush;

namespace Podium_AutoCAD
{
    public class PodiumPalette : PaletteSet
    {
        private static PodiumPalette _instance = null;

        private PodiumPalette() :
             base("PodiumPlatform", "PodiumCmdSpace", new Guid("7E3F2E4A-B6D9-4C5F-8A91-9F0A3B5C0D7E"))
        {
            {
                const int PaletteStyleValue = 14 | 256;
                this.Style = (Autodesk.AutoCAD.Windows.PaletteSetStyles)PaletteStyleValue;

                Color customDarkColor = Color.FromArgb(255, 59, 67, 83);
                SolidColorBrush darkBrush = new SolidColorBrush(customDarkColor);

                Color customLigherColor = Color.FromArgb(255, 46, 52, 64);
                SolidColorBrush lighterBrush = new SolidColorBrush(customLigherColor);

                Style buttonStyle = new Style(typeof(System.Windows.Controls.Button));

                buttonStyle.Setters.Add(new Setter(System.Windows.Controls.Button.BackgroundProperty, darkBrush));
                buttonStyle.Setters.Add(new Setter(System.Windows.Controls.Button.ForegroundProperty, Brushes.White));
                buttonStyle.Setters.Add(new Setter(System.Windows.Controls.Button.BorderBrushProperty, Brushes.Gray));
                buttonStyle.Setters.Add(new Setter(System.Windows.Controls.Button.BorderThicknessProperty, new Thickness(1)));

                Trigger mouseOverTrigger = new Trigger { Property = System.Windows.Controls.Button.IsMouseOverProperty, Value = true };
                mouseOverTrigger.Setters.Add(new Setter(System.Windows.Controls.Button.BackgroundProperty, lighterBrush));
                mouseOverTrigger.Setters.Add(new Setter(System.Windows.Controls.Button.ForegroundProperty, Brushes.Black));
                mouseOverTrigger.Setters.Add(new Setter(System.Windows.Controls.Button.BorderBrushProperty, Brushes.LightGray));
                buttonStyle.Triggers.Add(mouseOverTrigger);

                System.Windows.Controls.Button setFilePathButton = new System.Windows.Controls.Button
                {
                    Content = "Set Podium JSON Filepath",
                    Height = 30,
                    Margin = new System.Windows.Thickness(5),
                    Style = buttonStyle
                };
                setFilePathButton.Click += (sender, e) => Commands.SetJsonFilePath();

                System.Windows.Controls.Button generateBuildingSectionsButton = new System.Windows.Controls.Button
                {
                    Content = "Generate Building & Site Polylines",
                    Height = 30,
                    Margin = new System.Windows.Thickness(5),
                    Style = buttonStyle
                };
                generateBuildingSectionsButton.Click += (sender, e) => Commands.GenerateTrackingPolylines();

                System.Windows.Controls.Button generateAllElementsButton = new System.Windows.Controls.Button
                {
                    Content = "Generate Elements as 3D Solids",
                    Height = 30,
                    Margin = new System.Windows.Thickness(5),
                    Style = buttonStyle
                };
                generateAllElementsButton.Click += (sender, e) => Commands.GenerateAllElements();

                System.Uri resourceUri = new System.Uri("pack://application:,,,/Podium_AutoCAD;component/Resources/logo_250x250.png", System.UriKind.Absolute);
                System.Windows.Media.Imaging.BitmapImage logo = new System.Windows.Media.Imaging.BitmapImage(resourceUri);
                ImageBrush logoBrush = new ImageBrush
                {
                    ImageSource = logo,
                    TileMode = System.Windows.Media.TileMode.None,
                    Stretch = System.Windows.Media.Stretch.None,
                    AlignmentX = System.Windows.Media.AlignmentX.Right,
                    AlignmentY = System.Windows.Media.AlignmentY.Bottom,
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
                panel.Children.Add(generateAllElementsButton);

                this.AddVisual("Podium Tools", gridContainer);

                this.TitleBarLocation = PaletteSetTitleBarLocation.Left;
                this.MinimumSize = new System.Drawing.Size(250, 200);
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