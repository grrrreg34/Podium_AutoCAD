using Newtonsoft.Json.Linq;

namespace Podium_AutoCAD.Data
{
    public interface IPodiumXData
    {
        string Id { get; }
        string Type { get; }
        string Nature { get; }
        string Name { get; }
        string ProductVariant { get; }
    }
}
