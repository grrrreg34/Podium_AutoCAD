using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Models.CubsModel.CubsObject;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace Podium_AutoCAD.Dtos
{
    public class CubsModel
    {
        [JsonProperty("schemaVersion")]
        public string SchemaVersion { get; set; }

        [JsonProperty("modelId")]
        public Guid ModelId { get; set; }

        [JsonProperty("relationships")]
        public List<object> Relationships { get; set; }

        [JsonProperty("siteModelId")]
        public Guid SiteModelId { get; set; }

        [JsonProperty("version")]
        public int Version { get; set; }

        [JsonProperty("errors")]
        public List<object> Errors { get; set; }

        [JsonProperty("elements")]
        public List<CubsObject> Elements { get; set; }

        public bool IsBuildingModel(out CubsObject buildingObject)
        {
            buildingObject = Elements.Find(cubsObj => cubsObj.Type.Equals("building"));

            return buildingObject != null;
        }
    }
}
