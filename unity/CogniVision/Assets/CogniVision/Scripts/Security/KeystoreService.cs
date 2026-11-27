using System;
using System.Security.Cryptography;
using CogniVision.Core.Constants;

namespace CogniVision.Security
{
    public sealed class LoginResult
    {
        public bool Success;
        public Role? Role;
        public byte[] Mk; // caller must zero this when done
        public string GenericErrorMessage; // set on failure; same text regardless of cause
    }

    /// <summary>
    /// SPEC.md section 17.3 (master key / keystore), 17.4 (first-run setup), 17.5 (lockout
    /// persistence). Operates purely on a KeystoreData instance passed in and returned
    /// (mutated in place) -- callers are responsible for reading/writing it to
    /// &lt;data_dir&gt;/keystore.dat via DpapiProtector (atomic file replace is a later
    /// step's concern, once there is a real data directory to write into).
    /// </summary>
    public static class KeystoreService
    {
        private const string GenericLoginError = "Incorrect username or password.";

        public static (KeystoreData keystore, byte[] mk, string recoveryKeyPlaintext) CreateFirstRun(
            string adminUsername, string adminPassword, long nowUtcMs)
        {
            if (adminPassword == null || adminPassword.Length < SecurityConstants.MinPasswordLength)
            {
                throw new ArgumentException($"password must be at least {SecurityConstants.MinPasswordLength} characters");
            }

            var mk = new byte[SecurityConstants.MasterKeyBytes];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(mk);
            }

            var wrapped = CryptoCvAe1.WrapMkWithPassword(mk, adminPassword, SecurityConstants.Pbkdf2Iterations);

            string recoveryPlaintext = RecoveryKey.Generate();
            string recoveryNormalized = RecoveryKey.Normalize(recoveryPlaintext);
            var recoveryWrapped = CryptoCvAe1.WrapMkWithPassword(mk, recoveryNormalized, SecurityConstants.Pbkdf2Iterations);

            var keystore = new KeystoreData
            {
                LastSeenUtcMs = nowUtcMs,
                Recovery = new RecoveryEntry { WrappedMkHex = ToHex(recoveryWrapped) },
            };
            keystore.Accounts.Add(new AccountEntry
            {
                Username = adminUsername,
                Role = Role.Admin,
                WrappedMkHex = ToHex(wrapped),
                CreatedAtUtcMs = nowUtcMs,
            });

            return (keystore, mk, recoveryPlaintext);
        }

        /// <summary>SPEC 17.5: "Clock rollback... Lockout expiry is measured against
        /// max(now, last_seen_utc_ms)."</summary>
        public static bool IsLockedOut(AccountEntry account, long nowUtcMs, long lastSeenUtcMs)
        {
            if (!account.LockedUntilUtcMs.HasValue) return false;
            long effectiveNow = Math.Max(nowUtcMs, lastSeenUtcMs);
            return effectiveNow < account.LockedUntilUtcMs.Value;
        }

        /// <summary>SPEC 17.2: doubling per further lock, max 1 hour.</summary>
        public static long ComputeLockoutDurationSeconds(int lockoutCount)
        {
            long seconds = SecurityConstants.LockoutBaseSeconds;
            for (int i = 1; i < lockoutCount; i++)
            {
                seconds *= 2;
                if (seconds >= SecurityConstants.LockoutMaxSeconds) return SecurityConstants.LockoutMaxSeconds;
            }
            return Math.Min(seconds, SecurityConstants.LockoutMaxSeconds);
        }

