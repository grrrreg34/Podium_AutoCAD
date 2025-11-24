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
    public class ProjectPayload
    {
        [JsonProperty("filters")]
        public List<Filter> Filters { get; set; }

        [JsonProperty("sort")]
        public string Sort { get; set; }

        [JsonProperty("page")]
        public int Page { get; set; }

        [JsonProperty("perPage")]
        public int PerPage { get; set; }
        public static ProjectPayload? FromJson(string json) => JsonConvert.DeserializeObject<ProjectPayload>(json, ProjectPayloadConverter.Settings);
        public static ProjectPayload Default(string owner=null)
        {

            var ownerFilter = owner == null ? new List<string>() : new List<string>() { owner };
            return new ProjectPayload()
            {
                Filters = new List<Filter>
                {
                    new Filter(){ Key="type", Values=new List<string>{"private", "shared"} },
                    new Filter(){ Key="owner", Values= ownerFilter },
                    new Filter(){ Key="typology", Values=new List<string>{"Industrial", "Residential"} },
                    new Filter(){ Key="name", Values=new List<string>() }
                },
                Sort = "updated desc",
                Page = 1,
                PerPage = 20
            };
        }
    }

    public class Filter
    {
        [JsonProperty("key")]
        public string Key { get; set; }

        [JsonProperty("values")]
        public List<string> Values { get; set; }
    }

    public static class Serialize
    {
        public static string ToJson(this ProjectPayload self) => JsonConvert.SerializeObject(self, ProjectPayloadConverter.Settings);
    }

    internal static class ProjectPayloadConverter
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
