using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Podium_AutoCAD.Constants;
using Podium_AutoCAD.Data;

namespace Podium_AutoCAD.Utils
{
    using AcColor = Autodesk.AutoCAD.Colors.Color;
    public class PropertyHelpers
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

        public static ResultBuffer CreateXData(string appName, DetailedExtrusionData data)
        {
            string elementId = data.Id?.ToString() ?? "NoId";
            string type = data.Type?.ToString() ?? "NoType";
            string nature = data.Nature?.ToString() ?? "NoNature";
            string name = data.Name?.ToString() ?? "NoName";
            string productVariant = data.ProductVariant?.ToString() ?? "NoProductVariant";

            ResultBuffer rb = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, appName),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, "elementId: " + elementId),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, "type: " + type),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, "nature: " + nature),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, "name: " + name),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, "productVariant: " + productVariant)
            );

            return rb;
        }

        public static ObjectId CheckOrCreateLayer(Transaction tr, Database db, string layerName, AcColor color)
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
    }
}
