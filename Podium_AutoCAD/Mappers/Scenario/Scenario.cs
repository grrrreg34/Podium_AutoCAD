using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Podium_AutoCAD.Dtos
{
    public class Scenario
    {
        [JsonIgnore]
        [JsonProperty("config")]
        public object Config { get; set; }

        [JsonProperty("id")]
        public Guid Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("baseline")]
        public bool Baseline { get; set; }

        [JsonProperty("phase")]
        public long Phase { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("projectId")]
        public Guid ProjectId { get; set; }

        [JsonProperty("modelId")]
        public Guid? ModelId { get; set; }

        [JsonProperty("isActive")]
        public bool IsActive { get; set; }

        [JsonProperty("dynamicFacets")]
        public dynamic DynamicFacets { get; set; }

        [JsonProperty("snapshot")]
        public string? Snapshot { get; set; }

        [JsonProperty("unitSystem")]
        public long UnitSystem { get; set; }

        //[JsonProperty("currencyCode")]
        //public long CurrencyCode { get; set; }

        [JsonProperty("state")]
        public object? State { get; set; }

        [JsonProperty("createdBy")]
        public string CreatedBy { get; set; }

        [JsonProperty("created")]
        public DateTimeOffset Created { get; set; }

        [JsonProperty("updatedBy")]
        public string? UpdatedBy { get; set; }

        [JsonProperty("updated")]
        public DateTimeOffset Updated { get; set; }

        [JsonProperty("status")]
        public string Status { get; set; }

    }

}
