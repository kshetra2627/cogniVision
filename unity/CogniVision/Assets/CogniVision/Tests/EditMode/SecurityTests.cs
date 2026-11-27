using System.Text;
using NUnit.Framework;
using CogniVision.Security;
using CogniVision.Core.Json;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 23.3 security acceptance tests (the subset Step 5's scope
    /// covers: keys, login, lockout, authorization, recovery key, idle lock).</summary>
    public class SecurityTests
    {
        private const long Day = 86_400_000L;

        [Test]
        public void Dpapi_RoundTrips_RealWindowsApiCall()
        {
            var plaintext = Encoding.UTF8.GetBytes("CogniVision keystore test payload");
            var protectedBytes = DpapiProtector.Protect(plaintext);
            Assert.That(protectedBytes, Is.Not.EqualTo(plaintext));

            var roundTripped = DpapiProtector.Unprotect(protectedBytes);
            Assert.That(roundTripped, Is.EqualTo(plaintext));
        }

        [Test]
        public void FirstRunSetup_ThenLogin_Succeeds()
        {
            var (keystore, mk, recovery) = KeystoreService.CreateFirstRun("admin", "correct horse battery", 1000);
            Assert.That(mk.Length, Is.EqualTo(SecurityConstants.MasterKeyBytes));
            Assert.That(recovery, Is.Not.Null.And.Not.Empty);

            var result = KeystoreService.TryLogin(keystore, "admin", "correct horse battery", 2000);
            Assert.That(result.Success, Is.True);
            Assert.That(result.Role, Is.EqualTo(Role.Admin));
            Assert.That(result.Mk, Is.EqualTo(mk));
        }

        [Test]
        public void WrongPassword_FailsWithGenericMessage()
        {
            var (keystore, _, _) = KeystoreService.CreateFirstRun("admin", "correct horse battery", 1000);
            var result = KeystoreService.TryLogin(keystore, "admin", "wrong password here", 2000);
            Assert.That(result.Success, Is.False);
            Assert.That(result.GenericErrorMessage, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void UnknownUsername_SameGenericMessageAsWrongPassword()
        {
            var (keystore, _, _) = KeystoreService.CreateFirstRun("admin", "correct horse battery", 1000);
            var wrongPwResult = KeystoreService.TryLogin(keystore, "admin", "wrong password here", 2000);
            var unknownResult = KeystoreService.TryLogin(keystore, "nosuchuser", "whatever password", 2000);

            Assert.That(unknownResult.Success, Is.False);
            Assert.That(unknownResult.GenericErrorMessage, Is.EqualTo(wrongPwResult.GenericErrorMessage));
        }

        [Test]
        public void FiveFailedLogins_LocksAccount_ThenSixthAttemptFailsEvenWithCorrectPassword()
        {
            var (keystore, _, _) = KeystoreService.CreateFirstRun("admin", "correct horse battery", 1000);

            for (int i = 0; i < SecurityConstants.MaxFailedAttempts; i++)
            {
                KeystoreService.TryLogin(keystore, "admin", "wrong", 1000 + i);
            }

            var account = keystore.FindAccount("admin");
            Assert.That(account.LockedUntilUtcMs, Is.Not.Null);

            // Even the correct password fails while locked.
            var result = KeystoreService.TryLogin(keystore, "admin", "correct horse battery", 1000 + SecurityConstants.MaxFailedAttempts);
            Assert.That(result.Success, Is.False);
        }

        /// <summary>DECISIONS.md 2026-11-27 (queued-fix 4): a login against an already
        /// locked-out known account used to return immediately, answering faster than the
        /// unknown-username path (which burns a dummy PBKDF2 derivation) -- a timing
        /// side-channel that could reveal a username is registered even though it is locked.
        /// Asserts the locked-known-account path now takes real PBKDF2-derivation time
        /// (hundreds of ms, per the measured ~800ms Editor CNG timing, Step 8), not a
        /// near-instant return.</summary>
        [Test]
        public void LockedKnownAccount_BurnsDummyPbkdf2Work_NotNearInstant()
        {
            var (keystore, _, _) = KeystoreService.CreateFirstRun("admin", "correct horse battery", 1000);
            for (int i = 0; i < SecurityConstants.MaxFailedAttempts; i++)
            {
                KeystoreService.TryLogin(keystore, "admin", "wrong", 1000 + i);
            }
            Assert.That(keystore.FindAccount("admin").LockedUntilUtcMs, Is.Not.Null, "account must actually be locked for this test to be meaningful");

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var result = KeystoreService.TryLogin(keystore, "admin", "whatever password", 1000 + SecurityConstants.MaxFailedAttempts);
            sw.Stop();

            Assert.That(result.Success, Is.False);
            Assert.That(sw.ElapsedMilliseconds, Is.GreaterThan(100),
                "a locked-known-account login must burn real PBKDF2 work (hundreds of ms), " +
                "not return in a few ms the way a pre-fix near-instant lockout check did -- " +
                "a fast return here would again let an attacker distinguish a locked known " +
                "username from an unknown one by timing alone");
        }

        [Test]
        public void LockoutDuration_DoublesOnSecondLockout()
        {
            Assert.That(KeystoreService.ComputeLockoutDurationSeconds(1), Is.EqualTo(300));
            Assert.That(KeystoreService.ComputeLockoutDurationSeconds(2), Is.EqualTo(600));
            Assert.That(KeystoreService.ComputeLockoutDurationSeconds(3), Is.EqualTo(1200));
        }

        [Test]
        public void LockoutDuration_CapsAtOneHour()
        {
            Assert.That(KeystoreService.ComputeLockoutDurationSeconds(10), Is.EqualTo(SecurityConstants.LockoutMaxSeconds));
        }

        [Test]
        public void ClockRollback_DoesNotEndLockoutEarly()
        {
            var account = new AccountEntry { LockedUntilUtcMs = 10_000 };
            // "now" rolled back to before last_seen -- lockout expiry uses max(now, last_seen).
            bool locked = KeystoreService.IsLockedOut(account, nowUtcMs: 5_000, lastSeenUtcMs: 9_000);
            Assert.That(locked, Is.True); // max(5000, 9000)=9000 < 10000 -> still locked
        }

        [Test]
        public void RecoveryKey_GeneratedThenUsed_UnlocksSameMk()
        {
            var (keystore, mk, recoveryPlaintext) = KeystoreService.CreateFirstRun("admin", "correct horse battery", 1000);
            var recoveredMk = KeystoreService.UseRecoveryKey(keystore, recoveryPlaintext);
            Assert.That(recoveredMk, Is.EqualTo(mk));
        }

        [Test]
        public void RecoveryKey_CaseAndFormattingInsensitive()
        {
            var (keystore, mk, recoveryPlaintext) = KeystoreService.CreateFirstRun("admin", "correct horse battery", 1000);
            string messyInput = recoveryPlaintext.ToLowerInvariant().Replace("-", " ");
            var recoveredMk = KeystoreService.UseRecoveryKey(keystore, messyInput);
            Assert.That(recoveredMk, Is.EqualTo(mk));
        }

        [TestCase(29)]
        [TestCase(31)]
        public void RecoveryKey_WrongLength_Rejected(int length)
        {
            string bad = new string('A', length);
            Assert.Throws<RecoveryKey.InvalidRecoveryKeyException>(() => RecoveryKey.Normalize(bad));
        }

        [Test]
        public void Authorization_ClinicianCannotPlaintextExport_AdminCan()
        {
            Assert.That(Authorization.IsAllowed(Role.Clinician, SecureAction.PlaintextExport), Is.False);
            Assert.That(Authorization.IsAllowed(Role.Admin, SecureAction.PlaintextExport), Is.True);
        }

        [Test]
        public void Authorization_BothRolesCanViewResults()
        {
            Assert.That(Authorization.IsAllowed(Role.Clinician, SecureAction.ViewResultsQualityReport), Is.True);
            Assert.That(Authorization.IsAllowed(Role.Admin, SecureAction.ViewResultsQualityReport), Is.True);
        }

        [Test]
        public void Authorization_CannotDisableTheLastActiveAdmin()
        {
            var accounts = new System.Collections.Generic.List<AccountEntry>
            {
                new AccountEntry { Username = "admin1", Role = Role.Admin, Disabled = false },
            };
            Assert.That(Authorization.CanDisableAccount(accounts, "admin1"), Is.False);

            accounts.Add(new AccountEntry { Username = "admin2", Role = Role.Admin, Disabled = false });
            Assert.That(Authorization.CanDisableAccount(accounts, "admin1"), Is.True); // another active admin exists
        }

        [Test]
        public void IdleLock_LocksAfterThreshold_ButNeverDuringChildSession()
        {
            var tracker = new IdleLockTracker(idleLockMinutes: 5);
            tracker.RecordActivity(0);

            Assert.That(tracker.ShouldLock(4 * 60_000, childSessionRunning: false), Is.False);
            Assert.That(tracker.ShouldLock(5 * 60_000, childSessionRunning: false), Is.True);
            Assert.That(tracker.ShouldLock(10 * Day, childSessionRunning: true), Is.False); // never interrupts a running child session
        }

        [Test]
        public void KeystoreData_JsonRoundTrips()
        {
            var (keystore, _, _) = KeystoreService.CreateFirstRun("admin", "correct horse battery", 1000);
            var json = keystore.ToJson();
            var reparsed = KeystoreData.FromJson(JsonValue.Parse(json.Serialize()));

            Assert.That(reparsed.Accounts.Count, Is.EqualTo(1));
            Assert.That(reparsed.Accounts[0].Username, Is.EqualTo("admin"));
            Assert.That(reparsed.Accounts[0].Role, Is.EqualTo(Role.Admin));
            Assert.That(reparsed.Recovery.WrappedMkHex, Is.EqualTo(keystore.Recovery.WrappedMkHex));
        }
    }
}
