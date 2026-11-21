using System.Collections.Generic;
using NUnit.Framework;
using CogniVision.Core.Random;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 22 Step 3 exit criteria: determinism and stream-independence.</summary>
    public class Pcg32Tests
    {
        [Test]
        public void SameSeedAndStream_ProducesIdenticalSequence()
        {
            var a = new Pcg32(42, 1);
            var b = new Pcg32(42, 1);

            for (int i = 0; i < 100; i++)
            {
                Assert.That(a.NextUInt(), Is.EqualTo(b.NextUInt()));
            }
        }

        [Test]
        public void DifferentStreams_SameSeed_ProduceDifferentSequences()
        {
            var stream1 = new Pcg32(42, 1);
            var stream2 = new Pcg32(42, 2);

            var seq1 = new List<uint>();
            var seq2 = new List<uint>();
            for (int i = 0; i < 20; i++)
            {
                seq1.Add(stream1.NextUInt());
                seq2.Add(stream2.NextUInt());
            }

            Assert.That(seq1, Is.Not.EqualTo(seq2));
        }

        [Test]
        public void ReadingFromOneStream_NeverAffectsAnother()
        {
            // Draw heavily from stream 2, then verify stream 1 (seeded identically to a
            // fresh independent instance) still matches -- streams never share state.
            var stream1A = new Pcg32(7, 1);
            var stream2 = new Pcg32(7, 2);
            for (int i = 0; i < 1000; i++) stream2.NextUInt();

            var stream1B = new Pcg32(7, 1);

            for (int i = 0; i < 50; i++)
            {
                Assert.That(stream1A.NextUInt(), Is.EqualTo(stream1B.NextUInt()));
            }
        }

        [Test]
        public void UniformInt_StaysWithinRangeAndCoversBothEnds()
        {
            var rng = new Pcg32(1, 1);
            bool sawMin = false, sawMax = false;
            for (int i = 0; i < 2000; i++)
            {
                int v = rng.UniformInt(5, 10);
                Assert.That(v, Is.InRange(5, 10));
                if (v == 5) sawMin = true;
                if (v == 10) sawMax = true;
            }
            Assert.That(sawMin, Is.True);
            Assert.That(sawMax, Is.True);
        }

        [Test]
        public void Shuffle_IsDeterministicForSameSeed()
        {
            var listA = new List<int> { 1, 2, 3, 4, 5, 6, 7, 8 };
            var listB = new List<int> { 1, 2, 3, 4, 5, 6, 7, 8 };

            new Pcg32(99, 1).Shuffle(listA);
            new Pcg32(99, 1).Shuffle(listB);

            Assert.That(listA, Is.EqualTo(listB));
        }
    }
}
