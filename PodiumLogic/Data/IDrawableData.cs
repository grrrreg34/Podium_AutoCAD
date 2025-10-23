using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PodiumLogic.Data
{
    public interface IDrawableData
    {
        string Id { get; set; }
        List<JToken> PlacementDataList { get; set; }
    }
}
