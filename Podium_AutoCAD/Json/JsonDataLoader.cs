using Autodesk.AutoCAD.EditorInput;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.IO;
using System.Text;

namespace Podium_AutoCAD.Json
{
    using CommandMethods = Commands.Commands;

    public static class JsonDataLoader
    {
        public static JObject LoadRootJson(Editor ed)
        {
            // 1. Check if the file path has been set 
            if (string.IsNullOrEmpty(CommandMethods.SelectedJsonPath))
            {
                ed.WriteMessage("\nError: No Json filepath has been set yet. Please run PODIUM_SETFILEPATH.");
                return null;
            }

            string jsonFilePath = CommandMethods.SelectedJsonPath;

            // 2. Check if the file exists
            if (!File.Exists(jsonFilePath))
            {
                ed.WriteMessage($"\nError: JSON file not found at path: {jsonFilePath}");
                return null;
            }

            // 3. Load and Parse the JSON
            try
            {
                string jsonText = File.ReadAllText(jsonFilePath, Encoding.UTF8);
                return JObject.Parse(jsonText);
            }
            catch (Exception ex)
            {
                ed.WriteMessage($"\nError loading or parsing JSON: {ex.Message}");
                return null;
            }
        }

        public static void SaveModifiedJson(JObject jsonRoot, Editor ed)
        {
            string originalPath = CommandMethods.SelectedJsonPath;
            if (string.IsNullOrEmpty(originalPath)) return;

            try
            {
                string? directory = Path.GetDirectoryName(originalPath);
                string fileName = Path.GetFileNameWithoutExtension(originalPath);
                string extension = Path.GetExtension(originalPath);

                if (string.IsNullOrEmpty(directory))
                {
                    ed.WriteMessage("\nFATAL ERROR: Could not determine directory from the original path.");
                    return;
                }

                string newFilePath;
                int counter = 0;
                bool pathFound = false;

                do
                {
                    string suffix = (counter == 0) ? "_MODIFIED" : $"_MODIFIED({counter})";

                    newFilePath = Path.Combine(directory!, $"{fileName}{suffix}{extension}");

                    if (!File.Exists(newFilePath))
                    {
                        pathFound = true;
                    }
                    else
                    {
                        counter++;
                    }
                } while (!pathFound);

                JsonSerializer serializer = new JsonSerializer
                {
                    Formatting = Formatting.Indented,
                };

                using (StreamWriter sw = new StreamWriter(newFilePath))
                using (JsonTextWriter jtw = new JsonTextWriter(sw))
                {
                    serializer.Serialize(jtw, jsonRoot);
                }

                ed.WriteMessage($"\n\nJSON file successfully updated and saved to:\n{newFilePath}");
            }
            catch (Exception ex)
            {
                ed.WriteMessage($"\nFATAL ERROR: Could not save modified JSON file: {ex.Message}");
            }
        }
    }
}
