using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Data;
using Podium_AutoCAD.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Podium_AutoCAD.Services.Data
{
    public class DataService
    {
        private static DataService? _instance;

        private DataService() { }

        public static DataService Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new DataService();
                }
                return _instance;
            }
        }

        public string SelectedModelId { get; set; } = string.Empty;
        public JObject? RawModelData { get; private set; } = null;
        public List<IDrawableData>? AllDataToDraw { get; private set; } = null;

        public void LoadModelData(JObject rawData)
        {
            this.RawModelData = rawData;
            this.AllDataToDraw = JsonDataExtractor.GetMappedData(rawData).ToList();
        }

    }
}
