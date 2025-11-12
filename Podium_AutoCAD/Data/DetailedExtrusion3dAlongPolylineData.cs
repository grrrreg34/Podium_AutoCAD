using Newtonsoft.Json.Linq;

namespace Podium_AutoCAD.Data
{
    public class DetailedExtrusion3dAlongPolylineData : IDrawableData, IPodiumXData
    {
        public required string Id { get; set; }
        public required string Type { get; set; } = string.Empty;
        public required string Nature { get; set; }
        public required string Name { get; set; }
        public required JToken OuterLoop { get; set; }
        public required JToken ExtrusionPath { get; set; }
        public string Color { get; set; } = string.Empty;
        public List<string> ParentIds { get; set; } = new();
        public List<JToken> PlacementDataList { get; set; } = new List<JToken>();
        public double Depth { get; set; }
        public required string ProductVariant { get; set; } = string.Empty;
        public JObject? OriginalJObject { get; set; }
    }
}
