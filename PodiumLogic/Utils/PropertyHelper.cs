using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using PodiumLogic.Constants;
using PodiumLogic.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PodiumLogic.Utils
{
    public class PropertyHelper
    {
        public static void EnsureRegAppExists(Database db, Editor ed)
        {
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                RegAppTable rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);

                if (!rat.Has(GlobalConstants.PODIUM_APP_NAME))
                {
                    try
                    {
                        rat.UpgradeOpen();
                        RegAppTableRecord regApp = new RegAppTableRecord { Name = GlobalConstants.PODIUM_APP_NAME };
                        rat.Add(regApp);
                        tr.AddNewlyCreatedDBObject(regApp, true);
                        tr.Commit();
                    }
                    catch (System.Exception ex)
                    {
                        ed.WriteMessage($"\nError ensuring RegApp exists: {ex.Message}");
                        tr.Abort();
                    }
                }
            }
        }

        public static ObjectId CheckOrCreateLayer(Transaction tr, Database db, string layerName, Color color)
        {
            LayerTable lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);

            if (lt.Has(layerName))
            {
                return lt[layerName];
            }
            else
            {
                using (LayerTableRecord ltr = new LayerTableRecord())
                {
                    ltr.Name = layerName;
                    ltr.Color = color;
                    ltr.IsLocked = false;
                    ltr.IsOff = false;

                    lt.UpgradeOpen();
                    ObjectId layerId = lt.Add(ltr);
                    tr.AddNewlyCreatedDBObject(ltr, true);
                    lt.DowngradeOpen();

                    return layerId;
                }
            }
        }

        public static void RegisterAppName(Transaction tr, Database db, string appName)
        {
            RegAppTable rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);

            if (!rat.Has(appName))
            {
                rat.UpgradeOpen();
                using (RegAppTableRecord ratr = new RegAppTableRecord { Name = appName })
                {
                    rat.Add(ratr);
                    tr.AddNewlyCreatedDBObject(ratr, true);
                }
                rat.DowngradeOpen();
            }
        }

        public static ResultBuffer CreateXData(string appName, DetailedExtrusionData data)
        {
            string elementId = data.Id?.ToString() ?? "NoId";
            string name = data.Name?.ToString() ?? "NoName";

            ResultBuffer rb = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, appName),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, "elementId: " + elementId),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, "name: " + name)
            );

            return rb;
        }
    }
}
