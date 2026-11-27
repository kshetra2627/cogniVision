using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 17.2/17.3: PBKDF2-HMAC-SHA256 at 600,000 iterations is used
    /// on every login and setup. One derivation via .NET's Rfc2898DeriveBytes measured 10-11
    /// seconds under Unity's Mono runtime (a managed HMAC loop, not hardware/native-backed
    /// here) -- unacceptable for an interactive login, and the direct cause of
    /// CryptoCvAe1Tests/SecurityTests occasionally exceeding NUnit's 180s default timeout
    /// under load. Fixed by deriving via Windows CNG (Pbkdf2Native.cs, bcrypt.dll) instead,
    /// same iteration count, byte-for-byte verified against the same OpenSSL-generated
    /// vectors CryptoCvAe1Tests already checks. This test is a permanent regression guard:
    /// a derivation must complete well under 2 seconds.</summary>
    public class Pbkdf2PerformanceTests
    {
        [Test]
        public void NativeDerivation_600kIterations_CompletesUnderTwoSeconds()
        {
            var passwordBytes = Encoding.UTF8.GetBytes("correct horse battery staple");
            var salt = new byte[16];
            RandomNumberGenerator.Fill(salt);

            var sw = Stopwatch.StartNew();
            var dk = CogniVision.Security.Pbkdf2Native.DeriveBytes(passwordBytes, salt, 600_000, 64);
            sw.Stop();

            TestContext.WriteLine($"Native (Windows CNG) PBKDF2 600000 iterations: {sw.ElapsedMilliseconds} ms");
            Assert.That(dk.Length, Is.EqualTo(64));
            Assert.That(sw.ElapsedMilliseconds, Is.LessThan(2000),
                "a login/setup PBKDF2 derivation must complete in well under 2 seconds");
        }
    }
}
