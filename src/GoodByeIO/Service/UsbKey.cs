using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using GoodByeIO.Ipc;

namespace GoodByeIO.Service
{
    public interface IUsbKeyService
    {
        IReadOnlyList<DriveDto> ListDrives();
        bool Prepare(string letter, out string deviceId, out string hash);
        void Disarm();
    }

    /// <summary>USB kurtarma anahtari dosya bicimi: baslik + 32 bayt gizli (base64). Serviste sadece SHA-256 saklanir.</summary>
    public static class UsbKeyFile
    {
        public const string FileName = "GoodByeIO.key";
        const string Header = "GOODBYEIO-KEY v1";

        public static string Build(out string hashB64)
        {
            var secret = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(secret);
            var b64 = Convert.ToBase64String(secret);
            hashB64 = HashOf(b64);
            return Header + "\r\n" + b64 + "\r\n";
        }

        static string HashOf(string secretB64)
        {
            using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.ASCII.GetBytes(secretB64)));
        }

        public static bool Verify(string content, string expectedHashB64)
        {
            if (string.IsNullOrEmpty(content) || string.IsNullOrEmpty(expectedHashB64) || content.Length > 4096) return false;
            var lines = content.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length < 2 || lines[0].Trim() != Header) return false;
            var a = HashOf(lines[1].Trim());
            int diff = a.Length ^ expectedHashB64.Length;
            for (int i = 0; i < a.Length && i < expectedHashB64.Length; i++) diff |= a[i] ^ expectedHashB64[i];
            return diff == 0;
        }
    }
}
