using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Config;
using Podium_AutoCAD.Services;
using Podium_AutoCAD.Services.Auth;
using Podium_AutoCAD.ViewModels;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;


namespace Podium_AutoCAD.Utils
{
    using static Podium_AutoCAD.ViewModels.ScenarioViewModel;
    using CommandMethods = Commands.Commands;

    public class PodiumHelpers
    {
        public IAppConfig Config { get; set; }

        private static void LoginToPodium(IAppConfig Config)
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            var (username, loadedPassword, tenant) = CredentialManager.LoadCredentials();
            if (username == null || loadedPassword == null || tenant == null)
            {
                ed.WriteMessage("\nError: No saved credentials found. Please login first.");
                return;
            }

            Config.UserEmail = username;
            Config.UserPassword = loadedPassword;
            Config.TenantId = tenant;

            Regex regex1 = new Regex(@"(?:https?://)?([^/]+)");
            Match match1 = regex1.Match(tenant);

            if (!match1.Success)
            {
                ed.WriteMessage("Tenant Url does not exist. Please contact support.");
                return;
            }
            var regexUrl = match1.Groups[1].Value;
            var matchingUrl = Config.TenantUrls.Keys.FirstOrDefault(url => url.Contains(regexUrl));
            if (matchingUrl == null)
            {
                ed.WriteMessage("Tenant Url does not exist. Please contact support.");
                return;
            }
            string tenantId = Config.TenantUrls[matchingUrl];

            string secret = "";
            if (matchingUrl.Contains("app-qa"))
            {
                secret = Config.Secrets["qa"];
            }
            else if (matchingUrl.Contains("app-dev"))
            {
                secret = Config.Secrets["dev"];
            }
            else
            {
                secret = Config.Secrets["prod"];
            }

            Config.TenantId = tenantId;
            Config.PodiumUrl = matchingUrl;
            Config.GIPSecret = secret;
        }
        private class ElementIdentifier
        {
            [JsonProperty("type")]
            public string Type { get; set; }

            [JsonProperty("proxy")]
            public ProxyContainer Proxy { get; set; }
        }

        public static JObject GetDataFromModelId()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            var Config = AppConfig.LoadConfig();
            LoginToPodium(Config);
            if (Config.UserPassword == "")
            {
                ed.WriteMessage("\nError: Could not connect to Podium. Please contact support.");
                return null;
            }

            var authService = new AuthService(Config);
            var auth = authService.Authenticate(Config.UserEmail, Config.UserPassword);

            if (string.IsNullOrEmpty(CommandMethods.SelectedModelId))
            {
                ed.WriteMessage("\nError: No Podium ModelId has been set yet.");
                return null;
            }

            string modelId = CommandMethods.SelectedModelId;

            JObject? modelData = null;

            var modelService = new ModelService();
            modelData = modelService.GetModel(modelId, Config.PodiumUrl, auth.IdToken);
            if (modelData == null)
            {
                ed.WriteMessage("\nError: Could not retrieve model data from Podium.");
                return null;
            }
            return modelData;
        }
    }
}
