using System.Linq;
using NUnit.Framework;

namespace CogniVision.Tests.EditMode
{
    public class AsmdefSeparationTests
    {
        private const string AdventureAssemblyName = "CogniVision.Adventure";

        [Test]
        public void Assessment_DoesNotReferenceAdventure()
        {
            AssertDoesNotReferenceAdventure(typeof(CogniVision.Assessment.AssemblyMarker));
        }

        [Test]
        public void Core_DoesNotReferenceAdventure()
        {
            AssertDoesNotReferenceAdventure(typeof(CogniVision.Core.AssemblyMarker));
        }

        [Test]
        public void Input_DoesNotReferenceAdventure()
        {
            AssertDoesNotReferenceAdventure(typeof(CogniVision.Input.AssemblyMarker));
        }

        [Test]
        public void Data_DoesNotReferenceAdventure()
        {
            AssertDoesNotReferenceAdventure(typeof(CogniVision.Data.AssemblyMarker));
        }

        private static void AssertDoesNotReferenceAdventure(System.Type typeFromAssembly)
        {
            var referencedNames = typeFromAssembly.Assembly
                .GetReferencedAssemblies()
                .Select(a => a.Name)
                .ToArray();

            Assert.That(
                referencedNames,
                Has.No.Member(AdventureAssemblyName),
                $"{typeFromAssembly.Assembly.GetName().Name} must never reference {AdventureAssemblyName} (SPEC.md 0.1.11).");
        }
    }
}
