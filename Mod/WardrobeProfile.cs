using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace StarlightCabaret
{
    // One signing key per local BepInEx profile. A rename or a different
    // server address must never silently replace a guest's wardrobe.
    //
    // The key belongs to this computer and stays on it. Mod managers put all of BepInEx/config into a shared profile, and from
    // elsewhere only files ending in .cfg .txt .json .yml .yaml .ini: so it lies in BepInEx/StarlightCabaret, where nothing may
    // ever be named like that. Up to 2.34.99 it lay in the config: a friend who took over the profile held a key that only the
    // giver's Windows could open, and was not let in at all.
    //
    // A key that will not open here (another Windows user's, damaged, its other half lost) is put aside, never deleted, and a new
    // one is made. What may pass (a busy file, a full disk, no rights) makes no new one: this visit goes without a profile.
    // Either way nobody stays outside because of a file.
    internal static class WardrobeProfile
    {
        const string Purpose = "StarlightCabaret/wardrobe/v1\n";
        const string AdmissionPurpose = "StarlightCabaret/admission/v1\n";
        const string KeyFile = "wardrobe.key", IdFile = "wardrobe.id", TurnFile = "wardrobe.turn";
        const int Bits = 2048, Bytes = Bits / 8, Largest = 16384;
        /// Four waits of 100 to 400 ms for what may pass; ten seconds for another copy of the game that is at the files just now;
        /// a minute without a new attempt at the door after one that failed.
        const int Attempts = 5, TurnMs = 10000, RestMs = 60000;

        static string Home => Folder(BepInEx.Paths.BepInExRootPath);
        static string Old => Folder(BepInEx.Paths.ConfigPath);
        static string Folder(string root) =>
            string.IsNullOrEmpty(root) ? throw new InvalidOperationException() : Path.Combine(root, "StarlightCabaret");

        /// Lines for the log. Called from the threads that sign.
        internal static Action<string> Say = _ => { };
        static readonly object gate = new object();
        /// Opened once and kept for as long as the game runs: coming back after a lost connection needs no file.
        static Profile mine;
        static int renewed, failedAt;
        static bool failed;

        /// True once after a new key had to take the place of one that would not open.
        internal static bool Renewed => Volatile.Read(ref renewed) != 0;
        internal static bool TookNew() => Interlocked.Exchange(ref renewed, 0) != 0;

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
            return Sign(Encoding.ASCII.GetBytes(Purpose + challenge), false);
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
                var signed = Sign(message, true);
                return signed.Key + signed.Proof;
            }
            finally { Array.Clear(message, 0, message.Length); }
        }

        static WardrobeReply Sign(byte[] message, bool atTheDoor)
        {
            lock (gate)
            {
                if (mine == null)
                {
                    // Every try to come back has nine seconds in all: they are not for a disk that was full a moment ago.
                    if (atTheDoor && failed && unchecked(Environment.TickCount - failedAt) < RestMs) throw new IOException("not again so soon");
                    try { mine = Take(); failed = false; }
                    catch (Exception) { failed = true; failedAt = Environment.TickCount; throw; }
                }
                byte[] signature = mine.Rsa.SignData(message, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                if (signature.Length != Bytes) throw new CryptographicException();
                return new WardrobeReply(mine.Modulus, signature);
            }
        }

        sealed class Profile
        {
            internal RSACryptoServiceProvider Rsa;
            internal byte[] Modulus, Shut;
            internal string Id;
            internal bool Named;
        }

        /// The profile of this computer: the one that is here, or the one of the old place, or a new one.
        static Profile Take()
        {
            string home = Home, old = Old;
            var here = Look(home, out bool strange);
            if (here != null && here.Named && Cleared(old)) return here;
            // A new key is made before our turn, not in it: that takes a slow machine many seconds, and another copy of the game
            // would wait for all of them. (Not needed after all, it is thrown away.)
            byte[] spare = here == null && Reachable(home) && !Usable(old) ? New() : null;
            FileStream turn = null;
            try
            {
                try { turn = Turn(home); }
                catch (Exception e) when (Passes(e))
                {
                    // No folder of our own to be had just now. A good key is used where it lies, but none is made.
                    here = here ?? Look(home, out _) ?? Look(old, out _);
                    if (here == null) throw;
                    Say("the guest profile stays where it is for now (" + e.GetType().Name + ")");
                    return here;
                }
                if (here == null) here = Look(home, out strange);
                if (here == null)
                {
                    if (strange) Aside(home, home);
                    // (A busy file there throws: whose it is will be seen another time, and no new one is made over it.)
                    here = Look(old, out bool strangeThere);
                    if (here != null)
                    {
                        try { here = Settle(home, here.Shut, here.Id); Say("the guest profile has moved out of the config folder"); }
                        catch (Exception e) when (Passes(e)) { Say("the guest profile stays in the old place for now (" + e.GetType().Name + ")"); return here; }
                    }
                    else
                    {
                        here = Settle(home, spare ?? New(), null);
                        if (strange || strangeThere) { Interlocked.Exchange(ref renewed, 1); Say("a new guest profile was made: the old one does not open on this computer"); }
                    }
                }
                else Name(home, here);
                Clear(home, old, here.Id);
                return here;
            }
            finally { turn?.Dispose(); }
        }

        /// What lies in a folder: null with strange = false when nothing does, null with strange = true when it is not ours to open
        /// or not whole. Throws for what may pass.
        static Profile Look(string folder, out bool strange)
        {
            byte[] shut = Read(Path.Combine(folder, KeyFile)), name = Read(Path.Combine(folder, IdFile));
            strange = shut != null || name != null;
            if (shut == null) return null;
            byte[] raw = shut.Length == 0 ? null : Protect(shut, false);
            if (raw == null) return null;
            var rsa = new RSACryptoServiceProvider(Bits) { PersistKeyInCsp = false };
            try
            {
                rsa.ImportCspBlob(raw);
                var pub = rsa.ExportParameters(false);
                var e = pub.Exponent;
                if (!rsa.PublicOnly && pub.Modulus.Length == Bytes && pub.Modulus[0] >= 128 &&
                    e.Length == 3 && e[0] == 1 && e[1] == 0 && e[2] == 1)
                {
                    string id;
                    using (var sha = SHA256.Create()) id = Hex(sha.ComputeHash(pub.Modulus));
                    if (name == null || Encoding.ASCII.GetString(name) == id)
                    {
                        strange = false;
                        return new Profile { Rsa = rsa, Modulus = pub.Modulus, Shut = shut, Id = id, Named = name != null };
                    }
                }
            }
            catch (Exception) { } // it opened, and what was in it is no key
            finally { Array.Clear(raw, 0, raw.Length); }
            rsa.Dispose();
            return null;
        }

        static bool Empty(string folder) => !Present(Path.Combine(folder, KeyFile)) && !Present(Path.Combine(folder, IdFile));
        /// (Whatever is the matter there: ours is good, and there is another day.)
        static bool Cleared(string old) { try { return Empty(old); } catch (Exception e) when (Passes(e)) { return true; } }

        /// (Both only save work: what really lies there is looked at once more in our turn.)
        static bool Usable(string old) { try { return Look(old, out _) != null; } catch (Exception e) when (Passes(e)) { return true; } }
        static bool Reachable(string home) { try { Directory.CreateDirectory(home); return true; } catch (Exception e) when (Passes(e)) { return false; } }

        /// A new key, shut for this Windows user.
        static byte[] New()
        {
            using (var rsa = new RSACryptoServiceProvider(Bits) { PersistKeyInCsp = false })
            {
                byte[] secret = rsa.ExportCspBlob(true);
                try { return Protect(secret, true); }
                finally { Array.Clear(secret, 0, secret.Length); }
            }
        }

        /// Writes a profile into our folder and reads it back: what lies there in the end is what counts.
        static Profile Settle(string home, byte[] shut, string id)
        {
            Publish(Path.Combine(home, KeyFile), shut);
            var here = Look(home, out _);
            if (here == null || id != null && here.Id != id) throw new IOException("the profile was not kept");
            Name(home, here);
            return here;
        }

        /// The key says who it is; the file beside it is for the host and for the next look, and never a reason to fail.
        static void Name(string home, Profile here)
        {
            if (here.Named) return;
            try { Publish(Path.Combine(home, IdFile), Encoding.ASCII.GetBytes(here.Id)); }
            catch (Exception e) when (Passes(e)) { }
        }

        /// The old place is emptied once ours is safe in the new one: our own copy goes, a strange one is put aside, so that no
        /// shared profile carries either. Never a reason to fail.
        static void Clear(string home, string old, string id)
        {
            try
            {
                if (Empty(old)) return;
                if (Look(old, out _)?.Id != id) { Aside(old, home); return; }
                foreach (string file in new[] { KeyFile, IdFile }) if (Present(Path.Combine(old, file))) Patient(() => { File.Delete(Path.Combine(old, file)); return true; });
            }
            catch (Exception e) { Say("the old place of the guest profile is not empty yet (" + e.GetType().Name + ")"); }
        }

        /// Out of the way, under a name that tells the day, in the folder no shared profile takes from.
        static void Aside(string folder, string home)
        {
            string name = "aside-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + "-";
            foreach (string file in new[] { KeyFile, IdFile })
                if (Present(Path.Combine(folder, file))) Patient(() => { File.Move(Path.Combine(folder, file), Path.Combine(home, name + file)); return true; });
            Say("a guest profile that does not open on this computer was put aside as " + name + KeyFile);
        }

        /// One copy of the game at a time sorts the files. The system lets go of the file when a game ends, however it ends.
        static FileStream Turn(string home)
        {
            Directory.CreateDirectory(home);
            for (int since = Environment.TickCount, refused = 0; ;)
            {
                try { return new FileStream(Path.Combine(home, TurnFile), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
                catch (UnauthorizedAccessException) when (++refused < Attempts) { }
                catch (IOException e) when (!(e is DirectoryNotFoundException) && unchecked(Environment.TickCount - since) < TurnMs) { }
                Thread.Sleep(100);
            }
        }

        /// May be otherwise in a moment, or tomorrow; says nothing about whose key it is.
        static bool Passes(Exception e) => e is IOException || e is UnauthorizedAccessException;

        static T Patient<T>(Func<T> what)
        {
            for (int n = 1; ; n++)
            {
                try { return what(); }
                catch (Exception e) when (n < Attempts && Passes(e)) { }
                Thread.Sleep(100 * n);
            }
        }

        // Not File.Exists, and no lengths from FileInfo: on a Mac under CrossOver both call a missing file present on background
        // threads (Mono reads the last error from gs:[0x68], which is not Windows' there). Opening the file reports a missing one
        // correctly everywhere.
        static FileStream Opened(string path)
        {
            try { return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        static bool Present(string path) => Patient(() => { using (var file = Opened(path)) return file != null; });

        /// The whole file; null when there is none; nothing at all for one far too long to be ours.
        static byte[] Read(string path) => Patient(() =>
        {
            using (var file = Opened(path))
            {
                if (file == null) return null;
                if (file.Length > Largest) return new byte[0];
                var bytes = new byte[(int)file.Length];
                int at = 0;
                for (int n; at < bytes.Length && (n = file.Read(bytes, at, bytes.Length - at)) > 0; at += n) { }
                if (at < bytes.Length) throw new EndOfStreamException();
                return bytes;
            }
        });

        // Publish complete files without replacing an existing identity.
        static void Publish(string path, byte[] bytes) => Patient(() =>
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    file.Write(bytes, 0, bytes.Length);
                    file.Flush(true);
                }
                try { File.Move(temp, path); return true; }
                catch (Exception) when (Present(path)) { }
            }
            catch (Exception) { Drop(temp); throw; }
            Drop(temp);
            return false;
        });
        static void Drop(string temp) { try { if (Present(temp)) File.Delete(temp); } catch (Exception) { } }

        // Unity's netstandard player does not expose ProtectedData. Use the
        // current Windows user's DPAPI protection directly, without UI.
        [StructLayout(LayoutKind.Sequential)]
        struct Blob { internal int Length; internal IntPtr Data; }
        [DllImport("crypt32.dll", ExactSpelling = true, SetLastError = true)]
        static extern bool CryptProtectData(ref Blob input, IntPtr description, IntPtr entropy,
            IntPtr reserved, IntPtr prompt, uint flags, out Blob output);
        [DllImport("crypt32.dll", ExactSpelling = true, SetLastError = true)]
        static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy,
            IntPtr reserved, IntPtr prompt, uint flags, out Blob output);
        [DllImport("kernel32.dll", ExactSpelling = true)]
        static extern IntPtr LocalFree(IntPtr memory);

        /// Windows' reasons that say nothing about the key: no rights, no memory, not ready, a busy file of its own, a full disk, too
        /// few resources, its service not running or not answering. Everything else (NTE_BAD_KEY_STATE, "the data is invalid") means
        /// that this user cannot open it. (On a Mac the number is 0 here, see above: there every refusal is of that kind.)
        static bool Passes(int reason)
        {
            switch (reason)
            {
                case 5: case 8: case 14: case 21: case 32: case 33: case 112: case 1062: case 1450: case 1722: case 1723: case 1726: case 1727:
                case unchecked((int)0x8009000E): return true;
                default: return false;
            }
        }

        /// Shuts or opens for this Windows user. Null: it cannot be opened here, asked twice.
        static byte[] Protect(byte[] bytes, bool encrypt)
        {
            for (int n = 1; ; n++)
            {
                byte[] result = Protect(bytes, encrypt, out int reason);
                if (result != null) return result;
                if (!encrypt && !Passes(reason)) { if (n > 1) return null; }
                else if (n == Attempts) throw new IOException("Windows' key protection: " + reason);
                Thread.Sleep(100 * n);
            }
        }

        static unsafe byte[] Protect(byte[] bytes, bool encrypt, out int reason)
        {
            fixed (byte* data = bytes)
            {
                var input = new Blob { Length = bytes.Length, Data = (IntPtr)data };
                IntPtr none = IntPtr.Zero;
                const uint NoUI = 1;
                Blob output;
                bool ok = encrypt
                    ? CryptProtectData(ref input, none, none, none, none, NoUI, out output)
                    : CryptUnprotectData(ref input, none, none, none, none, NoUI, out output);
                reason = ok ? 0 : Marshal.GetLastWin32Error();
                if (!ok) return null;
                try
                {
                    if (output.Length <= 0 || output.Length > Largest) return null;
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
