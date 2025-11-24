using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace Podium_AutoCAD.Dtos
{
    public class ProjectDto
    {
        [JsonProperty("data")]
        public List<Project> Data { get; set; }

        [JsonProperty("metadata")]
        public Metadata Metadata { get; set; }
    }

    public class Metadata
    {
        [JsonProperty("page")]
        public long Page { get; set; }

        [JsonProperty("recordsPerPage")]
        public long RecordsPerPage { get; set; }

        [JsonProperty("totalPages")]
        public long TotalPages { get; set; }

        [JsonProperty("totalRecords")]
        public long TotalRecords { get; set; }
    }
}
