using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Core.Random;

namespace CogniVision.Tests.EditMode
{
    /// <summary>
    /// Cross-language parity: Scripts/Core/Random/Pcg32.cs must reproduce the exact same
    /// output as analysis/cv_analysis/pcg32.py for the same (seed, stream). Vectors in
    /// testdata/pcg32_vectors.json, generated from the Python side (see
    /// analysis/tests/test_pcg32.py, which reproduces the same file on its own run).
    /// </summary>
    public class Pcg32ParityTests
    {
        [Test]
        public void MatchesPythonGeneratedVectors()
        {
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "testdata", "pcg32_vectors.json"));
            var json = JsonValue.Parse(File.ReadAllText(path));

            foreach (var v in json.AsObject()["vectors"].AsArray())
            {
                var obj = v.AsObject();
                uint seed = (uint)obj["seed"].AsNumber();
                uint stream = (uint)obj["stream"].AsNumber();
                var expected = obj["first_10_uint"].AsArray().Select(x => (uint)x.AsNumber()).ToArray();

                var rng = new Pcg32(seed, stream);
                var actual = Enumerable.Range(0, 10).Select(_ => rng.NextUInt()).ToArray();

                Assert.That(actual, Is.EqualTo(expected), $"seed={seed}, stream={stream}");
            }
        }
    }
}
