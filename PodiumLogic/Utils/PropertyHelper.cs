using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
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
        public static ResultBuffer CreateXData(
            string appName,
            DetailedExtrusionData data,
            Point3d centerPointWCS,
            Point3d p1WCS,
            Point3d p2WCS
        )
        {
            string elementId = data.Id?.ToString() ?? "NoId";
            string name = data.Name?.ToString() ?? "NoName";

            ResultBuffer rb = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, appName),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, "elementId: " + elementId),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, "name: " + name)
            );


            rb.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, "ORIG_CENTER"));

            rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, centerPointWCS.X));
            rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, centerPointWCS.Y));
            rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, centerPointWCS.Z));


            rb.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, "ORIG_P1_P2"));

            rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p1WCS.X));
            rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p1WCS.Y));
            rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p2WCS.X));
            rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p2WCS.Y));

            return rb;
        }

        public static (Point3d p1Local, Point3d p2Local) GetProfilePoints(Region profileRegion)
        {
            return (new Point3d(1.0, 0.0, 0.0), new Point3d(0.0, 1.0, 0.0));
        }

        public static Point3d GetCenterPointWCS(Entity entity)
        {
            Extents3d extents = entity.GeometricExtents;

            Point3d center = new Point3d(
                (extents.MinPoint.X + extents.MaxPoint.X) / 2.0,
                (extents.MinPoint.Y + extents.MaxPoint.Y) / 2.0,
                (extents.MinPoint.Z + extents.MaxPoint.Z) / 2.0
            );

            return center;
        }

        public static Point3d GetCentroidWCS(Polyline poly)
        {
            if (poly.NumberOfVertices == 0) return Point3d.Origin;

            double sumX = 0, sumY = 0, sumZ = 0;
            int count = poly.NumberOfVertices;

            for (int i = 0; i < count; i++)
            {
                Point3d p = poly.GetPoint3dAt(i);
                sumX += p.X;
                sumY += p.Y;
                sumZ += p.Z;
            }

            return new Point3d(sumX / count, sumY / count, sumZ / count);
        }

        public static void AttachOriginalPlacementData(
            Polyline poly,
            string elementId,
            Point3d centerPoint,
            Point3d p0Orig,
            Point3d p1Orig
        )
        {
            // 1. Start the ResultBuffer for the XData chain
            using (ResultBuffer rb = new ResultBuffer())
            {
                // RegApp entry
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataRegAppName, GlobalConstants.PODIUM_APP_NAME));

                // --- Element ID ---
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, "ID"));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, elementId));

                // --- Center Point (Translation Reference) ---
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, "CENTER"));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, centerPoint.X));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, centerPoint.Y));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, centerPoint.Z));

                // --- P0 Point (Rotation/Scale Reference Start) ---
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, "P0_ORIG"));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p0Orig.X));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p0Orig.Y));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p0Orig.Z));

                // --- P1 Point (Rotation/Scale Reference End) ---
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataAsciiString, "P1_ORIG"));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p1Orig.X));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p1Orig.Y));
                rb.Add(new TypedValue((int)DxfCode.ExtendedDataReal, p1Orig.Z));

                // 2. Attach the XData to the entity (Polyline must be open for write)
                poly.XData = rb;
            }
        }

        public static (string elementId, Point3d originalCenter) GetOriginalCenterData(Entity entity)
        {
            string elementId = null;
            Point3d origin = Point3d.Origin;

            ResultBuffer rb = entity.XData;
            if (rb == null) return (null, origin);

            var tvs = rb.AsArray().ToList();

            if (tvs.Count > 1 && tvs[1].TypeCode == (int)DxfCode.ExtendedDataAsciiString && tvs[1].Value.ToString().StartsWith("elementId:"))
            {
                elementId = tvs[1].Value.ToString().Replace("elementId:", "").Trim();
            }

            int markerIndex = -1;
            for (int i = 0; i < tvs.Count; i++)
            {
                if (tvs[i].TypeCode == (int)DxfCode.ExtendedDataAsciiString && tvs[i].Value.ToString() == ORIG_CENTER_MARKER)
                {
                    markerIndex = i;
                    break;
                }
            }

            if (markerIndex != -1 && tvs.Count >= markerIndex + 3)
            {
                int xCode = tvs[markerIndex + 1].TypeCode;
                int yCode = tvs[markerIndex + 2].TypeCode;
                int zCode = tvs[markerIndex + 3].TypeCode;

                if (xCode == (int)DxfCode.ExtendedDataReal &&
                    yCode == (int)DxfCode.ExtendedDataReal &&
                    zCode == (int)DxfCode.ExtendedDataReal)
                {
                    double x = (double)tvs[markerIndex + 1].Value;
                    double y = (double)tvs[markerIndex + 2].Value;
                    double z = (double)tvs[markerIndex + 3].Value;

                    return (elementId, new Point3d(x, y, z));
                }
            }

            return (elementId, origin);
        }

    }
}
