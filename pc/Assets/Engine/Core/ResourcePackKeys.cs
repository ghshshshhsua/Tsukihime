using System;

namespace Moonlit.Core
{
    internal static class ResourcePackKeys
    {
        static readonly Lazy<byte[]> encryption = new Lazy<byte[]>(() => ReadKey("MOONLIT_PACK_ENCRYPTION_KEY"));
        static readonly Lazy<byte[]> authentication = new Lazy<byte[]>(() => ReadKey("MOONLIT_PACK_AUTHENTICATION_KEY"));

        internal static byte[] Encryption => encryption.Value;
        internal static byte[] Authentication => authentication.Value;

        static byte[] ReadKey(string variable)
        {
            var value = Environment.GetEnvironmentVariable(variable);
            if (string.IsNullOrWhiteSpace(value))
                throw new InvalidOperationException($"Set {variable} in the local runtime environment to read packed resources.");
            var bytes = Convert.FromBase64String(value);
            if (bytes.Length != 32)
                throw new InvalidOperationException($"{variable} must represent a 32-byte key.");
            return bytes;
        }
    }
}
