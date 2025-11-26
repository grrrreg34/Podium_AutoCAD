using Newtonsoft.Json.Linq;

namespace Podium_AutoCAD.Data
{
    public interface IDrawableData
    {
        string Id { get; set; }
        string Type { get; set; }
        string Nature { get; set; }
        string Name { get; set; }
        List<JToken> PlacementDataList { get; set; }
    }
}
