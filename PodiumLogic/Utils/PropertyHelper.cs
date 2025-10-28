using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using PodiumLogic.Constants;

namespace PodiumLogic.Utils
{
    public class PropertyHelper
    {
        public const string ORIG_CENTER_MARKER = "ORIG_CENTER";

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
        
    }
}
