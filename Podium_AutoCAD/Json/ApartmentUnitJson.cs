using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Podium_AutoCAD.Json
{
    public class ApartmentUnitJson
    {
        public class Coordinate
        {
            public double x { get; set; }
            public double y { get; set; }
        }

        public class Profile
        {
            public List<Coordinate> outerLoop { get; set; }
            public List<object> innerLoops { get; set; } = new List<object>();
        }

        public class Value
        {
            public double depth { get; set; }
            public Profile profile { get; set; }
        }

        public class StyleValue
        {
            public List<double> color { get; set; }
            public double opacity { get; set; }
        }

        public class Style
        {
            public string type { get; set; }
            public StyleValue value { get; set; }
        }

        public class PrimaryGeometry
        {
            public string type { get; set; }
            public string unit { get; set; }
            public Style style { get; set; }
            public Value value { get; set; }
        }

        public class widthValue
        {
            public string unit { get; set; }
            public double value { get; set; }
        }
        public class heightValue
        {
            public string unit { get; set; }
            public double value { get; set; }
        }
        public class lengthValue
        {
            public string unit { get; set; }
            public double value { get; set; }
        }

        public class unitDimensions
        {
            public widthValue width { get; set; }
            public heightValue height { get; set; } 
            public lengthValue length { get; set; } 
        }

        public class JsonElementBase
        {
            [JsonProperty(Order = 1)]
            public string id { get; set; }

            [JsonProperty(Order = 2)]
            public string hash { get; set; }

            [JsonProperty(Order = 3)]
            public string name { get; set; }

            [JsonProperty(Order = 4)]
            public string type { get; set; }

            [JsonProperty(Order = 5)]
            public string nature { get; set; }

            [JsonProperty(Order = 6)]
            public Dictionary<string, PrimaryGeometry> geometry { get; set; }
        }
        public class DynamicFacetsRoom
        {
            public string name { get; set; }
            public string uniclassCode { get; set; }
            public string componentType { get; set; }
            public string metricRefCode { get; set; }
        }
        public class DynamicFacetsUnit
        {
            public string type { get; set; }
            public bool mirror { get; set; }
            public string location { get; set; }
            public double bedroomArea { get; set; }
            public double bathroomArea { get; set; }
            public double livingroomArea { get; set; }
            public int bedroomCount { get; set; }
            public int bathroomCount { get; set; }
            public int livingroomCount { get; set; }
            public string uniClassCode { get; set; }
            public string metricRefCode { get; set; }
            public unitDimensions unitDimensions { get; set; }
        }

        public class TemplateUnit
        {
            public string id { get; set; }
            public string name { get; set; }
            public string templateVersion { get; set; }
        }

        public class JsonElementRoom : JsonElementBase
        {
            [JsonProperty(Order = 7)]
            public DynamicFacetsRoom dynamicFacets { get; set; }
        }
        public class JsonElementUnit : JsonElementBase
        {
            [JsonProperty(Order = 7)]
            public TemplateUnit template { get; set; }

            [JsonProperty(Order = 8)]
            public DynamicFacetsUnit dynamicFacets { get; set; }
        }

        public class JsonRelationship
        {
            public string id { get; set; }
            public string hash { get; set; }
            public string type { get; set; }
            public string nature { get; set; }
            public string sourceId { get; set; }
            public string targetId { get; set; }
            public DynamicFacetsRelationship dynamicFacets { get; set; }
        }

        public class ThreeDCoordinate
        {
            public double x { get; set; }
            public double y { get; set; }
            public double z { get; set; }
        }
        public class PlacementValue
        {
            public ThreeDCoordinate xAxis { get; set; }
            public ThreeDCoordinate yAxis { get; set; }
            public ThreeDCoordinate zAxis { get; set; }
            public ThreeDCoordinate origin { get; set; }
        }
        public class Placement
        {
            public PlacementValue value { get; set; }
        }

        public class DynamicFacetsRelationship
        {
            public Placement placement { get; set; }
        }

        public class ElementContainer
        {
            [JsonProperty(Order = 1)]
            public List<object> errors { get; set; } = new List<object>();
            
            [JsonProperty(Order = 2)]
            public List<JsonElementBase> elements { get; set; }

            [JsonProperty(Order = 3)]
            public bool isCustom { get; set; } = true;

            [JsonProperty(Order = 4)]
            public List<JsonRelationship> relationships { get; set; }
        }
    }
}
