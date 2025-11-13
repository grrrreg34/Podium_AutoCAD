using Autodesk.AutoCAD.Geometry;

namespace Podium_AutoCAD.Data
{
    public class PolyFaceData
    {
        public Point3dCollection Vertices { get; set; } = new Point3dCollection();
        public List<int[]> FaceIndices { get; set; } = new List<int[]>();
    }
}