        /// <summary>
        /// SPEC 17.5: unknown usernames get the same generic message and the same PBKDF2
        /// work (with a dummy salt), so the login screen does not reveal which usernames
        /// exist. Buffers the failure under a shared "unknown" entry (or, for a known but
        /// locked/wrong-password account, under that account), capped at
        /// MaxBufferedLoginFailures with oldest-dropped + dropped_count.
        /// </summary>
        public static LoginResult TryLogin(KeystoreData keystore, string username, string password, long nowUtcMs)
        {
            var account = keystore.FindAccount(username);

            if (account == null || account.Disabled)
            {
                BurnDummyPbkdf2Work(password);
                BufferFailure(keystore, "unknown", nowUtcMs);
                return new LoginResult { Success = false, GenericErrorMessage = GenericLoginError };
            }

            if (IsLockedOut(account, nowUtcMs, keystore.LastSeenUtcMs))
            {
                // DECISIONS.md 2026-11-27 (queued-fix 4): a known-but-locked account used to
                // return here immediately, answering faster than the unknown-username path
                // above -- a timing side-channel that could reveal a username is registered
                // even though it is locked. Burn the same dummy PBKDF2 work here too, so a
                // locked known account takes the same time as an unknown one.
                BurnDummyPbkdf2Work(password);
                return new LoginResult { Success = false, GenericErrorMessage = GenericLoginError };
            }

            byte[] mk = null;
            try
            {
                mk = CryptoCvAe1.UnwrapMkWithPassword(FromHex(account.WrappedMkHex), password);
            }
            catch (CryptoCvAe1.CvAe1Exception)
            {
                RecordFailedAttempt(keystore, account, nowUtcMs);
                return new LoginResult { Success = false, GenericErrorMessage = GenericLoginError };
            }

            // Success: reset failure state, update last_seen.
            account.FailedAttempts = 0;
            account.LockedUntilUtcMs = null;
            account.LockoutCount = 0;
            keystore.LastSeenUtcMs = Math.Max(keystore.LastSeenUtcMs, nowUtcMs);

            return new LoginResult { Success = true, Role = account.Role, Mk = mk };
        }

        /// <summary>SPEC 17.5's intent extended (queued-fix 4, DECISIONS.md 2026-11-27):
        /// burns one PBKDF2 derivation with a dummy salt, same as the unknown-username path,
        /// so no login outcome returns faster than a full password-check attempt would.
        /// Used for both an unknown/disabled username and a known-but-locked account.</summary>
        private static void BurnDummyPbkdf2Work(string password)
        {
            var dummySalt = new byte[SecurityConstants.SaltBytes];
            var (dummyKe, dummyKm) = CryptoCvAe1DeriveKeysFromPasswordPublic(password, dummySalt, SecurityConstants.Pbkdf2Iterations);
            CryptographicOperations.ZeroMemory(dummyKe);
            CryptographicOperations.ZeroMemory(dummyKm);
        }

        private static void RecordFailedAttempt(KeystoreData keystore, AccountEntry account, long nowUtcMs)
        {
            account.FailedAttempts++;
            keystore.LastSeenUtcMs = Math.Max(keystore.LastSeenUtcMs, nowUtcMs);

            if (account.FailedAttempts >= SecurityConstants.MaxFailedAttempts)
            {
                account.LockoutCount++;
                long durationSeconds = ComputeLockoutDurationSeconds(account.LockoutCount);
                account.LockedUntilUtcMs = nowUtcMs + durationSeconds * UnitConstants.MillisecondsPerSecond;
                account.FailedAttempts = 0; // next window of attempts after this lock expires
            }

            BufferFailure(keystore, account.Username, nowUtcMs);
        }

        private static void BufferFailure(KeystoreData keystore, string username, long nowUtcMs)
        {
            keystore.BufferedFailures.Add(new BufferedFailure { Username = username, TimestampUtcMs = nowUtcMs });
            if (keystore.BufferedFailures.Count > SecurityConstants.MaxBufferedLoginFailures)
            {
                keystore.BufferedFailures.RemoveAt(0);
                keystore.DroppedFailureCount++;
            }
        }

        /// <summary>SPEC 17.3: "Using it forces an admin password reset." Returns the MK on
        /// success; caller must then force a password-reset flow before any other action.</summary>
        public static byte[] UseRecoveryKey(KeystoreData keystore, string typedRecoveryKey)
        {
            string normalized = RecoveryKey.Normalize(typedRecoveryKey); // throws InvalidRecoveryKeyException on bad format
            return CryptoCvAe1.UnwrapMkWithPassword(FromHex(keystore.Recovery.WrappedMkHex), normalized);
        }

        private static (byte[], byte[]) CryptoCvAe1DeriveKeysFromPasswordPublic(string password, byte[] salt, int iterations)
            => CryptoCvAe1.DeriveKeysFromPassword(password, salt, iterations);

        private static string ToHex(byte[] bytes)
        {
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }

        private static byte[] FromHex(string hex)
        {
            var bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16); // allow-literal: hexadecimal base, not a tunable value
            }
            return bytes;
        }
    }
}
