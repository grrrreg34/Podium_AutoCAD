using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PodiumLogic.Data
{
    public class DetailedExtrusionData : IDrawableData
    {
        public string Id { get; set; }
        public string Type { get; set; }
        public string Nature { get; set; }
        public string Name { get; set; }
        public JToken OuterLoop { get; set; }
        public string Color { get; set; }
        public List<string> ParentIds { get; set; } = new();
        public List<JToken> PlacementDataList { get; set; } = new List<JToken>();
        public double Depth { get; set; }
        public string ProductVariant { get; set; }
        public JObject OriginalJObject { get; set; }
    }
}
