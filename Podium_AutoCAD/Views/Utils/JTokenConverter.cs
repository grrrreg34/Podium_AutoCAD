using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using System.Windows.Data;

namespace Podium_AutoCAD.Views
{
    public class JTokenConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is JToken token)
            {
                // Handle different JToken types
                return token.Type switch
                {
                    JTokenType.Object => "[Object]",
                    JTokenType.Array => $"[Array with {token.Count()} items]",
                    JTokenType.Null => "null",
                    _ => token.ToString()
                };
            }
            return value;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return JToken.FromObject(value);
            //throw new NotImplementedException();
        }
    }
}
