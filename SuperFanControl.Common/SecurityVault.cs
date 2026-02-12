using System;
using System.Security.Cryptography;
using System.Text;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SuperFanControl.Common;

[SupportedOSPlatform("windows")]
public static class SecurityVault
{
    // Encrypts text so only THIS machine can read it
    public static byte[] Encrypt(string plainText)
    {
        if (string.IsNullOrEmpty(plainText)) return Array.Empty<byte>();

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("SecurityVault.Encrypt is supported only on Windows.");

        return ProtectedData.Protect(
            Encoding.UTF8.GetBytes(plainText),
            null,
            DataProtectionScope.LocalMachine);
    }

    // Decrypts the bytes back into a password
    public static string Decrypt(byte[] encryptedData)
    {
        if (encryptedData == null || encryptedData.Length == 0) return string.Empty;

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("SecurityVault.Decrypt is supported only on Windows.");

        byte[] decrypted = ProtectedData.Unprotect(
            encryptedData,
            null,
            DataProtectionScope.LocalMachine);

        return Encoding.UTF8.GetString(decrypted);
    }
}