using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using CogniVision.Session.UI;

namespace CogniVision.Tests.EditMode
{
    /// <summary>BLOCKING BUG found 2026-12-22, caught before commit while continuing the UI
    /// redesign (Part B item 7): AddCard's new glow-rim child rendered as its own thin row
    /// ABOVE the card's real content instead of overlaying the whole card, because
    /// cardObject's own VerticalLayoutGroup treats every child as a stacked row unless told
    /// otherwise -- the rim's anchors (meant to stretch across the whole card) were silently
    /// overwritten every layout pass. Proves the fix (LayoutElement.ignoreLayout = true on
    /// the rim) directly, rather than asserting computed pixel sizes (which needs a real
    /// layout pass to be accurate, not just a bare GameObject hierarchy in an EditMode test).</summary>
    public class ClinicianScrollScreenCardTests
    {
        private GameObject _gameObject;
        private ClinicianScrollScreen _screen;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("ClinicianScrollScreenUnderTest");
            _screen = _gameObject.AddComponent<ClinicianScrollScreen>();
            _screen.Build(new Color(0.05f, 0.08f, 0.19f), Color.white, new Color(0.5f, 0.55f, 0.7f), new Color(0.15f, 0.39f, 0.92f));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_gameObject);
        }

        [Test]
        public void AddCard_RimChild_IsExcludedFromTheCardsOwnLayoutGroup()
        {
            var cardRt = _screen.AddCard(Color.gray);
            _screen.AddRowTo(cardRt, "some content", Color.white);

            var rim = cardRt.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "CardRim");
            Assert.That(rim, Is.Not.Null, "expected a CardRim child on every card");

            var rimLayoutElement = rim.GetComponent<LayoutElement>();
            Assert.That(rimLayoutElement, Is.Not.Null, "the rim must have its own LayoutElement to opt out of the card's VerticalLayoutGroup");
            Assert.That(rimLayoutElement.ignoreLayout, Is.True,
                "the rim must be excluded from the card's own layout group, or it renders as its own stacked row instead of overlaying the whole card");

            // The rim's own stretch anchors (set once, at construction) must survive
            // untouched -- this is what ignoreLayout actually guarantees.
            var rimRt = (RectTransform)rim;
            Assert.That(rimRt.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(rimRt.anchorMax, Is.EqualTo(Vector2.one));
        }
    }
}
