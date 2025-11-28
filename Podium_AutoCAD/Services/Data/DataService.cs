using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Data;
using Podium_AutoCAD.Json;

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
        public List<ElementIdentifier>? AllIdentifiers { get; private set; } = null;

        public IEnumerable<IDrawableData>? GetAllDrawableData()
        {
            if (this.RawModelData == null) return null;
            return JsonDataExtractor.GetMappedData(this.RawModelData);
        }

        public IEnumerable<IDrawableData>? GetSpatialData()
        {
            if (this.RawModelData == null) return null;
            return JsonDataExtractor.GetMappedData(this.RawModelData, "spatial");
        }

        public IEnumerable<IDrawableData>? GetStructuralData()
        {
            if (this.RawModelData == null) return null;
            return JsonDataExtractor.GetMappedData(this.RawModelData, "structural");
        }

        public IEnumerable<IDrawableData>? GetServicesData()
        {
            if (this.RawModelData == null) return null;
            return JsonDataExtractor.GetMappedData(this.RawModelData, "services");
        }

        public void LoadModelData(JObject rawData)
        {
            this.RawModelData = rawData;

            JArray elementsArray = (JArray)rawData["elements"];
            this.AllIdentifiers = elementsArray.ToObject<List<ElementIdentifier>>();
        }

    }
}
