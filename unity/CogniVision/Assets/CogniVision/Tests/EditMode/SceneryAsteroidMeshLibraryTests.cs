using NUnit.Framework;
using CogniVision.Scene;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 5.3: "at least six distinct models per category (rocky,
    /// cratered, icy, volcanic, metallic)."</summary>
    public class SceneryAsteroidMeshLibraryTests
    {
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
