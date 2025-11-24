using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Podium_AutoCAD.Config
{
    public interface IAppConfig
    {
        public string UserEmail { get; set; }
        public string UserPassword { get; set; }
        public string TenantId { get; set; }
        public string GIPSecret { get; set; }
        public string ProdSecret { get; set; }
        public string QaSecret { get; set; }
        public string PodiumUrl { get; set; }
        public Dictionary<string, string> Tenants { get; set; }
        public Dictionary<string, string> TenantUrls { get; set; }
    }
}
