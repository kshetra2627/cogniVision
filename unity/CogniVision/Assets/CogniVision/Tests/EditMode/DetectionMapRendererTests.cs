using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CogniVision.Analysis.Dashboard;
using CogniVision.Session.UI;

namespace CogniVision.Tests.EditMode
{
    /// <summary>HUMAN_CHECKS redesign, 2026-12-21: "pixelated, no direction labels, no
    /// percentages, a black hole in the centre." Proves the redesigned
    /// DetectionMapRenderer.Draw actually renders a region-code label and a percentage label
    /// for every wedge, plus a fixation-cross icon in the center -- not just that it doesn't
    /// throw.</summary>
    public class DetectionMapRendererTests
    {
        private GameObject _gameObject;
        private ClinicianScrollScreen _screen;

        private static readonly (Color Higher, Color Mixed, Color Lower, Color None) BandColors =
            (new Color(0.2f, 0.82f, 0.48f), new Color(0.94f, 0.77f, 0.1f), new Color(0.94f, 0.33f, 0.29f), new Color(0.72f, 0.75f, 0.84f));

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("DetectionMapUnderTest");
            _screen = _gameObject.AddComponent<ClinicianScrollScreen>();
            _screen.Build(new Color(0.05f, 0.08f, 0.19f), Color.white, new Color(0.5f, 0.55f, 0.7f), new Color(0.15f, 0.39f, 0.92f));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_gameObject);
        }

        private static List<ResultsDashboardViewModel.DetectionMapWedge> SampleWedges() => new List<ResultsDashboardViewModel.DetectionMapWedge>
        {
            new ResultsDashboardViewModel.DetectionMapWedge { Region = "UL", Value = 0.5m, Band = "lower", Confirmed = false },
            new ResultsDashboardViewModel.DetectionMapWedge { Region = "U", Value = 1.0m, Band = "higher", Confirmed = false },
            new ResultsDashboardViewModel.DetectionMapWedge { Region = "UR", Value = 0.5m, Band = "lower", Confirmed = true },
            new ResultsDashboardViewModel.DetectionMapWedge { Region = "R", Value = null, Band = "none", Confirmed = false },
            new ResultsDashboardViewModel.DetectionMapWedge { Region = "BR", Value = 1.0m, Band = "higher", Confirmed = false },
            new ResultsDashboardViewModel.DetectionMapWedge { Region = "B", Value = 1.0m, Band = "higher", Confirmed = false },
            new ResultsDashboardViewModel.DetectionMapWedge { Region = "BL", Value = 0.5m, Band = "lower", Confirmed = false },
            new ResultsDashboardViewModel.DetectionMapWedge { Region = "L", Value = 1.0m, Band = "higher", Confirmed = false },
        };

        [Test]
        public void Draw_EveryRegion_HasAShortCodeLabelAndAPercentageLabel()
        {
            DetectionMapRenderer.Draw(_screen, SampleWedges(), BandColors, Color.white, Color.white, new Color(0.5f, 0.55f, 0.7f), 340f);

            var texts = _gameObject.GetComponentsInChildren<TextMeshProUGUI>().Select(t => t.text).ToList();
            foreach (string region in new[] { "UL", "U", "UR", "R", "BR", "B", "BL", "L" })
            {
                Assert.That(texts, Has.Member(region), $"expected a '{region}' label around the wheel");
            }
            Assert.That(texts, Has.Member("50%"));
            Assert.That(texts, Has.Member("100%"));
            Assert.That(texts.Count(t => t == "-"), Is.EqualTo(1), "the one no-data wedge (R) must show a single dash, not a doubled or missing percentage");
        }

        [Test]
        public void Draw_NullWedgesOrEmptyList_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => DetectionMapRenderer.Draw(_screen, null, BandColors, Color.white, Color.white, Color.white, 340f));
            Assert.DoesNotThrow(() => DetectionMapRenderer.Draw(_screen, new List<ResultsDashboardViewModel.DetectionMapWedge>(), BandColors, Color.white, Color.white, Color.white, 340f));
        }

        [Test]
        public void Draw_AddsAFixationCrossImageInTheCenter()
        {
            DetectionMapRenderer.Draw(_screen, SampleWedges(), BandColors, Color.white, Color.white, new Color(0.5f, 0.55f, 0.7f), 340f);

            var crossTransform = _gameObject.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "FixationCross");
            Assert.That(crossTransform, Is.Not.Null, "expected a fixation-cross icon in the donut hole, not an empty gap");
            Assert.That(crossTransform.GetComponent<Image>()?.sprite, Is.Not.Null);
        }
    }
}
