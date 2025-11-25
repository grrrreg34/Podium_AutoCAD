using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace Podium_AutoCAD
{
    public static class Tenants
    {
        public const string PODIUM_DEV_URL = "podium.app-dev.podium.io";
        public const string PODIUM_QA_URL = "podium.app-qa.podium.io";
        public const string PODIUM_QA = "Podium-QA";
        public const string PODIUM = "Podium-Prod";
        public const string LNT = "L&T";
        public const string JTC = "JTC";
        public const string LL_AUSTRALIA_RESI = "LL Australia Resi";
        public const string LENDLEASE_AUSTRALIA = "Lendlease Australia";
        public const string SOILBUILD = "Soilbuild";
        public const string BIMAGE = "BIMAGE";
        public const string GREYFORM = "Greyform";
        public const string SUNWAY = "Sunway";
        public const string ABB = "ABB";
        public const string ALSTOM = "Alstom";
        public const string AUTODESK = "Autodesk";
        public const string BBR = "BBR";
        public const string CONTINENTAL_STEEL = "Continental Steel";
        public const string DAIKIN = "Daikin";
        public const string GREYFORM_DEVELOPER = "Greyform-Developer";
        public const string JIN_CHENG = "Jin Cheng";
        public const string JS_CREATES = "JS Creates";
        public const string LEVIAT = "Leviat";
        public const string M_METAL = "M Metal";
        public const string PRECAST_CONCRETE = "Precast Concrete Pte. Ltd.";
        public const string SCHINDLER = "Schindler";
        public const string SCHNEIDER_ELECTRIC = "Schneider Electric";
        public const string STOLZ_ENGINEERING = "Stolz Engineering";
        public const string SUMITOMO_FORESTRY = "Sumitomo Forestry";
        public const string SURBANA_JURONG = "Surbana Jurong";
        public const string TOM = "TOM";
        public const string AECOM = "AECOM";
        public const string BCA = "BCA";
        public const string DP_ARCHITECTS = "DP Architects";
        public const string HASSELL_STUDIO = "Hassell Studio";
        public const string HK_SINC = "HK Sinc";
        public const string LL_INTEGRATED_SOLUTIONS = "LL Integrated Solutions";
        public const string NETTITUDE = "Nettitude";
        public const string ONG_ONG = "Ong & Ong";
        public const string SAA = "SAA";
        public const string URA = "URA";
        public const string AZIZI = "Azizi";
        public const string LENDLEASE_ASIA = "Lendlease Asia";
        public const string SOBHA = "Sobha";
        public const string JACOBS = "Jacobs";
        public const string ENARI = "Enari";
        public const string GODREJ = "Godrej";
        public static Dictionary<string, string> TenantMap = new Dictionary<string, string>()
        {
            { PODIUM_QA , "https://podium.app-qa.podium.io" },
            { PODIUM, "https://podium.app.podium.io" },
            { LNT, "https://larsentoubro.app.podium.io" },
            { JTC, "https://jtc-org.app.podium.io" },
            { LL_AUSTRALIA_RESI, "https://llausresi.app.podium.io" },
            { LENDLEASE_AUSTRALIA, "https://llaus.app.podium.io" },
            { SOILBUILD, "https://soilbuild.app.podium.io" },
            { BIMAGE, "https://bimage.app.podium.io" },
            { GREYFORM, "https://greyform.app.podium.io" },
            { SUNWAY, "https://sunway.app.podium.io" },
            { ABB, "https://abb-org.app.podium.io" },
            { ALSTOM, "https://alstom.app.podium.io" },
            { AUTODESK, "https://autodesk.app.podium.io" },
            { BBR, "https://bbr-org.app.podium.io" },
            { CONTINENTAL_STEEL, "https://continentalsteel.app.podium.io" },
            { DAIKIN, "https://daikin.app.podium.io" },
            { GREYFORM_DEVELOPER, "https://greyform-dev.app.podium.io" },
            { JIN_CHENG, "https://jincheng.app.podium.io" },
            { JS_CREATES, "https://jscreates.app.podium.io" },
            { LEVIAT, "https://leviat.app.podium.io" },
            { M_METAL, "https://mmetal.app.podium.io" },
            { PRECAST_CONCRETE, "https://precastconcrete.app.podium.io" },
            { SCHINDLER, "https://schindler.app.podium.io" },
            { SCHNEIDER_ELECTRIC, "https://schneider.app.podium.io" },
            { STOLZ_ENGINEERING, "https://stolz.app.podium.io" },
            { SUMITOMO_FORESTRY, "https://sumitomo.app.podium.io" },
            { SURBANA_JURONG, "https://surbanajurong.app.podium.io" },
            { TOM, "https://tom-org.app.podium.io" },
            { AECOM, "https://aecom.app.podium.io" },
            { BCA, "https://bca-org.app.podium.io" },
            { DP_ARCHITECTS, "https://dparchitects.app.podium.io" },
            { HASSELL_STUDIO, "https://hassell.app.podium.io" },
            { HK_SINC, "https://hksinc.app.podium.io" },
            { LL_INTEGRATED_SOLUTIONS, "https://llint.app.podium.io" },
            { NETTITUDE, "https://nettitude.app.podium.io" },
            { ONG_ONG, "https://ongong.app.podium.io" },
            { SAA, "https://saa-org.app.podium.io" },
            { URA, "https://ura-org.app.podium.io" },
            { AZIZI, "https://azizi.app.podium.io" },
            { LENDLEASE_ASIA, "https://llasia.app.podium.io" },
            { SOBHA, "https://sobha.app.podium.io" },
            { JACOBS, "https://jacobs.app.podium.io" },
            { ENARI, "https://enari.app.podium.io" },
            { GODREJ, "https://godrej.app.podium.io" }

        };
    }
}
