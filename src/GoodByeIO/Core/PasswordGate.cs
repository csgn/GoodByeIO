using System;
using System.Security.Cryptography;

namespace GoodByeIO.Core
{
    public enum VerifyResult { Ok, Wrong, LockedOut }

    public class PasswordGate
    {
        public const string AuthPath = @"SOFTWARE\GoodByeIO\Auth";
        const int Iterations = 100000;
        const int MaxLen = 256;
        const int MaxFails = 3;
        static readonly TimeSpan LockTime = TimeSpan.FromSeconds(30);

        readonly IRegistry _reg;
        readonly Logger _log;
        readonly Func<DateTime> _clock;
        int _fails;
        DateTime _lockUntil = DateTime.MinValue;

        public PasswordGate(IRegistry r, Logger log, Func<DateTime> clock) { _reg = r; _log = log; _clock = clock; }

        public bool IsSet { get { return !string.IsNullOrEmpty(_reg.GetString(AuthPath, "Hash")); } }

        public TimeSpan LockRemaining
        {
            get { var d = _lockUntil - _clock(); return d > TimeSpan.Zero ? d : TimeSpan.Zero; }
        }

        static byte[] Hash(string pw, byte[] salt, int iter)
        {
            using (var k = new Rfc2898DeriveBytes(pw, salt, iter, HashAlgorithmName.SHA256))
                return k.GetBytes(32);
        }

        public void Set(string password)
        {
            if (string.IsNullOrEmpty(password)) throw new ArgumentException("Password cannot be empty.");
            if (password.Length > MaxLen) throw new ArgumentException("Password too long.");
            var salt = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            _reg.SetString(AuthPath, "Salt", Convert.ToBase64String(salt));
            _reg.SetString(AuthPath, "Iter", Iterations.ToString());
            _reg.SetString(AuthPath, "Hash", Convert.ToBase64String(Hash(password, salt, Iterations)));
            _fails = 0; _lockUntil = DateTime.MinValue;
            _log.Info("Password set.");
        }

        public VerifyResult Verify(string password)
        {
            if (LockRemaining > TimeSpan.Zero) return VerifyResult.LockedOut;
            if (!IsSet || string.IsNullOrEmpty(password) || password.Length > MaxLen) return Fail();
            var salt = Convert.FromBase64String(_reg.GetString(AuthPath, "Salt"));
            int iter; int.TryParse(_reg.GetString(AuthPath, "Iter"), out iter); if (iter <= 0) iter = Iterations;
            var expected = Convert.FromBase64String(_reg.GetString(AuthPath, "Hash"));
            var actual = Hash(password, salt, iter);
            int diff = expected.Length ^ actual.Length;
            for (int i = 0; i < expected.Length && i < actual.Length; i++) diff |= expected[i] ^ actual[i];
            if (diff != 0) return Fail();
            _fails = 0;
            return VerifyResult.Ok;
        }

        VerifyResult Fail()
        {
            _fails++;
            _log.Warn("Wrong password (" + _fails + ")");
            if (_fails >= MaxFails)
            {
                _lockUntil = _clock() + LockTime;
                _fails = 0;
                _log.Warn("Too many wrong attempts: locked for 30 s.");
            }
            return VerifyResult.Wrong;
        }

        public void Reset()
        {
            foreach (var n in new[] { "Hash", "Salt", "Iter", "RecHash", "RecSalt" }) _reg.Delete(AuthPath, n);
            _log.Info("Password and recovery key cleared.");
        }

        const string RecAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        public bool HasRecoveryKey { get { return !string.IsNullOrEmpty(_reg.GetString(AuthPath, "RecHash")); } }

        static string Normalize(string key)
        {
            if (key == null) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var ch in key.ToUpperInvariant()) if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            return sb.ToString();
        }

        /// <summary>Creates a new recovery key (invalidating the old one). Only its hash is stored.</summary>
        public string CreateRecoveryKey()
        {
            var bytes = new byte[30];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 30; i++)
            {
                if (i > 0 && i % 5 == 0) sb.Append('-');
                sb.Append(RecAlphabet[bytes[i] % RecAlphabet.Length]);
            }
            var key = sb.ToString();
            var salt = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            _reg.SetString(AuthPath, "RecSalt", Convert.ToBase64String(salt));
            _reg.SetString(AuthPath, "RecHash", Convert.ToBase64String(Hash(Normalize(key), salt, Iterations)));
            _log.Info("Recovery key created.");
            return key;
        }

        public VerifyResult VerifyRecovery(string key)
        {
            if (LockRemaining > TimeSpan.Zero) return VerifyResult.LockedOut;
            var n = Normalize(key);
            if (!HasRecoveryKey || n.Length == 0 || n.Length > MaxLen) return Fail();
            var salt = Convert.FromBase64String(_reg.GetString(AuthPath, "RecSalt"));
            var expected = Convert.FromBase64String(_reg.GetString(AuthPath, "RecHash"));
            if (!SlowEquals(expected, Hash(n, salt, Iterations))) return Fail();
            _fails = 0;
            return VerifyResult.Ok;
        }

        static bool SlowEquals(byte[] a, byte[] b)
        {
            int diff = a.Length ^ b.Length;
            for (int i = 0; i < a.Length && i < b.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}
