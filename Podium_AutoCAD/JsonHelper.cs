using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Autodesk.AutoCAD.Geometry;
using System.Linq;
using Autodesk.AutoCAD.EditorInput;

namespace Podium_AutoCAD
{
    public static class JsonHelper
    {
        public static bool UpdateElementPlacementInJson(
            ref JObject json,
            string elementId,
            Vector3d translationDelta,
            double rotationDeltaRad,
            double scaleFactor,
            Editor ed)
        {
            JArray relationships = json["relationships"] as JArray;
            if (relationships == null) return false;

            bool allUpdatedSuccessfully = true;

            // --- 1. FIND PLACEMENT OBJECTS ---

            // A. Placement Relationship 1: Direct isDecomposedBy
            // targetId = elementId AND type = "isDecomposedBy"
            JObject placementRel_1 = relationships
                .OfType<JObject>()
                .FirstOrDefault(r =>
                    (string)r["targetId"] == elementId &&
                    (string)r["type"] == "isDecomposedBy");

            if (placementRel_1 == null)
            {
                ed.WriteMessage($"\n    -> Placement Lookup Failed: 'isDecomposedBy' relationship not found for element ID {elementId}.");
                allUpdatedSuccessfully = false; // Mark failure but continue to check the second one
            }

            // B. Placement Relationship 2: Two-step "generates" lookup (Your original complex lookup)

            // Step B1: Find the generates relationship (Element -> Parent)
            JObject generatesRel = relationships
                .OfType<JObject>()
                .FirstOrDefault(r =>
                    (string)r["targetId"] == elementId &&
                    (string)r["type"] == "generates");

            JObject placementRel_2 = null;
            if (generatesRel != null)
            {
                // Step B2: Find the placement related to the Parent
                string parentSourceId = (string)generatesRel["sourceId"];
                placementRel_2 = relationships
                    .OfType<JObject>()
                    .FirstOrDefault(r => (string)r["targetId"] == parentSourceId);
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
                if (!ApplyPlacementDeltas(placementRel_1, translationDelta, rotationDeltaRad, scaleFactor, ed))
                {
                    ed.WriteMessage($"    -> ERROR: Failed to update Rel 1 placement facets.");
                    allUpdatedSuccessfully = false;
                }
            }

            // Update the second placement object (if found)
            if (placementRel_2 != null)
            {
                ed.WriteMessage($"\n    --- Applying updates to 'generates' placement (Rel 2) ---");
                if (!ApplyPlacementDeltas(placementRel_2, translationDelta, rotationDeltaRad, scaleFactor, ed))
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
            Vector3d translationDelta,
            double rotationDeltaRad,
            double scaleFactor,
            Editor ed)
        {
            bool success = true;

            // --- A. ORIGIN UPDATE ---
            JObject origin = relationshipObj.SelectToken("dynamicFacets.placement.value.origin") as JObject;
            if (origin != null && origin["x"] != null && origin["y"] != null)
            {
                double currentX = origin.Value<double>("x");
                double currentY = origin.Value<double>("y");

                double newX = currentX + translationDelta.X;
                double newY = currentY + translationDelta.Y;

                ed.WriteMessage($"    - Old X, Y (Origin): {currentX:F3}, {currentY:F3}");
                ed.WriteMessage($"    - New X, Y (Origin): {newX:F3}, {newY:F3}");

                origin["x"] = newX;
                origin["y"] = newY;
            }
            else
            {
                success = false;
            }

            // --- B. VECTOR UPDATES ---
            // Assuming ApplyVectorTransformation is defined as a helper in this class
            if (!ApplyVectorTransformation(relationshipObj, "xAxis", rotationDeltaRad, scaleFactor, ed))
            {
                success = false;
            }
            if (!ApplyVectorTransformation(relationshipObj, "yAxis", rotationDeltaRad, scaleFactor, ed))
            {
                success = false;
            }

            return success;
        }

        
        private static bool ApplyVectorTransformation(
            JObject relationshipObj,
            string vectorName,
            double rotationDeltaRad,
            double scaleFactor,
            Editor ed
        )
        {
            JObject vectorObj = relationshipObj.SelectToken($"dynamicFacets.placement.value.{vectorName}") as JObject;

            if (vectorObj != null && vectorObj["x"] != null && vectorObj["y"] != null)
            {
                double currentVx = vectorObj.Value<double>("x");
                double currentVy = vectorObj.Value<double>("y");

                // 1. Create AutoCAD Vector3d from the JSON's CURRENT values.
                // This is the vector relative to the parent element.
                Vector3d originalJsonVector = new Vector3d(currentVx, currentVy, 0.0);

                // --- Rotation Fix: Apply signed rotation ---
                // If your rotation is consistently backwards (e.g., positive rotation in CAD 
                // results in negative rotation in JSON), flip the sign here.
                // If the rotation is correct, use: rotationDeltaRad
                double angleToApply = -rotationDeltaRad;

                // 2. Apply Rotation (RotateBy)
                // We rotate about the Z-axis (0, 0, 1) since we are in 2D space.
                Vector3d rotatedVector = originalJsonVector.RotateBy(angleToApply, Vector3d.ZAxis);

                // 3. Apply Scaling (MultiplyBy)
                // This is a simple uniform scale based on the factor calculated from the polyline lengths.
                Vector3d newVector = rotatedVector.MultiplyBy(scaleFactor);

                // 4. Update JSON values
                vectorObj["x"] = newVector.X;
                vectorObj["y"] = newVector.Y;
                // z should remain 0

                // Logging for debugging vectors
                ed.WriteMessage($"\n    Vector Update ({vectorName}):");
                ed.WriteMessage($"    - Old V: X:{currentVx:F6}, Y:{currentVy:F6}");
                ed.WriteMessage($"    - New V: X:{newVector.X:F6}, Y:{newVector.Y:F6}");

                return true;
            }

            ed.WriteMessage($"\n    -> WARNING: Could not find or update JSON vector: {vectorName}");
            return false;
        }
    }
}
