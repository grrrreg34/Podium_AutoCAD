using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Podium_AutoCAD.Constants;

namespace Podium_AutoCAD.Filters
{
    public class AcadFilterHelpers
    {
        public static HashSet<string> GetExistingElementIds(Database db)
        {
            var existingIds = new HashSet<string>();

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord btr = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                foreach (ObjectId id in btr)
                {
                    Entity? ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (ent is Solid3d solid)
                    {
                        ResultBuffer rb = solid.GetXDataForApplication(GlobalConstants.PODIUM_APP_NAME);

                        if (rb != null)
                        {
                            string? elementId = ExtractElementIdFromXData(rb);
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

        public static string? ExtractElementIdFromXData(ResultBuffer rb)
        {
            foreach (TypedValue tv in rb.AsArray())
            {
                if (tv.TypeCode == (int)DxfCode.ExtendedDataAsciiString)
                {
                    string? xdataString = tv.Value as string;
                    if (!string.IsNullOrEmpty(xdataString) && xdataString.StartsWith("elementId:"))
                    {
                        return xdataString.Replace("elementId: ", "").Trim();
                    }
                }
            }
            return null;
        }
    }
}
