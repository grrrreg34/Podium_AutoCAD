using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json;

namespace Podium_AutoCAD.Dtos
{
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class Project
    {
        [JsonProperty("id")]
        public Guid Id { get; set; }

        [JsonProperty("workflowStage")]
        public string WorkflowStage { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("typology")]
        public string Typology { get; set; }

        [JsonProperty("type")]
        public string Type { get; set; }

        [JsonProperty("createdBy")]
        public string CreatedBy { get; set; }

        [JsonProperty("contributors")]
        public Contributor[] Contributors { get; set; }

        [JsonProperty("organisations")]
        public Organisation[] Organisations { get; set; }

        [JsonProperty("address")]
        public string Address { get; set; }

        [JsonProperty("city")]
        public string City { get; set; }

        [JsonProperty("coordinates")]
        public double[][] Coordinates { get; set; }

        [JsonProperty("unitSystem")]
        public long UnitSystem { get; set; }

        //[JsonProperty("currencyCode")]
        //public long CurrencyCode { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("metadata")]
        public string Metadata { get; set; }

        [JsonProperty("metrics")]
        public object Metrics { get; set; }

        [JsonProperty("siteWorldCoordinates")]
        public object SiteWorldCoordinates { get; set; }

        [JsonProperty("summary")]
        public object Summary { get; set; }

        [JsonProperty("dynamicFacets")]
        public dynamic DynamicFacets { get; set; }

        [JsonProperty("created")]
        public DateTimeOffset Created { get; set; }

        [JsonProperty("updated")]
        public DateTimeOffset Updated { get; set; }

        [JsonProperty("updatedBy")]
        public string UpdatedBy { get; set; }

        [JsonProperty("workflowStageInstanceId")]
        public Guid WorkflowStageInstanceId { get; set; }

        [JsonProperty("baselineScenario")]
        public BaselineScenario BaselineScenario { get; set; }

        [JsonProperty("workgroupCode")]
        public object WorkgroupCode { get; set; }

        [JsonProperty("lastAccessedDate")]
        public object LastAccessedDate { get; set; }

        [JsonProperty("workHours")]
        public object WorkHours { get; set; }

        [JsonProperty("isSampleProject")]
        public bool IsSampleProject { get; set; }

        public static Project? FromJson(string json) => JsonConvert.DeserializeObject<Project>(json, Converter.Settings);
    }
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class BaselineScenario
    {
        [JsonProperty("id")]
        public Guid Id { get; set; }

        [JsonProperty("snapshot")]
        public string Snapshot { get; set; }
    }
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class Contributor
    {
        [JsonProperty("userId")]
        public string UserId { get; set; }

        [JsonProperty("type")]
        public string Type { get; set; }
    }
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class Organisation
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }
    }

    internal static class Converter
    {
        public static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
            DateParseHandling = DateParseHandling.None,
            Converters =
            {
                new IsoDateTimeConverter { DateTimeStyles = DateTimeStyles.AssumeUniversal }
            },
        };
    }

}
