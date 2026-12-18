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
        /// <summary>Takili anahtar dogrulandi ve kullanicinin karari bekleniyor.</summary>
        bool KeyReady { get; }
        /// <summary>Her yeni takista artar (arayuz bir kez sorsun diye).</summary>
        int KeyOfferId { get; }
    }

    /// <summary>USB kurtarma anahtari dosya bicimi: baslik + 32 bayt gizli (base64). Serviste sadece SHA-256 saklanir.</summary>
    public static class UsbKeyFile
    {
        public const string FileName = "GoodByeIO.key";
        /// <summary>Bellekteki tum GoodByeIO dosyalari bu klasordedir.</summary>
        public const string Folder = ".goodbyeio";

        /// <summary>Anahtarin aranacagi yollar: yeni konum, sonra eski surumlerin kok dizindeki dosyasi.</summary>
        public static string[] Paths(string root)
        {
            return new[] { System.IO.Path.Combine(root, Folder, FileName), System.IO.Path.Combine(root, FileName) };
        }
        const string Header = "GOODBYEIO-KEY v2", PlainHeader = "GOODBYEIO-KEY v1";

        // Gizli deger bellegin aygit kimligiyle sifrelenir: dosya duz metin degildir ve baska bellege
        // kopyalaninca acilmaz. Parola istenemez (anahtar, parola kayboldugunda kullanilir).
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
            var secret = lines[0].Trim() == PlainHeader ? lines[1].Trim() // eski surumlerin anahtari
                : lines[0].Trim() == Header ? Sealed.Open("GOODBYEIO-SEALED v1\r\n" + lines[1].Trim(), Passphrase(deviceId)) : null;
            if (secret == null) return false;
            var a = HashOf(secret);
            int diff = a.Length ^ expectedHashB64.Length;
            for (int i = 0; i < a.Length && i < expectedHashB64.Length; i++) diff |= a[i] ^ expectedHashB64[i];
            return diff == 0;
        }
    }
}
