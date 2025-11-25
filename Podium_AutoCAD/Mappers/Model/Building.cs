using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Podium_AutoCAD.Models.CubsModel.CubsObject;

namespace Podium_AutoCAD.Models.CubsModel.CubsObject
{
    public class Building : CubsObject
    {
        [JsonProperty("proxy")]
        public Proxy Proxy { get; set; }
    }
}
