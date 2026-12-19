using System.Security.Cryptography;
using System.IO;
using System.Text;

namespace RefineryLab.Desktop;

public static class EncryptedBackup
{
    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("RFLABENC");
    private const int SaltLength = 16;
    private const int NonceLength = 12;
    private const int TagLength = 16;
    private const int KeyLength = 32;
    private const int Iterations = 600_000;
    private const int MaxBackupBytes = 256 * 1024 * 1024;

    public static byte[] Encrypt(byte[] plaintext, string passphrase)
    {
        if (plaintext.Length > MaxBackupBytes) throw new InvalidDataException("The workspace backup is too large to encrypt.");
        ValidatePassphrase(passphrase);
        var salt = RandomNumberGenerator.GetBytes(SaltLength);
        var nonce = RandomNumberGenerator.GetBytes(NonceLength);
        var key = Rfc2898DeriveBytes.Pbkdf2(passphrase, salt, Iterations, HashAlgorithmName.SHA256, KeyLength);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[TagLength];
        try
        {
            using var aes = new AesGcm(key, TagLength);
            aes.Encrypt(nonce, plaintext, ciphertext, tag, Magic);
            using var output = new MemoryStream(Magic.Length + SaltLength + NonceLength + TagLength + ciphertext.Length);
            output.Write(Magic);
            output.Write(salt);
            output.Write(nonce);
            output.Write(tag);
            output.Write(ciphertext);
            return output.ToArray();
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    public static byte[] Decrypt(byte[] package, string passphrase)
    {
        ValidatePassphrase(passphrase);
        var headerLength = Magic.Length + SaltLength + NonceLength + TagLength;
        if (package.Length < headerLength || package.Length > MaxBackupBytes + headerLength || !package.AsSpan(0, Magic.Length).SequenceEqual(Magic))
            throw new InvalidDataException("This file is not a supported encrypted RefineryLab backup.");

        var offset = Magic.Length;
        var salt = package.AsSpan(offset, SaltLength); offset += SaltLength;
        var nonce = package.AsSpan(offset, NonceLength); offset += NonceLength;
        var tag = package.AsSpan(offset, TagLength); offset += TagLength;
        var ciphertext = package.AsSpan(offset);
        var key = Rfc2898DeriveBytes.Pbkdf2(passphrase, salt, Iterations, HashAlgorithmName.SHA256, KeyLength);
        var plaintext = new byte[ciphertext.Length];
        try
        {
            using var aes = new AesGcm(key, TagLength);
            aes.Decrypt(nonce, ciphertext, tag, plaintext, Magic);
            return plaintext;
        }
        catch (CryptographicException ex)
        {
            CryptographicOperations.ZeroMemory(plaintext);
            throw new CryptographicException("The passphrase is incorrect or the encrypted backup has been changed or damaged.", ex);
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    public static void ValidatePassphrase(string passphrase)
    {
        if (string.IsNullOrWhiteSpace(passphrase) || passphrase.Length < 12)
            throw new ArgumentException("Use a passphrase with at least 12 characters.", nameof(passphrase));
    }
}

