using Microsoft.VisualStudio.TestTools.UnitTesting;
using PodiumLogic; // Required for PodiumProcessor and DetailedExtrusionData
using System.IO;
using System.Linq;

[TestClass]
public class PodiumProcessorTests
{
    [TestMethod]
    public void GetMappedExtrusionData_ShouldFindAndContainRequiredData()
    {
        // ARRANGE
        string testFilePath = Path.Combine(Directory.GetCurrentDirectory(), "test_data.json");

        if (!File.Exists(testFilePath))
        {
            Assert.Inconclusive("Skipping test: Mature test_data.json not found in the test execution directory.");
            return;
        }

        // ACT
        // The method performs all filtering and mapping
        IEnumerable<DetailedExtrusionData> mappedData = PodiumProcessor.GetMappedExtrusionData(testFilePath);
        int actualCount = mappedData.Count();

        // 1. ASSERT: Check that at least one valid element was found.
        Assert.IsTrue(
            actualCount > 0,
            $"Expected to find at least one valid extrusion2d element in test_data.json, but found 0 after filtering."
        );

        // 2. ASSERT: Check Data Integrity on the first found element
        if (actualCount > 0)
        {
            DetailedExtrusionData firstElement = mappedData.First();

            // A. Check for essential identifiers
            Assert.IsFalse(
                string.IsNullOrEmpty(firstElement.Id),
                "FAIL: The element ID is missing, indicating a core mapping failure."
            );
            Assert.IsFalse(
                string.IsNullOrEmpty(firstElement.Name),
                "FAIL: The element Name is missing or null."
            );

            // B. Check for required geometric properties (the reason we are running the command)
            Assert.IsTrue(
                firstElement.Depth > 0,
                "FAIL: The mapped element's Depth is zero or less, meaning it should have been filtered out."
            );

            // C. Check for required placement data (the result of GetPlacementData)
            Assert.IsTrue(
                firstElement.PlacementDataList.Any(),
                "FAIL: The element PlacementDataList is empty, meaning placement data was missing or GetPlacementData failed."
            );

            // D. Check for the profile data needed for AutoCAD geometry
            Assert.IsNotNull(
                firstElement.OuterLoop,
                "FAIL: The OuterLoop JToken (profile coordinates) is null, essential for creating the 2D boundary."
            );

            // If all the above pass, the test concludes that the required extrusion2d elements 
            // were found and contain the necessary geometric data.
        }
    }
}