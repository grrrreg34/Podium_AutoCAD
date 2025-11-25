using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Podium_AutoCAD.Dtos
{
    public partial class Relationship
    {
        [JsonProperty("id")]
        public Guid Id { get; set; }

        [JsonProperty("type")]
        public string Type { get; set; }

        [JsonProperty("nature")]
        public string Nature { get; set; }

        [JsonProperty("domains")]
        public List<object> Domains { get; set; }

        [JsonProperty("version")]
        public long Version { get; set; }

        [JsonProperty("parentId")]
        public object ParentId { get; set; }

        [JsonProperty("facets")]
        public object Facets { get; set; }

        [JsonProperty("sourceId")]
        public Guid SourceId { get; set; }

        [JsonProperty("targetId")]
        public Guid TargetId { get; set; }

        [JsonProperty("dynamicFacets", NullValueHandling = NullValueHandling.Ignore)]
        public JObject DynamicFacets { get; set; }
    }
}
