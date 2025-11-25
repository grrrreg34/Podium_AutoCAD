using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace Podium_AutoCAD.Models.CubsModel.CubsObject
{
    public class Proxy
    {
        [JsonProperty("action")]
        public string Action { get; set; }

        [JsonProperty("relationshipType")]
        public List<object> RelationshipType { get; set; }

        [JsonProperty("originId")]
        public Guid OriginId { get; set; }

        [JsonProperty("proxyInfo")]
        public List<ProxyInfo> ProxyInfo { get; set; }
    }

    public class ProxyInfo
    {
        [JsonProperty("space")]
        public string Space { get; set; }

        [JsonProperty("modelId")]
        public Guid ModelId { get; set; }

        [JsonProperty("version")]
        public long Version { get; set; }
    }
}
