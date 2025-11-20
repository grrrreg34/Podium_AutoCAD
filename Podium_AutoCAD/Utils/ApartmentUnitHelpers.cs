using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Internal.Calculator;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Podium_AutoCAD.Data;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using static Podium_AutoCAD.Json.ApartmentUnitJson;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using AcColor = Autodesk.AutoCAD.Colors.Color;

namespace Podium_AutoCAD.Utils
{
    public class ApartmentUnitHelpers
    {
        private const string LayerPrefix = "Podium_";
        
        public static void CreateUnitLayers()
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            Editor ed = doc.Editor;

            using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
            {
                string[] spaceTypes = new string[] {
                    "UNIT EDGE",
                    "Wall",
                    "Balcony",
                    "Living Room",
                    "Kitchen",
                    "Bathroom",
                    "Bedroom",
                    "Passage",
                    "Void Area",
                    "Study Room",
                };
                short[] colorIndices = new short[] { 4, 1, 2, 3, 5, 6, 7, 8, 9, 10 };

                if (spaceTypes.Length != colorIndices.Length)
                {
                    return;
                }

                for (int i = 0; i < spaceTypes.Length; i++)
                {
                    string layerName = LayerPrefix + spaceTypes[i];
                    short colorIndex = colorIndices[i];
                    AcColor layerColor = AcColor.FromColorIndex(ColorMethod.ByAci, colorIndex);
                    PropertyHelpers.CheckOrCreateLayer(tr, db, layerName, layerColor);
                }

                tr.Commit();
            }
        }

        public static List<UnitPolylineData> RunRoomProcessingCommand()
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument;
            Database db = doc.Database;
            Editor ed = doc.Editor;

            PromptStringOptions psoName = new PromptStringOptions("\nEnter a Name for the Apartment Unit file: ");
            psoName.AllowSpaces = true;
            PromptResult prName = ed.GetString(psoName);

            if (prName.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(prName.StringResult))
            {
                ed.WriteMessage("\nOperation cancelled or no name provided.");
                return new List<UnitPolylineData>();
            }

            string unitName = prName.StringResult.Trim();

            List<ObjectId> polyIds = FindRoomPolylines();
            if (polyIds.Count == 0) return new List<UnitPolylineData>();

            List<UnitPolylineData> allUnitCoordinates = new List<UnitPolylineData>();

            ed.WriteMessage($"\nFound {polyIds.Count} polylines for processing...");

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                int processedCount = 0;

                foreach (ObjectId polyId in polyIds)
                {
                    Polyline poly = tr.GetObject(polyId, OpenMode.ForRead) as Polyline;

                    if (poly != null && poly.Closed)
                    {
                        (List<Point2d> reorderedResult, List<Point2d> transformedResult) = GetSortedAndTransformedPolylineCoords(poly);

                        string fullLayerName = poly.Layer;
                        string name = fullLayerName.StartsWith(LayerPrefix)
                         ? fullLayerName.Substring(LayerPrefix.Length)
                         : fullLayerName;

                        string unitHash = GenerateCoordinateHash(transformedResult);
                        string unitGuid = Guid.NewGuid().ToString("D");
                        string nature = "spatial";

                        string type = "Room";
                        string typeName = "Room";

                        if (name == "UNIT EDGE")
                        {
                            type = "unit";
                            typeName = unitName;
                        }
                        else if (name == "Balcony" || name == "Void Area")
                        {
                            type = "Zone";
                            typeName = name;
                        }
                        else if (name == "Wall")
                        {
                            type = "wall";
                            typeName = "Intertenancy wall";
                        }

                        if (transformedResult != null)
                        {
                            UnitPolylineData unitData = new UnitPolylineData
                            {
                                Name = name,
                                UnitHash = unitHash,
                                UnitGuid = unitGuid,
                                Nature = nature,
                                Type = type,
                                TypeName = typeName,
                                PolylineHandle = poly.Handle.ToString(),
                                OriginalCoordinates = reorderedResult,
                                TransformedCoordinates = transformedResult
                            };

                            allUnitCoordinates.Add(unitData);
                            processedCount++;
                        }
                    }
                }

                tr.Commit();

                ed.WriteMessage($"\n--- Processing Complete: {processedCount} units successfully processed ---");

