using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;

namespace Podium_AutoCAD.Data
{
    public class ElementIdentifier
    {
        [JsonProperty("id")]
        public string? ElementId { get; set; }

        //[JsonProperty("facets")]
        //public JObject? Facets { get; set; }

        [JsonProperty("type")]
        public string? Type { get; set; }

        //[JsonProperty("nature")]
        //public string? Nature { get; set; }

        [JsonProperty("proxy")]
        public ProxyContainer? Proxy { get; set; }
    }

    public class ProxyContainer
    {
        [JsonProperty("proxyInfo")]
        public List<ProxyInfoItem>? ProxyInfo { get; set; }
    }

    public class ProxyInfoItem
    {
        [JsonProperty("modelId")]
        public string? ModelId { get; set; }
    }
}
