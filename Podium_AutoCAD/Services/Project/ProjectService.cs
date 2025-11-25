using System.Net.Http;
using Newtonsoft.Json;
using Podium_AutoCAD.Dtos;
using Podium_AutoCAD.ViewModels;
using RestSharp;

namespace Podium_AutoCAD.Services
{
    public class ProjectService
    {
        private MainViewModel _mainVm;
        public ProjectService(MainViewModel vm)
        {
            _mainVm = vm;
        }

        public List<Project> GetUserProjects()
        {
            var client = new RestClient(_mainVm.AppConfig.PodiumUrl);
            var request = new RestRequest("/api/env/scenario/projects/v1/fetch", Method.Post);
            request.AddHeader("Authorization", $"Bearer {_mainVm.Auth.IdToken}");
            request.AddHeader("Content-Type", "application/json");

            var body = JsonConvert.SerializeObject(ProjectPayload.Default(_mainVm.Auth.GetUserId()));
            request.AddStringBody(body, DataFormat.Json);

            try
            {
                RestResponse response = client.Execute(request);

                if (response.IsSuccessful)
                {
                    ProjectDto? data = JsonConvert.DeserializeObject<ProjectDto>(response.Content);

                    return data.Data;
                }
                else
                {
                    throw new HttpRequestException(response.ErrorMessage);
                }
            }
            catch (Exception ex)
            {
                throw ex;
            }

        }
    }
}
