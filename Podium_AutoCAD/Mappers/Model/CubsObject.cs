using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using System.Windows.Media;
using Newtonsoft.Json.Linq;

namespace Podium_AutoCAD.Models.CubsModel.CubsObject
{
    public class CubsObject
    {
        [JsonProperty("id")]
        public Guid Id { get; set; }

        [JsonProperty("type")]
        public string Type { get; set; }

        [JsonProperty("nature")]
        public string Nature { get; set; }

        [JsonProperty("name", NullValueHandling = NullValueHandling.Ignore)]
        public string Name { get; set; }

        [JsonProperty("dynamicFacets")]
        public JObject DynamicFacets { get; set; }

        [JsonProperty("domains")]
        public List<object> Domains { get; set; }

        [JsonProperty("version")]
        public int Version { get; set; }

        [JsonProperty("parentId")]
        public object ParentId { get; set; }

        [JsonProperty("facets")]
        public object Facets { get; set; }

        [JsonProperty("criteria", NullValueHandling = NullValueHandling.Ignore)]
        public dynamic Criteria { get; set; }

        [JsonProperty("configurations", NullValueHandling = NullValueHandling.Ignore)]
        public object Configurations { get; set; }

        [JsonProperty("group")]
        public object Group { get; set; }

        //[JsonProperty("geometry", NullValueHandling = NullValueHandling.Ignore)]
        //public GeometryFacet Geometry { get; set; }

        [JsonProperty("dynamicFields", NullValueHandling = NullValueHandling.Ignore)]
        public object DynamicFields { get; set; }

        [JsonProperty("configId")]
        public object ConfigId { get; set; }

        [JsonProperty("origin")]
        public object Origin { get; set; }

        [JsonProperty("boundary")]
        public object Boundary { get; set; }

        [JsonProperty("metrics", NullValueHandling = NullValueHandling.Ignore)]
        public JObject Metrics { get; set; }

        [JsonProperty("country", NullValueHandling = NullValueHandling.Ignore)]
        public string Country { get; set; }

        [JsonProperty("proxy", NullValueHandling = NullValueHandling.Ignore)]
        public Proxy Proxy { get; set; }

        [JsonProperty("prototype", NullValueHandling = NullValueHandling.Ignore)]
        public JObject Prototype { get; set; }

        [JsonProperty("occurrence", NullValueHandling = NullValueHandling.Ignore)]
        public JObject Occurence { get; set; }

        public string ToString()
        {
            return "CubsObject-" + this.Type + "-" + this.Id.ToString();
        }

        public JToken GetFacetValue(string facetPath)
        {
            if (facetPath == null) return null;

            var jObj = JObject.FromObject(this);
            
            var val = jObj.SelectToken(facetPath);

            return val;
        }

       
    }
}
