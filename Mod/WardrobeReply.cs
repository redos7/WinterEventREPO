using System;

namespace StarlightCabaret
{
    // Both encodings carry the same public key and signature, in that order.
    internal readonly struct WardrobeReply
    {
        readonly byte[] modulus, signature;

        internal WardrobeReply(byte[] modulus, byte[] signature)
        {
            if (modulus?.Length != 256 || signature?.Length != 256) throw new ArgumentException();
            this.modulus = modulus;
            this.signature = signature;
        }

        internal string Key => Hex(modulus);
        internal string Proof => Hex(signature);
        static string Hex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();

        internal string Compact()
        {
            var buffer = new byte[modulus.Length + signature.Length];
            modulus.CopyTo(buffer, 0);
            signature.CopyTo(buffer, modulus.Length);
            return Convert.ToBase64String(buffer);
        }
    }
}
