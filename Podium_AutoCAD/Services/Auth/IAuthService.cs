using Podium_AutoCAD.Config;
using Podium_AutoCAD.Dtos;
using RestSharp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Podium_AutoCAD.Services.Auth
{
    public interface IAuthService
    {
        AuthDto? Authenticate(string username, string password);
    }
}
