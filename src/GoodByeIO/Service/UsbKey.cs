using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using GoodByeIO.Core;
using GoodByeIO.Ipc;

namespace GoodByeIO.Service
{
    public interface IUsbKeyService
    {
        IReadOnlyList<DriveDto> ListDrives();
        bool Prepare(string letter, out string deviceId, out string hash);
        void Disarm();
        /// <summary>Reconnects the key drive once the blocks are gone (so its drive letter appears).</summary>
        void Reconnect();
        /// <summary>The plugged-in key is verified and the user's decision is awaited.</summary>
        bool KeyReady { get; }
        /// <summary>Increases on every new insertion (so the UI asks only once).</summary>
        int KeyOfferId { get; }
    }

    /// <summary>USB recovery key file format: header + 32 secret bytes (base64). The service stores only the SHA-256.</summary>
    public static class UsbKeyFile
    {
        public const string FileName = "GoodByeIO.key";
        /// <summary>All GoodByeIO files on the drive live in this folder.</summary>
        public const string Folder = ".goodbyeio";

        /// <summary>Paths to look for the key: the new location, then the file older versions wrote to the root.</summary>
        public static string[] Paths(string root)
        {
            return new[] { System.IO.Path.Combine(root, Folder, FileName), System.IO.Path.Combine(root, FileName) };
        }
        const string Header = "GOODBYEIO-KEY v2", PlainHeader = "GOODBYEIO-KEY v1";

        // The secret is encrypted with the drive's device identity: the file is not plain text and does not open when
        // copied to another drive. No password can be asked (the key is for when the password is lost).
        static string Passphrase(string deviceId) { return "GoodByeIO.key|" + (deviceId ?? "").ToUpperInvariant(); }

        public static string Build(out string hashB64, string deviceId)
        {
            var secret = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(secret);
            var b64 = Convert.ToBase64String(secret);
            hashB64 = HashOf(b64);
            var box = Sealed.Seal(b64, Passphrase(deviceId)).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            return Header + "\r\n" + box[1] + "\r\n";
        }

        static string HashOf(string secretB64)
        {
            using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.ASCII.GetBytes(secretB64)));
        }

        public static bool Verify(string content, string expectedHashB64, string deviceId)
        {
            if (string.IsNullOrEmpty(content) || string.IsNullOrEmpty(expectedHashB64) || content.Length > 4096) return false;
            var lines = content.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length < 2) return false;
            var secret = lines[0].Trim() == PlainHeader ? lines[1].Trim() // key from older versions
                : lines[0].Trim() == Header ? Sealed.Open("GOODBYEIO-SEALED v1\r\n" + lines[1].Trim(), Passphrase(deviceId)) : null;
            if (secret == null) return false;
            var a = HashOf(secret);
            int diff = a.Length ^ expectedHashB64.Length;
            for (int i = 0; i < a.Length && i < expectedHashB64.Length; i++) diff |= a[i] ^ expectedHashB64[i];
            return diff == 0;
        }
    }
}
