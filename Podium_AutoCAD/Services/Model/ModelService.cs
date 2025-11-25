using Microsoft.VisualBasic.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Config;
using Podium_AutoCAD.Dtos;
using Podium_AutoCAD.ViewModels;
using RestSharp;
using System.IO;
using System.Net.Http;

namespace Podium_AutoCAD.Services
{
    public class ModelService
    {
        public ModelService() { }

        public JObject GetModel(string modelId, string podiumUrl, string token)
        {
            var client = new RestClient(podiumUrl);
            var request = new RestRequest($"/api/cubs/modelruntime/v1/models/{modelId}", Method.Get);
            request.AddHeader("Authorization", $"Bearer {token}");
            request.AddHeader("Content-Type", "application/json");

            try
            {
                RestResponse response = client.Execute(request);

                if (response.IsSuccessful)
                {
                    //ModelDto? data = JsonConvert.DeserializeObject<ModelDto>(response.Content);
                    //return data.Data;
                    ModelDto? data = JsonConvert.DeserializeObject<ModelDto>(response.Content);

                    if (data?.Data != null)
                    {
                        return data.Data;
                    }

                    return new JObject();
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
