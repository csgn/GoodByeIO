using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace GoodByeIO.Core
{
    /// <summary>Password-based encryption: PBKDF2 -> AES-256-CBC + HMAC-SHA256 (encrypt, then MAC).</summary>
    public static class Sealed
    {
        const string Header = "GOODBYEIO-SEALED v1";
        const int Iterations = 100000, SaltLen = 16, IvLen = 16, MacLen = 32;

        static byte[] Keys(string passphrase, byte[] salt)
        {
            using (var k = new Rfc2898DeriveBytes(passphrase, salt, Iterations, HashAlgorithmName.SHA256)) return k.GetBytes(64);
        }

        static byte[] Mac(byte[] keys, byte[] data, int count)
        {
            using (var h = new HMACSHA256(keys.Skip(32).ToArray())) return h.ComputeHash(data, 0, count);
        }

        static byte[] Crypt(byte[] keys, byte[] iv, byte[] data, int offset, int count, bool encrypt)
        {
            using (var aes = Aes.Create())
            {
                aes.Key = keys.Take(32).ToArray(); aes.IV = iv;
                using (var t = encrypt ? aes.CreateEncryptor() : aes.CreateDecryptor()) return t.TransformFinalBlock(data, offset, count);
            }
        }

        public static string Seal(string plain, string passphrase)
        {
            var salt = new byte[SaltLen]; var iv = new byte[IvLen];
            using (var rng = RandomNumberGenerator.Create()) { rng.GetBytes(salt); rng.GetBytes(iv); }
            var keys = Keys(passphrase, salt);
            var data = Encoding.UTF8.GetBytes(plain);
            var body = salt.Concat(iv).Concat(Crypt(keys, iv, data, 0, data.Length, true)).ToArray();
            return Header + "\r\n" + Convert.ToBase64String(body.Concat(Mac(keys, body, body.Length)).ToArray()) + "\r\n";
        }

        /// <summary>null if the password is wrong, the content is corrupt or the format is unknown.</summary>
        public static string Open(string sealedText, string passphrase)
        {
            if (sealedText == null || string.IsNullOrEmpty(passphrase)) return null;
            try
            {
                var lines = sealedText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (lines.Length < 2 || lines[0] != Header) return null;
                var all = Convert.FromBase64String(lines[1]);
                int body = all.Length - MacLen;
                if (body < SaltLen + IvLen + 16) return null;
                var keys = Keys(passphrase, all.Take(SaltLen).ToArray());
                var mac = Mac(keys, all, body);
                int diff = 0;
                for (int i = 0; i < MacLen; i++) diff |= mac[i] ^ all[body + i];
                if (diff != 0) return null;
                var iv = all.Skip(SaltLen).Take(IvLen).ToArray();
                return Encoding.UTF8.GetString(Crypt(keys, iv, all, SaltLen + IvLen, body - SaltLen - IvLen, false));
            }
            catch (Exception ex) when (ex is FormatException || ex is CryptographicException) { return null; }
        }
    }
}
