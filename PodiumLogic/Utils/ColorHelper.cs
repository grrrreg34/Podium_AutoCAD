using Autodesk.AutoCAD.Colors;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PodiumLogic.Utils
{
    public static class ColorHelper
    {
        public static Color HexToAcadColor(string hexString)
        {
            if (string.IsNullOrEmpty(hexString) || hexString.Length < 6)
            {
                return Color.FromColorIndex(ColorMethod.ByColor, 256);
            }

            string hex = hexString.TrimStart('#');

            try
            {
                byte r = byte.Parse(hex.Substring(0, 2), NumberStyles.HexNumber);
                byte g = byte.Parse(hex.Substring(2, 2), NumberStyles.HexNumber);
                byte b = byte.Parse(hex.Substring(4, 2), NumberStyles.HexNumber);

                return Color.FromRgb(r, g, b);
            }
            catch (FormatException)
            {
                return Color.FromColorIndex(ColorMethod.ByColor, 256);
            }
        }
    }
}
