using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace StarlightCabaret
{
    // One signing key per local BepInEx profile. A rename or a different
    // server address must never silently replace a guest's wardrobe.
    internal static class WardrobeProfile
    {
        const string Purpose = "StarlightCabaret/wardrobe/v1\n";
        const string AdmissionPurpose = "StarlightCabaret/admission/v1\n";
        const int Bits = 2048, Bytes = Bits / 8;

        internal static bool HasSavedProfile
        {
            get
            {
                string root = BepInEx.Paths.ConfigPath;
                if (string.IsNullOrEmpty(root)) return false;
                string folder = Path.Combine(root, "StarlightCabaret");
                return Present(Path.Combine(folder, "wardrobe.key")) ||
                       Present(Path.Combine(folder, "wardrobe.id"));
            }
        }

        internal static bool ValidChallenge(string value)
        {
            if (value == null || value.Length != 64) return false;
            foreach (char c in value)
                if (!(c >= '0' && c <= '9' || c >= 'a' && c <= 'f')) return false;
            return true;
        }

        static string Hex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();

        internal static WardrobeReply Answer(string challenge)
        {
            if (!ValidChallenge(challenge)) throw new ArgumentException();
            return Sign(Encoding.ASCII.GetBytes(Purpose + challenge));
        }

        // The Master invitation identifies this connection before Photon
        // publishes its actor. Only the public key and signature go on the wire.
        internal static string Admission(string room, string token)
        {
            if (string.IsNullOrEmpty(room) || token == null || token.Length != 32)
                throw new ArgumentException();
            foreach (char c in token)
                if (!(c >= '0' && c <= '9' || c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z'))
                    throw new ArgumentException();
            byte[] message = Encoding.UTF8.GetBytes(AdmissionPurpose + room + "\n" + token);
            try
            {
                var signed = Sign(message);
                return signed.Key + signed.Proof;
            }
            finally { Array.Clear(message, 0, message.Length); }
        }

        static WardrobeReply Sign(byte[] message)
        {
            string root = BepInEx.Paths.ConfigPath;
            if (string.IsNullOrEmpty(root)) throw new InvalidOperationException();
            string folder = Path.Combine(root, "StarlightCabaret");
            string keyPath = Path.Combine(folder, "wardrobe.key");
            string idPath = Path.Combine(folder, "wardrobe.id");
            Directory.CreateDirectory(folder);

            using (var rsa = new RSACryptoServiceProvider(Bits) { PersistKeyInCsp = false })
            {
                if (!Present(keyPath))
                {
                    // A surviving ID is evidence of a lost key. Leave it intact.
                    if (Present(idPath)) throw new FileNotFoundException();
                    byte[] secret = rsa.ExportCspBlob(true);
                    try { Publish(keyPath, Protect(secret, true)); }
                    finally { Array.Clear(secret, 0, secret.Length); }
                }
                // Read back the winner if two copies started at the same time.
                if (new FileInfo(keyPath).Length > 16384) throw new InvalidDataException();
                byte[] raw = Protect(File.ReadAllBytes(keyPath), false);
                try { rsa.ImportCspBlob(raw); }
                finally { Array.Clear(raw, 0, raw.Length); }

                var pub = rsa.ExportParameters(false);
                var e = pub.Exponent;
                if (rsa.PublicOnly || pub.Modulus.Length != Bytes || pub.Modulus[0] < 128 ||
                    e.Length != 3 || e[0] != 1 || e[1] != 0 || e[2] != 1)
                    throw new CryptographicException();
                string id;
                using (var sha = SHA256.Create()) id = Hex(sha.ComputeHash(pub.Modulus));
                if (!Present(idPath)) Publish(idPath, Encoding.ASCII.GetBytes(id));
                if (new FileInfo(idPath).Length != 64 || File.ReadAllText(idPath) != id)
                    throw new InvalidDataException();

                byte[] signature = rsa.SignData(message, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                if (signature.Length != Bytes) throw new CryptographicException();
                return new WardrobeReply(pub.Modulus, signature);
            }
        }

        // Not File.Exists: on a Mac under CrossOver it calls a missing file present on
        // background threads (Mono reads the last error from gs:[0x68], which is not
        // Windows' there). Opening the file reports a missing one correctly everywhere.
        static bool Present(string path)
        {
            try
            {
                using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) return true;
            }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
        }

        // Publish complete files without replacing an existing identity.
        static void Publish(string path, byte[] bytes)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                file.Write(bytes, 0, bytes.Length);
                file.Flush(true);
            }
            try { File.Move(temp, path); }
            catch (IOException) when (Present(path)) { File.Delete(temp); }
        }

        // Unity's netstandard player does not expose ProtectedData. Use the
        // current Windows user's DPAPI protection directly, without UI.
        [StructLayout(LayoutKind.Sequential)]
        struct Blob { internal int Length; internal IntPtr Data; }
        [DllImport("crypt32.dll", ExactSpelling = true)]
        static extern bool CryptProtectData(ref Blob input, IntPtr description, IntPtr entropy,
            IntPtr reserved, IntPtr prompt, uint flags, out Blob output);
        [DllImport("crypt32.dll", ExactSpelling = true)]
        static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy,
            IntPtr reserved, IntPtr prompt, uint flags, out Blob output);
        [DllImport("kernel32.dll", ExactSpelling = true)]
        static extern IntPtr LocalFree(IntPtr memory);

        static unsafe byte[] Protect(byte[] bytes, bool encrypt)
        {
            if (bytes.Length == 0) throw new InvalidDataException();
            fixed (byte* data = bytes)
            {
                var input = new Blob { Length = bytes.Length, Data = (IntPtr)data };
                IntPtr none = IntPtr.Zero;
                const uint NoUI = 1;
                Blob output;
                bool ok = encrypt
                    ? CryptProtectData(ref input, none, none, none, none, NoUI, out output)
                    : CryptUnprotectData(ref input, none, none, none, none, NoUI, out output);
                if (!ok) throw new CryptographicException();
                try
                {
                    if (output.Length <= 0 || output.Length > 16384) throw new InvalidDataException();
                    var result = new byte[output.Length];
                    Marshal.Copy(output.Data, result, 0, result.Length);
                    return result;
                }
                finally
                {
                    if (!encrypt) new Span<byte>((void*)output.Data, output.Length).Clear();
                    LocalFree(output.Data);
                }
            }
        }
    }
}
