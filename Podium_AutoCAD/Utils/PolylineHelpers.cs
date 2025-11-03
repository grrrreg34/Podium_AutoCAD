using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Podium_AutoCAD.Constants;

namespace Podium_AutoCAD.Utils
{
    public struct OriginalPlacementData
    {
        public string Id { get; set; }
        public Point3d Center { get; set; }
        public Point3d P0 { get; set; }
        public Point3d P1 { get; set; }
        public bool IsValid { get; set; }
    }

    public class PolylineHelpers
    {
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

        public static OriginalPlacementData GetOriginalPlacementData(Entity entity, Transaction tr)
        {
            OriginalPlacementData data = new OriginalPlacementData { IsValid = false };

            ResultBuffer rb = entity.GetXDataForApplication(GlobalConstants.PODIUM_APP_NAME);
            if (rb == null)
            {
                return data;
            }

            try
            {
                TypedValue[] values = rb.AsArray();
                int index = 0;

                // Skip the RegAppName (index 0)
                if (values.Length < 13 || (int)values[index++].TypeCode != (int)DxfCode.ExtendedDataRegAppName)
                {
                    return data;
                }

                // 1. Element ID (Tags: ID, [ID Value])
                if ((string)values[index++].Value != "ID") return data;
                data.Id = (string)values[index++].Value;

                // 2. Center Point (Tags: CENTER, X, Y, Z)
                if ((string)values[index++].Value != "CENTER") return data;
                data.Center = new Point3d(
                    (double)values[index++].Value, // X
                    (double)values[index++].Value, // Y
                    (double)values[index++].Value  // Z
                );

                // 3. P0 Point (Tags: P0_ORIG, X, Y, Z)
                if ((string)values[index++].Value != "P0_ORIG") return data;
                data.P0 = new Point3d(
                    (double)values[index++].Value, // X
                    (double)values[index++].Value, // Y
                    (double)values[index++].Value  // Z
                );

                // 4. P1 Point (Tags: P1_ORIG, X, Y, Z)
                if ((string)values[index++].Value != "P1_ORIG") return data;
                data.P1 = new Point3d(
                    (double)values[index++].Value, // X
                    (double)values[index++].Value, // Y
                    (double)values[index++].Value  // Z
                );

                data.IsValid = true;
            }
            finally
            {
                rb.Dispose();
            }

            return data;
        }
    }
}
