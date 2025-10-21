using Autodesk.AutoCAD.Colors;
using Newtonsoft.Json.Linq;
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

        public static string JTokenToHexString(JToken colorToken)
        {
            if (colorToken != null && colorToken.Type == JTokenType.Array)
            {
                JArray colorArray = (JArray)colorToken;

                if (colorArray.Count >= 3)
                {
                    double r = colorArray[0].Value<double>();
                    double g = colorArray[1].Value<double>();
                    double b = colorArray[2].Value<double>();

                    int rInt = (int)Math.Round(r * 255.0);
                    int gInt = (int)Math.Round(g * 255.0);
                    int bInt = (int)Math.Round(b * 255.0);

                    rInt = Math.Max(0, Math.Min(255, rInt));
                    gInt = Math.Max(0, Math.Min(255, gInt));
                    bInt = Math.Max(0, Math.Min(255, bInt));

                    return $"{rInt:X2}{gInt:X2}{bInt:X2}";
                }
            }
            return "000000";
        }
    }
}
