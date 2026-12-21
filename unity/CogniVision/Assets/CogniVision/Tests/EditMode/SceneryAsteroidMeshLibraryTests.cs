using NUnit.Framework;
using UnityEngine;
using CogniVision.Scene;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 5.3: "at least six distinct models per category (rocky,
    /// cratered, icy, volcanic, metallic)."</summary>
    public class SceneryAsteroidMeshLibraryTests
    {
        /// <summary>HUMAN_CHECKS bug fix, 2026-12-21 (DECISIONS.md): "23 of 49 stray
        /// presses were at scenery asteroids." Root cause: "rocky" scenery's own base color
        /// was within a few hundredths of TargetAsteroidPlaceholder.BaseColor's warm
        /// grey-brown -- an almost exact match, despite this library's own doc comment
        /// claiming distinctness that was never actually checked. SPEC 5.2: "scenery is
        /// cool/dark-toned for that galaxy" -- this asserts a real, measurable color
        /// distance from the target's fixed color for every category, not just a comment.</summary>
        [TestCaseSource(nameof(AllCategories))]
        public void EveryCategory_BaseColorIsClearlyDistinctFromTargetColor(string category)
        {
            Color targetColor = TargetAsteroidPlaceholder.BaseColor;
            Color sceneryColor = SceneryAsteroidMeshLibrary.GetCategoryColor(category);

            float distance = Mathf.Sqrt(
                Mathf.Pow(targetColor.r - sceneryColor.r, 2) +
                Mathf.Pow(targetColor.g - sceneryColor.g, 2) +
                Mathf.Pow(targetColor.b - sceneryColor.b, 2));

            Assert.That(distance, Is.GreaterThan(0.2f), // allow-literal: minimum RGB-distance margin for "clearly distinct", a test-only threshold, not a SPEC value
                $"{category}'s base color {sceneryColor} is too close to the target's own fixed color {targetColor} -- a patient could mistake it for a real target.");
        }

        [Test]
        public void HasExactlyTheFiveSpecCategories()
        {
            Assert.That(SceneryAsteroidMeshLibrary.Categories.Length, Is.EqualTo(5));
            foreach (string expected in new[] { "rocky", "cratered", "icy", "volcanic", "metallic" })
            {
                Assert.That(SceneryAsteroidMeshLibrary.IsKnownCategory(expected), Is.True, expected);
            }
        }

        [Test]
        public void UnknownCategory_IsNotKnown()
        {
            Assert.That(SceneryAsteroidMeshLibrary.IsKnownCategory("not_a_category"), Is.False);
        }

        [TestCaseSource(nameof(AllCategories))]
        public void EveryCategory_HasAtLeastSixDistinctDeterministicModels(string category)
        {
            var meshes = new UnityEngine.Mesh[SceneryAsteroidMeshLibrary.ModelsPerCategory];
            for (int i = 0; i < SceneryAsteroidMeshLibrary.ModelsPerCategory; i++)
            {
                meshes[i] = SceneryAsteroidMeshLibrary.GetMesh(category, i);
                Assert.That(meshes[i], Is.Not.Null);
            }

            // Determinism: calling again for the same (category, index) returns the exact
            // same cached Mesh instance, not a freshly regenerated one.
            for (int i = 0; i < SceneryAsteroidMeshLibrary.ModelsPerCategory; i++)
            {
                Assert.That(SceneryAsteroidMeshLibrary.GetMesh(category, i), Is.SameAs(meshes[i]));
            }

            // Distinct: no two of the six models in this category share a mesh instance.
            for (int i = 0; i < meshes.Length; i++)
            {
                for (int j = i + 1; j < meshes.Length; j++)
                {
                    Assert.That(meshes[i], Is.Not.SameAs(meshes[j]));
                }
            }
        }

        private static readonly string[] AllCategories = SceneryAsteroidMeshLibrary.Categories;
    }
}
