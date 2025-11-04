using Newtonsoft.Json.Linq;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;

namespace Podium_AutoCAD.Json
{
    public static class JsonHelper
    {
        public static bool UpdateElementPlacementInJson(
            ref JObject json,
            string elementId,
            Matrix3d deltaTransform,
            Matrix3d rotationOnly,
            Editor ed)
        {
            JArray? relationships = json["relationships"] as JArray;
            if (relationships == null) return false;

            bool allUpdatedSuccessfully = true;

            // --- 1. FIND PLACEMENT OBJECTS ---

            // A. Placement Relationship 1: Direct isDecomposedBy
            // targetId = elementId AND type = "isDecomposedBy"
            JObject? placementRel_1 = relationships
                .OfType<JObject>()
                .FirstOrDefault(r =>
                    string.Equals(r["targetId"]?.ToString(), elementId, StringComparison.Ordinal) &&
                    string.Equals(r["type"]?.ToString(), "isDecomposedBy", StringComparison.Ordinal));

            if (placementRel_1 == null)
            {
                ed.WriteMessage($"\n    -> Placement Lookup Failed: 'isDecomposedBy' relationship not found for element ID {elementId}.");
                allUpdatedSuccessfully = false; // Mark failure but continue to check the second one
            }

            // B. Placement Relationship 2: Two-step "generates" lookup (Your original complex lookup)

            // Step B1: Find the generates relationship (Element -> Parent)
            JObject? generatesRel = relationships
                .OfType<JObject>()
                .FirstOrDefault(r =>
                    string.Equals((string?)r["targetId"], elementId, StringComparison.Ordinal) &&
                    string.Equals((string?)r["type"], "generates", StringComparison.Ordinal));

            JObject? placementRel_2 = null;
            if (generatesRel != null)
            {
                // Step B2: Find the placement related to the Parent
                string? parentSourceId = (string?)generatesRel["sourceId"];
                if (parentSourceId != null)
                {
                    placementRel_2 = relationships
                        .OfType<JObject>()
                        .FirstOrDefault(r => string.Equals((string?)r["targetId"], parentSourceId, StringComparison.Ordinal));
                }
            }

            if (placementRel_2 == null)
            {
                ed.WriteMessage($"\n    -> Placement Lookup Failed: The two-step 'generates' placement relationship was not found for element ID {elementId}.");
                allUpdatedSuccessfully = false; // Mark failure
            }

            // --- 2. APPLY UPDATES ---

            // Update the first placement object (if found)
            if (placementRel_1 != null)
            {
                ed.WriteMessage($"\n    --- Applying updates to 'isDecomposedBy' placement (Rel 1) ---");
                if (!ApplyPlacementDeltas(placementRel_1, deltaTransform, rotationOnly, ed))
                {
                    ed.WriteMessage($"    -> ERROR: Failed to update Rel 1 placement facets.");
                    allUpdatedSuccessfully = false;
                }
            }

            // Update the second placement object (if found)
            if (placementRel_2 != null)
            {
                ed.WriteMessage($"\n    --- Applying updates to 'generates' placement (Rel 2) ---");
                if (!ApplyPlacementDeltas(placementRel_2, deltaTransform, rotationOnly, ed))
                {
                    ed.WriteMessage($"    -> ERROR: Failed to update Rel 2 placement facets.");
                    allUpdatedSuccessfully = false;
                }
            }

            // Return true only if both were successfully found AND updated
            return allUpdatedSuccessfully;
        }

        // ----------------------------------------------------------------------------------
        // NEW PRIVATE METHOD: Consolidates the logic to update Origin, xAxis, and yAxis.
        // ----------------------------------------------------------------------------------

        private static bool ApplyPlacementDeltas(
            JObject relationshipObj,
            Matrix3d deltaTransform,
            Matrix3d rotationOnly,
            Editor ed
        )
        {
            bool success = true;

            JObject? origin = relationshipObj.SelectToken("dynamicFacets.placement.value.origin") as JObject;
            if (origin != null && origin["x"] != null && origin["y"] != null)
            {
                double oldJsonX = origin.Value<double>("x");
                double oldJsonY = origin.Value<double>("y");

                Point3d jsonOriginOld = new Point3d(oldJsonX, oldJsonY, 0);
                Point3d jsonOriginNew = jsonOriginOld.TransformBy(deltaTransform);

                origin["x"] = jsonOriginNew.X;
                origin["y"] = jsonOriginNew.Y;
            }
            else
            {
                success = false;
            }

            if (!ApplyVectorTransformation(relationshipObj, "xAxis", rotationOnly, ed))
            {
                success = false;
            }
            if (!ApplyVectorTransformation(relationshipObj, "yAxis", rotationOnly, ed))
            {
                success = false;
            }

            return success;
        }

        
        private static bool ApplyVectorTransformation(
            JObject? relationshipObj,
            string vectorName,
            Matrix3d rotationOnly,
            Editor ed
        )
        {
            if (relationshipObj == null)
            {
                ed.WriteMessage("\nERROR: relationshipObj is null. Cannot apply vector transformation.");
                return false;
            }
            JObject? vectorObj = relationshipObj.SelectToken($"dynamicFacets.placement.value.{vectorName}") as JObject;

            if (vectorObj != null && vectorObj["x"] != null && vectorObj["y"] != null)
            {
                double currentVx = vectorObj.Value<double>("x");
                double currentVy = vectorObj.Value<double>("y");

                Vector3d originalVector = new Vector3d(currentVx, currentVy, 0);
                Vector3d newVector = originalVector.TransformBy(rotationOnly);

                //Matrix3d rotationMatrix = Matrix3d.Rotation(rotationDeltaRad, Vector3d.ZAxis, Point3d.Origin);

                //Vector3d originalVector = new Vector3d(currentVx, currentVy, 0);
                //Vector3d rotatedVector = originalVector.TransformBy(rotationMatrix);

                // 4. Update JSON values
                vectorObj["x"] = newVector.X;
                vectorObj["y"] = newVector.Y;
                // z should remain 0

                // Logging for debugging vectors
                //ed.WriteMessage($"\n    Vector Update ({vectorName}):");
                //ed.WriteMessage($"    - Old V: X:{currentVx:F6}, Y:{currentVy:F6}");
                //ed.WriteMessage($"    - New V: X:{rotatedVector.X:F6}, Y:{rotatedVector.Y:F6}");

                return true;
            }

            ed.WriteMessage($"\n    -> WARNING: Could not find or update JSON vector: {vectorName}");
            return false;
        }
    }
}
