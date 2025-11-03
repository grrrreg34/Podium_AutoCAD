using Newtonsoft.Json.Linq;

namespace Podium_AutoCAD.Data
{
    public interface IDrawableData
    {
        string Id { get; set; }
        List<JToken> PlacementDataList { get; set; }
    }
}