                if (allUnitCoordinates.Count > 0)
                {
                    ed.WriteMessage($"\nReady to serialize data for {allUnitCoordinates.Count} elements.");
                }
            }

            AssignUnitAreas(allUnitCoordinates);
            bool placementSuccess = CalculateUnitPlacements(allUnitCoordinates);
            const double fixedDepth = 2.8;
            ExportUnitDataToJson(allUnitCoordinates, unitName, fixedDepth);

            return allUnitCoordinates;
        }

        private static double CalculateAreaFromCoords(List<Point2d> coords)
        {
            if (coords == null || coords.Count < 3) return 0.0;

            double areaSum = 0.0;
            int n = coords.Count;

            for (int i = 0; i < n; i++)
            {
                Point2d p1 = coords[i];
                Point2d p2 = (i == n - 1) ? coords[0] : coords[i + 1];

                areaSum += (p1.X * p2.Y - p2.X * p1.Y);
            }

            return Math.Abs(areaSum / 2.0);
        }

        public static void AssignUnitAreas(List<UnitPolylineData> unitDataList)
        {
            foreach (var unit in unitDataList)
            {
                double area = CalculateAreaFromCoords(unit.OriginalCoordinates);

                unit.Area = area;
            }
        }

        private static List<ObjectId> FindRoomPolylines()
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument;
            Editor ed = doc.Editor;

            string pattern = "*" + LayerPrefix + "*";
            TypedValue[] filterList = new TypedValue[]
            {
                new TypedValue((int)DxfCode.Start, "LWPOLYLINE"),
                new TypedValue((int)DxfCode.LayerName, pattern)
            };
            SelectionFilter selectionFilter = new SelectionFilter(filterList);

            PromptSelectionOptions pso = new PromptSelectionOptions
            {
                MessageForAdding = $"\nSelect all Polylines on layers matching '{LayerPrefix}': "
            };

            PromptSelectionResult psr = ed.GetSelection(pso, selectionFilter);

            if (psr.Status != PromptStatus.OK || psr.Value.Count == 0)
            {
                ed.WriteMessage($"\nNo valid Polylines selected on layers matching '{LayerPrefix}'.");
                return new List<ObjectId>();
            }

            return psr.Value.GetObjectIds().ToList();
        }

        private static Point2d SnapOrthogonal(Point2d p)
        {
            const double tol = 1e-9;

            double x = Math.Abs(p.X) < tol ? 0 : p.X;
            double y = Math.Abs(p.Y) < tol ? 0 : p.Y;

            return new Point2d(x, y);
        }

        private static (List<Point2d> reorderedResult, List<Point2d> transformedResult) GetSortedAndTransformedPolylineCoords(Polyline poly)
        {
            if (poly == null || poly.NumberOfVertices < 3 || !poly.Closed)
                return (null, null);

            //if (!IsOrthogonalPolyline(poly))
            //{
            //    AcApp.ShowAlertDialog("Polylines must have only 90° corners and needs to be aligned to global X and global Y.");
            //    return (null, null);
            //}

            List<Point2d> pts = new List<Point2d>();
            for (int i = 0; i < poly.NumberOfVertices; i++)
                pts.Add(poly.GetPoint2dAt(i));

            if (pts[0].IsEqualTo(pts[^1], new Tolerance(1e-9, 1e-9)))
                pts.RemoveAt(pts.Count - 1);

            int startIndex = 0;
            for (int i = 1; i < pts.Count; i++)
            {
                var p = pts[i];
                var s = pts[startIndex];

                if (p.X < s.X - 1e-9 ||
                    (Math.Abs(p.X - s.X) < 1e-9 && p.Y < s.Y))
                {
                    startIndex = i;
                }
            }

            List<Point2d> reordered = new List<Point2d>();
            reordered.AddRange(pts.Skip(startIndex));
            reordered.AddRange(pts.Take(startIndex));

            if (!IsAntiClockwise(reordered))
            {
                reordered.Reverse();

                int idx = reordered.FindIndex(p =>
                    p.IsEqualTo(pts[startIndex], new Tolerance(1e-9, 1e-9)));

                var reordered2 = new List<Point2d>();
                reordered2.AddRange(reordered.Skip(idx));
                reordered2.AddRange(reordered.Take(idx));
                reordered = reordered2;
            }
            if (!reordered[0].IsEqualTo(reordered.Last(), new Tolerance(1e-9, 1e-9)))
                reordered.Add(reordered[0]);

            List<Point2d> reorderedAndTransformed = reordered
                .Select(p => new Point2d(p.X, p.Y))
                .ToList();

            Vector2d offset = new Vector2d(-reorderedAndTransformed[0].X, -reorderedAndTransformed[0].Y);
            Matrix2d mat = Matrix2d.Displacement(offset);

            for (int i = 0; i < reorderedAndTransformed.Count; i++)
            {
                var p = reorderedAndTransformed[i].TransformBy(mat);

                p = SnapOrthogonal(p);

                reorderedAndTransformed[i] = p;
            }

            if (!reorderedAndTransformed[0].IsEqualTo(reorderedAndTransformed.Last(), new Tolerance(1e-9, 1e-9)))
                reorderedAndTransformed.Add(reorderedAndTransformed[0]);

            return (reordered, reorderedAndTransformed);
        }

        private static bool IsAxisAligned(Vector2d v)
        {
            return Math.Abs(v.X) < 1e-6 || Math.Abs(v.Y) < 1e-6;
        }

        private static bool IsOrthogonalPolyline(Polyline poly)
        {
            if (poly == null || !poly.Closed || poly.NumberOfVertices < 4)
                return false;

            int n = poly.NumberOfVertices;

            int count = poly.GetPoint2dAt(0).IsEqualTo(poly.GetPoint2dAt(n - 1),
                        new Tolerance(1e-9, 1e-9))
                        ? n - 1 : n;

            for (int i = 0; i < count; i++)
            {
                Point2d pPrev = poly.GetPoint2dAt((i - 1 + count) % count);
                Point2d p = poly.GetPoint2dAt(i);
                Point2d pNext = poly.GetPoint2dAt((i + 1) % count);

                Vector2d v1 = p - pPrev;
                Vector2d v2 = pNext - p;

                if (!IsAxisAligned(v1) || !IsAxisAligned(v2))
                    return false;

                const double tol = 1e-6;

                double dot = v1.DotProduct(v2);

                if (Math.Abs(dot) > tol)
                    return false;

                if (v1.Length < tol || v2.Length < tol)
                    return false;
            }

            return true;
        }

        private static bool IsAntiClockwise(List<Point2d> coords)
        {
            double sum = 0;
            for (int i = 0; i < coords.Count; i++)
            {
                var p1 = coords[i];
                var p2 = (i == coords.Count - 1) ? coords[0] : coords[i + 1];
                sum += (p2.X - p1.X) * (p2.Y + p1.Y);
            }
            return sum < 0;
        }

        private static string GenerateCoordinateHash(List<Point2d> coords)
        {
            if (coords == null || coords.Count == 0)
            {
                return "00000000";
            }

            string coordinateString = string.Join("|", coords.Select(p => $"{p.X:F6},{p.Y:F6}"));

            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(coordinateString));

                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < 4; i++)
                {
                    sb.Append(hashBytes[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }

        private static bool CalculateUnitPlacements(List<UnitPolylineData> unitDataList)
        {
            if (unitDataList == null || unitDataList.Count == 0)
            {
                return false;
            }

            var unitEdgeReference = unitDataList.FirstOrDefault(
                u => u.Name.Equals("UNIT EDGE", System.StringComparison.OrdinalIgnoreCase)
            );

            if (unitEdgeReference == null)
            {
                AcApp.ShowAlertDialog("UNIT EDGE is missing.");
                return false;
            }

            if (unitEdgeReference.OriginalCoordinates == null || unitEdgeReference.OriginalCoordinates.Count == 0)
            {
                return false;
            }

            Point2d pRef = unitEdgeReference.OriginalCoordinates[0];

            foreach (var unitData in unitDataList)
            {
                if (unitData.OriginalCoordinates == null || unitData.OriginalCoordinates.Count == 0)
                {
                    unitData.PlacementX = 0.0;
                    unitData.PlacementY = 0.0;
                    continue;
                }

                Point2d pUnit = unitData.OriginalCoordinates[0];
                Vector2d placementVector = pRef.GetVectorTo(pUnit);
                unitData.PlacementX = placementVector.X;
                unitData.PlacementY = placementVector.Y;
            }

            return true;
        }

        private static readonly Dictionary<string, (string ValueA, string ValueB)> NameToMultiValueMap =
            new Dictionary<string, (string ValueA, string ValueB)>
        {
            { "Balcony", ("SL_45_10_06", "H") },
            { "Living Room", ("SL_45_10_49", "F") },
            { "Kitchen", ("SL_45_10_23", "F") },
            { "Bathroom", ("SL_25_80_08", "F") },
            { "Bedroom", ("SL_45_10_09", "F") },
            { "Passage", ("SL_90_10_36", "F") },
            { "Void Area", ("SL_90_60_64", "-") },
            { "Study Room", ("SL_45_10_08", "-") },
        };

        private static (string ValueA, string ValueB) GetValuesByName(string roomName)
        {
            if (NameToMultiValueMap.TryGetValue(roomName.Trim(), out (string ValueA, string ValueB) result))
            {
                return result;
            }

            return ("Unknown A", "Unknown B");
        }

        private static class GlobalAxes
        {
            public static readonly ThreeDCoordinate XAxisVector = new ThreeDCoordinate { x = 1, y = 0, z = 0 };
            public static readonly ThreeDCoordinate YAxisVector = new ThreeDCoordinate { x = 0, y = 1, z = 0 };
            public static readonly ThreeDCoordinate ZAxisVector = new ThreeDCoordinate { x = 0, y = 0, z = 1 };
        }

        private static DynamicFacetsUnit CalculateUnitMetrics(List<UnitPolylineData> allUnitData)
        {
            var metrics = new DynamicFacetsUnit
            {
                type = "",
                mirror = false,
                location = null,
                uniClassCode = "SL_45_10_UNIT",
                metricRefCode = "SL_45_10_UNIT",

                bedroomArea = 0.0,
                bathroomArea = 0.0,
                livingroomArea = 0.0,
                bedroomCount = 0,
                bathroomCount = 0,
                livingroomCount = 0,
            };

            var rooms = allUnitData.Where(u => u.Type.Equals("Room", StringComparison.OrdinalIgnoreCase));

            foreach (var room in rooms)
            {
                string roomName = room.Name.Trim();

                if (roomName.Equals("Bedroom", StringComparison.OrdinalIgnoreCase))
                {
                    metrics.bedroomCount++;
                    metrics.bedroomArea += room.Area;
                }
                else if (roomName.Equals("Bathroom", StringComparison.OrdinalIgnoreCase))
                {
                    metrics.bathroomCount++;
                    metrics.bathroomArea += room.Area;
                }
                else if (roomName.Equals("Living Room", StringComparison.OrdinalIgnoreCase))
                {
                    metrics.livingroomCount++;
                    metrics.livingroomArea += room.Area;
                }
            }

            metrics.type = $"{metrics.bedroomCount}R";

            return metrics;
        }

        private static void ExportUnitDataToJson(List<UnitPolylineData> unitDataList, string unitName, double unitDepth)
        {
            var doc = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            Editor ed = doc.Editor;

            if (unitDataList == null || unitDataList.Count == 0)
            {
                ed.WriteMessage("\nError: The list of unit data is empty. Nothing to export.");
                return;
            }

            var parentElement = unitDataList.FirstOrDefault(u => 
                    u.Type.Equals("unit", StringComparison.OrdinalIgnoreCase)
                );
            string parentId = null;
            if (parentElement != null)
            {
                parentId = parentElement.UnitGuid;
            }
            else
            {
                ed.WriteMessage("\nError: Unit Edge polyline is missing.");
                return;
            }

            DynamicFacetsUnit unitMetrics = CalculateUnitMetrics(unitDataList);

            List<JsonElementBase> jsonElements = new List<JsonElementBase>();
            List<JsonRelationship> jsonRelationships = new List<JsonRelationship>();

            foreach (var unit in unitDataList)
            {
                List<Coordinate> outerLoopCoords = unit.TransformedCoordinates
                        .Select(p => new Coordinate { x = p.X, y = p.Y })
                        .ToList();

                double opacity = 0.5;
                if (unit.Type == "unit")
                {
                    opacity = 0.0;
                }
                else if (unit.Type == "wall")
                {
                    opacity = 1.0;
                }

                var primaryGeometry = new PrimaryGeometry
                {
                    type = "extrusion2d",
                    unit = "METER",
                    style = new Style
                    {
                        type = "basic",
                        value = new StyleValue
                        {
                            color = new List<double> { 0.611764705882353, 0.6392156862745098, 0.6862745098039216 },
                            opacity = opacity
                        }
                    },
                    value = new Value
                    {
                        depth = 2.8,
                        profile = new Profile
                        {
                            outerLoop = outerLoopCoords,
                            innerLoops = new List<object>()
                        }
                    }
                };

                var geometryDict = new Dictionary<string, PrimaryGeometry> { { "primary", primaryGeometry } };

                if (unit.Type == "Room" || unit.Type == "Zone" || unit.Type == "wall")
                {
                    (string valueA, string valueB) = GetValuesByName(unit.Name);

                    JsonElementRoom roomElement = new JsonElementRoom
                    {
                        id = unit.UnitGuid,
                        hash = unit.UnitHash,
                        name = unit.Name,    
                        type = unit.Type,
                        nature = unit.Nature,
                        geometry = geometryDict,

                        dynamicFacets = new DynamicFacetsRoom
                        {
                            name = unit.Name,
                            uniclassCode = valueA,
                            componentType = valueB,
                            metricRefCode = valueA
                        }
                    };
                    jsonElements.Add(roomElement);

                    JsonRelationship relationshipElement = new JsonRelationship
                    {
                        id = Guid.NewGuid().ToString("D"),
                        type = "isDecomposedBy",
                        nature = "relationship",
                        sourceId = parentId,
                        targetId = unit.UnitGuid,

                        dynamicFacets = new DynamicFacetsRelationship
                        {
                            placement = new Placement
                            {
                                value = new PlacementValue
                                {
                                    xAxis = GlobalAxes.XAxisVector,
                                    yAxis = GlobalAxes.YAxisVector,
                                    zAxis = GlobalAxes.ZAxisVector,

                                    origin = new ThreeDCoordinate
                                    {
                                        x = unit.PlacementX,
                                        y = unit.PlacementY,
                                        z = 0
                                    }
                                }
                            }
                        }
                    };
                    jsonRelationships.Add(relationshipElement);
                }
                else if (unit.Type == "unit")
                {
                    var dimensions = new unitDimensions
                    {
                        width = new widthValue
                        {
                            unit = "METER",
                            value = Math.Round(unit.TransformedCoordinates.Max(p => p.X), 4)
                        },
                        height = new heightValue
                        {
                            unit = "METER",
                            value = 2.8
                        },
                        length = new lengthValue
                        {
                            unit = "METER",
                            value = Math.Round(unit.TransformedCoordinates.Max(p => p.Y), 4)
                        }
                    };

                    DynamicFacetsUnit finalFacets = new DynamicFacetsUnit
                    {
                        type = unitMetrics.type,
                        mirror = unitMetrics.mirror,
                        location = unitMetrics.location,
                        bedroomArea = unitMetrics.bedroomArea,
                        bathroomArea = unitMetrics.bathroomArea,
                        livingroomArea = unitMetrics.livingroomArea,
                        bedroomCount = unitMetrics.bedroomCount,
                        bathroomCount = unitMetrics.bathroomCount,
                        livingroomCount = unitMetrics.livingroomCount,
                        uniClassCode = unitMetrics.uniClassCode,
                        metricRefCode = unitMetrics.metricRefCode,
                        unitDimensions = dimensions
                    };

                    JsonElementUnit unitElement = new JsonElementUnit
                    {
                        id = unit.UnitGuid,
                        hash = unit.UnitHash,
                        name = unitName,
                        type = unit.Type,
                        nature = unit.Nature,
                        geometry = geometryDict,

                        template = new TemplateUnit
                        {
                            id = "",
                            name = unitName,
                            templateVersion = "1.0.0"
                        },

                        // new
                        dynamicFacets = finalFacets
                    };
                    jsonElements.Add(unitElement);
                }
            }

            var rootContainer = new ElementContainer
            {
                errors = new List<object>(),
                elements = jsonElements,
                relationships = jsonRelationships
            };

            try
            {
                string jsonContent = JsonConvert.SerializeObject(rootContainer, Formatting.Indented);

                string downloadsPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                downloadsPath = Path.Combine(downloadsPath, "Downloads");

                if (!Directory.Exists(downloadsPath))
                {
                    ed.WriteMessage($"\nError: Downloads folder not found at {downloadsPath}.");
                    return;
                }

                string fileName = $"{unitName}.json";
                string fullPath = Path.Combine(downloadsPath, fileName);

                File.WriteAllText(fullPath, jsonContent);

                ed.WriteMessage($"\nSUCCESS: Data exported to JSON. File saved to: {fullPath}");
            }
            catch (Exception ex)
            {
                ed.WriteMessage($"\nEXPORT FAILED: An error occurred: {ex.Message}");
            }
        }
    }
}
