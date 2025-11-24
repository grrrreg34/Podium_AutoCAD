using Newtonsoft.Json;
using Podium_AutoCAD.Config;
using Podium_AutoCAD.Dtos;
using RestSharp;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Podium_AutoCAD.Services.Auth
{
    public class AuthService : IAuthService
    {
        private IAppConfig Configuration { get; set; }
        public AuthService(IAppConfig config){
            this.Configuration = config;   
        }
        public AuthDto? Authenticate(string username, string password)
        {
            var client = new RestClient("https://www.googleapis.com");
            var request = new RestRequest($"/identitytoolkit/v3/relyingparty/verifyPassword?key={Configuration.GIPSecret}",Method.Post);
            request.AddHeader("Content-Type", "application/x-www-form-urlencoded");
            request.AddParameter("email", username);
            request.AddParameter("password", password);
            request.AddParameter("tenantId", Configuration.TenantId);
            request.AddParameter("returnSecureToken", "true");


            try
            {
                RestResponse response = client.Execute(request);


                if (response.Content.Contains("INVALID_PASSWORD"))
                {
                    return null;
                }
                if (response.IsSuccessful)
                {
                    var txt = response.Content;

                    AuthDto? data = JsonConvert.DeserializeObject<AuthDto>(response.Content);

                    return data;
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
