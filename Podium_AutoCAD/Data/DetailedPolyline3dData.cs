using Newtonsoft.Json.Linq;

namespace Podium_AutoCAD.Data
{
    public class DetailedPolyline3dData : IDrawableData
    {
        public required string    Id { get; set; }
        public string? Type { get; set; }
        public string? Nature { get; set; }
        public string? Name { get; set; }
        public JToken? Coordinates { get; set; } // Made nullable to satisfy CS8618
        public string? Color { get; set; }
        public List<string> ParentIds { get; set; } = new();
        public List<JToken> PlacementDataList { get; set; } = new List<JToken>();
    }
}
