using Autodesk.AutoCAD.Geometry;

namespace Podium_AutoCAD.Data
{
    public class UnitPolylineData
    {
        public string UnitHash { get; set; }
        public string UnitGuid { get; set; }
        public string PolylineHandle { get; set; }
        public string Name { get; set; }
        public string TypeName { get; set; }
        public string Type { get; set; }
        public string Nature { get; set; }
        public List<Point2d> OriginalCoordinates { get; set; }
        public List<Point2d> TransformedCoordinates { get; set; }
        public double PlacementX { get; set; }
        public double PlacementY { get; set; }
        public double Area { get; set; }
        public int VertexCount => OriginalCoordinates != null ? OriginalCoordinates.Count - 1 : 0;
    }
}
