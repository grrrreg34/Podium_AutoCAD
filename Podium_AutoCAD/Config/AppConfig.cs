using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace Podium_AutoCAD.Config
{
    public class AppConfig : IAppConfig
    {
        [JsonProperty("userEmail")]
        public string UserEmail { get; set; }

        [JsonProperty("userPassword")]
        public string UserPassword { get; set; }

        [JsonProperty("tenantId")]
        public string TenantId { get; set; }

        [JsonProperty("podiumUrl")]
        public string PodiumUrl { get; set; }

        [JsonProperty("tenants")]
        public Dictionary<string, string> Tenants { get; set; }
        [JsonProperty("tenantUrls")]
        public Dictionary<string, string> TenantUrls { get; set; }
        [JsonProperty("secrets")]
        public Dictionary<string, string> Secrets { get; set; }
        public string GIPSecret { get; set; }


        public static AppConfig LoadConfig()
        {

            var assembly = Assembly.GetExecutingAssembly();
            var resourceName = "Podium_AutoCAD.Config.config.json";

            using (Stream stream = assembly.GetManifestResourceStream(resourceName))
            using (StreamReader reader = new StreamReader(stream))
            {
                string json = reader.ReadToEnd();
                return JsonConvert.DeserializeObject<AppConfig>(json);
            }
        }
    }


}
