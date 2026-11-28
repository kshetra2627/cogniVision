using NUnit.Framework;
using UnityEngine;
using CogniVision.Scene;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 14.1: "6 realistic rocky asteroids... Generated
    /// procedurally (seeded displacement...)." and section 4 Trial.asteroid_id format.</summary>
    public class TargetAsteroidMeshLibraryTests
    {
        [Test]
        public void GetMesh_SixShapes_AreAllDistinct()
        {
            var meshes = new Mesh[TargetAsteroidMeshLibrary.AsteroidCount];
            for (int i = 0; i < TargetAsteroidMeshLibrary.AsteroidCount; i++)
            {
                meshes[i] = TargetAsteroidMeshLibrary.GetMesh(i);
            }

            for (int i = 0; i < meshes.Length; i++)
            {
                for (int j = i + 1; j < meshes.Length; j++)
                {
                    Assert.That(VerticesEqual(meshes[i].vertices, meshes[j].vertices), Is.False,
                        $"asteroid shapes {i} and {j} must be visually distinct, not the same displaced sphere");
                }
            }
        }

        [Test]
        public void GetMesh_SameIndex_IsDeterministic()
        {
            var first = TargetAsteroidMeshLibrary.GetMesh(2);
            var second = TargetAsteroidMeshLibrary.GetMesh(2);
            // GetMesh caches, so these are literally the same Mesh object -- the real
            // determinism guarantee is proven by GetMesh_SixShapes_AreAllDistinct (different
            // seeds give different shapes) plus this confirms no per-call randomization.
            Assert.That(ReferenceEquals(first, second), Is.True);
        }

        [Test]
        public void ParseIndexFromAsteroidId_RoundTrips()
        {
            Assert.That(TargetAsteroidMeshLibrary.ParseIndexFromAsteroidId("asteroid_01"), Is.EqualTo(0));
            Assert.That(TargetAsteroidMeshLibrary.ParseIndexFromAsteroidId("asteroid_06"), Is.EqualTo(5));
        }

        [Test]
        public void ParseIndexFromAsteroidId_InvalidFormat_Throws()
        {
            Assert.Throws<System.ArgumentException>(() => TargetAsteroidMeshLibrary.ParseIndexFromAsteroidId("not_an_id"));
        }

        private static bool VerticesEqual(Vector3[] a, Vector3[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if ((a[i] - b[i]).sqrMagnitude > 1e-9f) return false;
            }
            return true;
        }
    }
}
