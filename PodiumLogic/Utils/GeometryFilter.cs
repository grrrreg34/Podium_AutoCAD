using Autodesk.AutoCAD.DatabaseServices;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PodiumLogic.Constants;

namespace PodiumLogic.Utils
{
    internal class GeometryFilter
    {
        public static bool ExcludePrototypeElements(JObject element)
        {
            string type = element.Value<string>("type");
            string nature = element.Value<string>("nature");

            if (!element.ContainsKey("prototype"))
            {
                if (type == "podium" || type == "basement" || type == "storey" || type == "corridor")
                {
                    return false;
                }

                if (type == "buildingSection" || nature == "criteria")
                {
                    return true;
                }

                if (element.SelectToken("geometry.primary.style.value.opacity")?.Value<int>() == 0)
                {
                    return true;
                }

                string name = element.Value<string>("name")?.ToLower();
                if (!string.IsNullOrEmpty(name) && name.Contains("prototype"))
                {
                    return true;
                }

                return false;
            }

            if (element.ContainsKey("prototype"))
            {
                JToken prototypeToken = element["prototype"];

                if (prototypeToken.Type == JTokenType.Boolean && prototypeToken.Value<bool>())
                {
                    return true;
                }
                if (prototypeToken.Type == JTokenType.Object)
                {
                    return true;
                }
            }

            return false;
        }

        public static HashSet<string> GetExistingElementIds(Database db)
        {
            var existingIds = new HashSet<string>();

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord btr = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                foreach (ObjectId id in btr)
                {
                    Entity ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (ent is Solid3d solid)
                    {
                        ResultBuffer rb = solid.GetXDataForApplication(GlobalConstants.PODIUM_APP_NAME);

                        if (rb != null)
                        {
                            string elementId = ExtractElementIdFromXData(rb);
                            if (!string.IsNullOrEmpty(elementId))
                            {
                                existingIds.Add(elementId);
                            }
                        }
                    }
                }
            }
            return existingIds;
        }

        private static string ExtractElementIdFromXData(ResultBuffer rb)
        {
            foreach (TypedValue tv in rb.AsArray())
            {
                if (tv.TypeCode == (int)DxfCode.ExtendedDataAsciiString)
                {
                    string xdataString = tv.Value.ToString();
                    if (xdataString.StartsWith("elementId:"))
                    {
                        return xdataString.Replace("elementId: ", "").Trim();
                    }
                }
            }
            return null;
        }
    }
}
