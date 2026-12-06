using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Security;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace ErrorReportLauncher
{
    internal static class PelicanEasterEgg
    {
        private const int ClicksToOpen = 5;
        private const int MaxClickGapMilliseconds = 1500;
        private const int IvLength = 16;
        private const int TagLength = 32;
        private const string ResourceName = "ErrorReportLauncher.Assets.PelicanPage.bin";

        // Offline playback requires the key in the launcher. This protects the stored resource, not the key from reverse engineering.
        private const string BundleKey = "VlZlAj4cRLRFB/DtjxJpsmIcAH91sReoIOoU6oWh/F4bU/4Cnhb2X2k9Ns3ZHzpBJkorDm8LC9h9oDtyCnUOqQ==";

        public static void Attach(Label label, Action open)
        {
            var interval = new Stopwatch();
            int count = 0;

            void Reset()
            {
                count = 0;
                interval.Reset();
            }

            label.MouseLeave += (_, _) => Reset();
            label.MouseUp += (_, e) =>
            {
                if (e.Button != MouseButtons.Left || !label.ClientRectangle.Contains(e.Location))
                {
                    Reset();
                    return;
                }
                if (interval.ElapsedMilliseconds > MaxClickGapMilliseconds)
                {
                    count = 0;
                }
                interval.Restart();
                if (++count == ClicksToOpen)
                {
                    Reset();
                    open();
                }
            };
        }

        public static void Open(IWin32Window owner)
        {
            OneTimeBrowserPage? page = null;
            try
            {
                page = new OneTimeBrowserPage(Decrypt(ReadResource()), TimeSpan.FromSeconds(45));
                using Process? browser = Process.Start(new ProcessStartInfo(page.Address.AbsoluteUri) { UseShellExecute = true });
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is SecurityException ||
                error is Win32Exception || error is InvalidOperationException || error is CryptographicException || error is SocketException)
            {
                page?.Dispose();
                MessageBox.Show(owner, UiStrings.OpenEasterEggFailed, "ErrorReportMain", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static byte[] ReadResource()
        {
            using Stream resource = typeof(PelicanEasterEgg).Assembly.GetManifestResourceStream(ResourceName)
                ?? throw new IOException("Embedded page is missing.");
            using var buffer = new MemoryStream();
            resource.CopyTo(buffer);
            return buffer.ToArray();
        }

        // The resource is an IV, AES-256-CBC ciphertext, then HMAC-SHA256 over the IV and ciphertext.
        private static byte[] Decrypt(byte[] payload)
        {
            int cipherLength = payload.Length - IvLength - TagLength;
            if (cipherLength < IvLength || cipherLength % IvLength != 0)
            {
                throw new CryptographicException("Invalid page resource length.");
            }

            byte[] keys = Convert.FromBase64String(BundleKey);
            var encryptionKey = new byte[32];
            var authenticationKey = new byte[32];
            Buffer.BlockCopy(keys, 0, encryptionKey, 0, encryptionKey.Length);
            Buffer.BlockCopy(keys, encryptionKey.Length, authenticationKey, 0, authenticationKey.Length);
            int tagOffset = payload.Length - TagLength;
            using var hmac = new HMACSHA256(authenticationKey);
            byte[] expected = hmac.ComputeHash(payload, 0, tagOffset);
            int difference = 0;
            for (int index = 0; index < TagLength; index++)
            {
                difference |= payload[tagOffset + index] ^ expected[index];
            }
            if (difference != 0)
            {
                throw new CryptographicException("Invalid page resource authentication tag.");
            }

            using Aes aes = Aes.Create();
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            var iv = new byte[IvLength];
            Buffer.BlockCopy(payload, 0, iv, 0, IvLength);
            using ICryptoTransform decryptor = aes.CreateDecryptor(encryptionKey, iv);
            return decryptor.TransformFinalBlock(payload, IvLength, cipherLength);
        }
    }
}
