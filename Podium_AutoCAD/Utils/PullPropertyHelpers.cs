using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Constants;
using Podium_AutoCAD.Filters;
using Podium_AutoCAD.Services.Data;
using System.IO;
using System.Text;
using static Podium_AutoCAD.ViewModels.ScenarioViewModel;

namespace Podium_AutoCAD.Utils
{
    public class PullPropertyHelpers
    {
        private class ElementIdentifier
        {
            [JsonProperty("id")]
            public string ElementId { get; set; }

            [JsonProperty("facets")]
            public JObject? Facets { get; set; }
        }

        public static Dictionary<string, object?> FlattenJson(JObject json, string path = "")
        {
            var flatData = new Dictionary<string, object?>();

            foreach (var property in json.Properties())
            {
                string currentPath = string.IsNullOrEmpty(path) ? property.Name : $"{path}.{property.Name}";

                switch (property.Value.Type)
                {
                    case JTokenType.Object:
                        foreach (var item in FlattenJson((JObject)property.Value, currentPath))
                        {
                            flatData.Add(item.Key, item.Value);
                        }
                        break;

                    case JTokenType.Array:
                        JArray array = (JArray)property.Value;
                        for (int i = 0; i < array.Count; i++)
                        {
                            JToken token = array[i];
                            string arrayPath = $"{currentPath}[{i}]";

                            if (token.Type == JTokenType.Object)
                            {
                                foreach (var item in FlattenJson((JObject)token, arrayPath))
                                {
                                    flatData.Add(item.Key, item.Value);
                                }
                            }
                            else
                            {
                                flatData.Add(arrayPath, token.ToObject<object>());
                            }
                        }
                        break;

                    default:
                        flatData.Add(currentPath, property.Value.ToObject<object>());
                        break;
                }
            }
            return flatData;
        }

        public static string GenerateCsv(List<Dictionary<string, object?>> flatData)
        {
            var allHeaders = new HashSet<string>();

            foreach (var flatElement in flatData)
            {
                foreach (var key in flatElement.Keys)
                {
                    allHeaders.Add(key);
                }
            }

            var sortedHeaders = allHeaders.OrderBy(h => h).ToList();

            var csv = new StringBuilder();

            csv.AppendLine(string.Join(",", sortedHeaders.Select(h => $"\"{h.Replace("\"", "\"\"")}\"")));

            foreach (var flatElement in flatData)
            {
                var rowValues = sortedHeaders.Select(header =>
                {
                    if (flatElement.TryGetValue(header, out object? value))
                    {
                        string cellValue = value?.ToString() ?? string.Empty;
                        return $"\"{cellValue.Replace("\"", "\"\"")}\"";
                    }
                    return string.Empty;
                });
                csv.AppendLine(string.Join(",", rowValues));
            }

            return csv.ToString();
        }

        public static void SaveCsvToDownloads(string csvContent, string defaultFileName)
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;

            string downloadsPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            downloadsPath = Path.Combine(downloadsPath, "Downloads");
            if (!Directory.Exists(downloadsPath))
            {
                Directory.CreateDirectory(downloadsPath);
            }

            string filePath = Path.Combine(downloadsPath, defaultFileName);

            int count = 1;
            string fileNameOnly = Path.GetFileNameWithoutExtension(filePath);
            string extension = Path.GetExtension(filePath);
            string newFilePath = filePath;

            while (File.Exists(newFilePath))
            {
                newFilePath = Path.Combine(downloadsPath, $"{fileNameOnly} ({count}){extension}");
                count++;
            }

            try
            {
                File.WriteAllText(newFilePath, csvContent, Encoding.UTF8);
                ed.WriteMessage($"\nCSV saved to: {newFilePath}");
            }
            catch (Exception ex)
            {
            }
        }

        public static void GetSelectedElementIds()
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var ed = doc.Editor;

            // get user selection of 3d solids
            PromptSelectionResult psr = ed.GetSelection();

            if (psr.Status != PromptStatus.OK)
            {
                ed.WriteMessage("\nSelection cancelled. No solids were processed.");
                return;
            }

            // get element IDs from selected solids
            List<string> foundElementIds = new List<string>();

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                SelectionSet ss = psr.Value;

                foreach (SelectedObject selectedObject in ss)
                {
                    if (selectedObject != null)
                    {
                        Entity ent = tr.GetObject(selectedObject.ObjectId, OpenMode.ForRead) as Entity;

                        if (ent is Solid3d solid)
                        {
                            ResultBuffer rb = solid.GetXDataForApplication(GlobalConstants.PODIUM_APP_NAME);

                            if (rb != null)
                            {
                                string? elementId = AcadFilterHelpers.ExtractElementIdFromXData(rb);
                                if (!string.IsNullOrEmpty(elementId))
                                {
                                    foundElementIds.Add(elementId);
                                }
                            }
                        }
                    }
                }
                tr.Commit();
            }

            // try to get Podium model data
            JObject? podiumModelData = DataService.Instance.RawModelData;
            if (podiumModelData == null)
            {
                ed.WriteMessage($"\nNo Podium data detected. Set Model ID first.");
                return;
            }

            // process selection
            if (foundElementIds.Count > 0)
            {
                JArray elementsArray = (JArray)podiumModelData["elements"];
                List<ElementIdentifier>? identifiers = elementsArray.ToObject<List<ElementIdentifier>>();

                if (identifiers == null || identifiers.Count == 0 || foundElementIds.Count == 0)
                {
                    return;
                }

                foreach (string id in foundElementIds.Distinct())
                {
                    ElementIdentifier? matchedElement = identifiers
                        .FirstOrDefault(e => e.ElementId?.Equals(id, StringComparison.OrdinalIgnoreCase) == true);

                    if (matchedElement?.Facets != null)
                    {
                        JObject metricsToFlatten = matchedElement.Facets;
                        var flatMetrics = FlattenJson(metricsToFlatten);
                        ed.WriteMessage($"\n\n--- Metrics Found for Element ID: {id} ---");
                        foreach (var kvp in flatMetrics)
                        {
                            string key = kvp.Key;
                            object? value = kvp.Value;

                            if (key.EndsWith(".value", StringComparison.OrdinalIgnoreCase))
                            {
                                string baseName = key.Substring(0, key.Length - 6);
                                string unitKey = $"{baseName}.unit";

                                if (flatMetrics.TryGetValue(unitKey, out object? unitValue))
                                {
                                    ed.WriteMessage($"\n{baseName}: {value} {unitValue}");
                                }
                            }
                        }
                        ed.WriteMessage("\n-------------------------------------------");
                    }
                    else
                    {
                        ed.WriteMessage($"\nWarning: Element ID {id} found in selection but not in model data.");
                    }
                }
            }
            else
            {
                ed.WriteMessage("\nNo 3DSOLIDs found in the selection with the required XData.");
            }
        }
    }
}
