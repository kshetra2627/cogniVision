using System.Linq;
using NUnit.Framework;
using UnityEngine;
using CogniVision.Scene;

namespace CogniVision.Tests.EditMode
{
    /// <summary>HUMAN_CHECKS 2026-12-21/22: "richer space scene with coloured planets, nebula
    /// and glow (currently... planets grey dots)." SPEC 2.5/22's `scenery_complexity: "low"`
    /// governs how many background objects a galaxy gets and how often, never their color --
    /// this proves the two distant planets actually have real color saturation, not a
    /// near-neutral grey, while object count stays exactly as sparse as before.</summary>
    public class BackgroundDressingTests
    {
        private GameObject _gameObject;
        private BackgroundDressing _dressing;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("BackgroundDressingUnderTest");
            _dressing = _gameObject.AddComponent<BackgroundDressing>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_gameObject);
        }

        private static float Saturation(Color c)
        {
            Color.RGBToHSV(c, out _, out float s, out _);
            return s;
        }

        [Test]
        public void Build_BothPlanets_HaveRealColorSaturation_NotNearGrey()
        {
            _dressing.Build(assessmentFieldOuterEdgeDeg: 8.0, windowRightDeg: 18.5, windowUpDeg: 10.5, renderDistanceM: 10.0, accentColor: new Color(0.15f, 0.39f, 0.92f));

            var planetRenderers = _gameObject.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.gameObject.name.StartsWith("DistantPlanet"))
                .ToList();
            Assert.That(planetRenderers.Count, Is.EqualTo(2), "expected exactly two distant planets -- object count must stay as sparse as before (SPEC 2.5 scenery_complexity governs count, not color)");

            foreach (var renderer in planetRenderers)
            {
                float saturation = Saturation(renderer.sharedMaterial.GetColor("_Color"));
                Assert.That(saturation, Is.GreaterThan(0.3f), $"{renderer.gameObject.name}'s color must have real saturation, not read as a grey dot");
            }
        }
    }
}
