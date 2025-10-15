using System;
using System.Windows.Forms;
using Autodesk.AutoCAD.Windows;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Drawing = System.Drawing;
using Autodesk.AutoCAD.ApplicationServices;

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

                System.Windows.Controls.Button getJsonButton = new System.Windows.Controls.Button
                {
                    Content = "Browse JSON File",
                    Height = 30,
                    Margin = new System.Windows.Thickness(5)
                };
                getJsonButton.Click += (sender, e) => RibbonSetup.LoadJson();

                System.Windows.Controls.Button closeButton = new System.Windows.Controls.Button
                {
                    Content = "Close Panel",
                    Height = 30,
                    Margin = new System.Windows.Thickness(5)
                };
                closeButton.Click += (sender, e) => {
                    Document doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
                    if (doc != null)
                    {
                        doc.SendStringToExecute("HIDEPODIUMPANEL ", true, false, false);
                    }
                };

                System.Windows.Controls.Button processJsonButton = new System.Windows.Controls.Button
                {
                    Content = "Process JSON File",
                    Height = 30,
                    Margin = new System.Windows.Thickness(5)
                };
                processJsonButton.Click += (sender, e) => RibbonSetup.ProcessPodiumData();

                System.Windows.Controls.StackPanel panel = new System.Windows.Controls.StackPanel();
                panel.Children.Add(getJsonButton);
                panel.Children.Add(processJsonButton);
                panel.Children.Add(closeButton);

                this.AddVisual("Podium Tools", panel);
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