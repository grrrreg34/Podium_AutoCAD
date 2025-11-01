using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
public class XDataPayload
{
    public ObjectId PolylineId { get; set; }
    public string ElementId { get; set; }
    public Point3d FinalCentroidWCS { get; set; }
    public Point3d CanonicalP0 { get; set; }
    public Point3d P0Orig { get; set; }
    public Vector3d CenterOffsetVector { get; set; }
}