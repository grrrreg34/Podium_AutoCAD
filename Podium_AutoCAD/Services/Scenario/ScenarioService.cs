using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Podium_AutoCAD.Config;
using Podium_AutoCAD.Dtos;
using Podium_AutoCAD.ViewModels;
using RestSharp;

namespace Podium_AutoCAD.Services
{
    public class ScenarioService
    {
        private readonly MainViewModel _mainVm;
        public ScenarioService(MainViewModel vm)
        {
            _mainVm = vm;
        }
        public List<Scenario> GetAllScenarios(string projectId)
        {
            var client = new RestClient(_mainVm.AppConfig.PodiumUrl);
            var request = new RestRequest($"/api/env/scenario/projects/{projectId}/scenarios", Method.Get);
            request.AddHeader("Authorization", $"Bearer {_mainVm.Auth.IdToken}");
            request.AddHeader("Content-Type", "application/json");

            RestResponse response = client.Execute(request);
            List<Scenario> data = JsonConvert.DeserializeObject<List<Scenario>>(response.Content);

            return data;
        }
    }
}
