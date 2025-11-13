using Newtonsoft.Json.Linq;

namespace Podium_AutoCAD.Data
{
    public class DetailedArc2dData : IDrawableData, IPodiumXData
    {
        public required string Id { get; set; }
        public required string Type { get; set; } = string.Empty;
        public required string Nature { get; set; }
        public required string Name { get; set; }
        public required JToken Center { get; set; }
        public double Radius { get; set; }
        public double Depth { get; set; }
        public string Color { get; set; } = string.Empty;
        public List<string> ParentIds { get; set; } = new();
        public List<JToken> PlacementDataList { get; set; } = new List<JToken>();
        public required string ProductVariant { get; set; } = string.Empty;
        public JObject? OriginalJObject { get; set; }
    }
}