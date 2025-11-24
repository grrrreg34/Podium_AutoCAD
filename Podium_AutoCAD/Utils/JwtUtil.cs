using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace Podium_AutoCAD.Utils
{
    public class JwtUtil
    {
        public static string DecodeJwtPayload(string token)
        {
            var parts = token.Split('.');
            if (parts.Length != 3) throw new ArgumentException("Invalid JWT");

            var payload = parts[1];
            payload = payload.Replace('-', '+').Replace('_', '/');

            switch (payload.Length % 4)
            {
                case 2: payload += "=="; break;
                case 3: payload += "="; break;
            }

            var bytes = Convert.FromBase64String(payload);
            var jsonStr = Encoding.UTF8.GetString(bytes);

            return Encoding.UTF8.GetString(bytes);
        }
    }
}
