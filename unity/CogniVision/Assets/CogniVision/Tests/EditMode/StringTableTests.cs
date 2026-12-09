using NUnit.Framework;
using CogniVision.Core.Config;
using CogniVision.Core.Json;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 0.3: no hard-coded user-visible text.</summary>
    public class StringTableTests
    {
        private static JsonValue Fixture() => JsonValue.Parse(@"{
            ""strings_version"": ""1"", ""locale"": ""en"",
            ""strings"": { ""a.b"": ""Hello"", ""a.c"": ""You flew past {count} asteroids."" }
        }");

        [Test]
        public void Get_ReturnsExactStringForKey()
        {
            Assert.That(StringTable.Get(Fixture(), "a.b"), Is.EqualTo("Hello"));
        }

        [Test]
        public void Get_MissingKey_Throws()
        {
            Assert.Throws<System.ArgumentException>(() => StringTable.Get(Fixture(), "a.missing"));
        }

        [Test]
        public void Get_WithSubstitution_ReplacesPlaceholder()
        {
            string result = StringTable.Get(Fixture(), "a.c", ("count", "11"));
            Assert.That(result, Is.EqualTo("You flew past 11 asteroids."));
        }
    }
}
