using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace SkiHotel
{
    public static class SecurityHelper
    {
        private const string EncryptedPrefix = "ENC:";
        private const string MasterSecret = "SkiHotel-2026-Enterprise-AES256-Key-v1";
        private static readonly byte[] AesKey;
        private static readonly byte[] HmacKey;

        static SecurityHelper()
        {
            using (SHA256 sha = SHA256.Create())
            {
                AesKey = sha.ComputeHash(Encoding.UTF8.GetBytes(MasterSecret + "|AES"));
                HmacKey = sha.ComputeHash(Encoding.UTF8.GetBytes(MasterSecret + "|HMAC"));
            }
        }

        public static string HashPassword(string password)
        {
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password ?? ""));
                StringBuilder builder = new StringBuilder();
                foreach (byte b in bytes)
                {
                    builder.Append(b.ToString("x2"));
                }
                return builder.ToString();
            }
        }

        public static string NormalizePhoneForHash(string rawPhone)
        {
            if (string.IsNullOrWhiteSpace(rawPhone)) return "";
            string digits = new string(rawPhone.Where(char.IsDigit).ToArray());
            if (string.IsNullOrEmpty(digits)) return "";
            if (digits.StartsWith("0") && digits.Length == 10)
            {
                digits = "38" + digits;
            }
            return digits;
        }

        public static string ComputePhoneHash(string rawPhone)
        {
            string normalized = NormalizePhoneForHash(rawPhone);
            if (string.IsNullOrEmpty(normalized)) return "";

            using (HMACSHA256 hmac = new HMACSHA256(HmacKey))
            {
                byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(normalized));
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash)
                {
                    sb.Append(b.ToString("x2"));
                }
                return sb.ToString();
            }
        }

        public static string Encrypt(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return plainText ?? "";
            if (plainText.StartsWith(EncryptedPrefix, StringComparison.Ordinal)) return plainText;

            byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
            byte[] iv;
            byte[] cipherBytes;

            using (Aes aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = AesKey;
                aes.GenerateIV();
                iv = aes.IV;

                using (MemoryStream ms = new MemoryStream())
                using (ICryptoTransform encryptor = aes.CreateEncryptor(aes.Key, iv))
                using (CryptoStream cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
                {
                    cs.Write(plainBytes, 0, plainBytes.Length);
                    cs.FlushFinalBlock();
                    cipherBytes = ms.ToArray();
                }
            }

            byte[] macInput = new byte[iv.Length + cipherBytes.Length];
            Buffer.BlockCopy(iv, 0, macInput, 0, iv.Length);
            Buffer.BlockCopy(cipherBytes, 0, macInput, iv.Length, cipherBytes.Length);

            byte[] macBytes;
            using (HMACSHA256 hmac = new HMACSHA256(HmacKey))
            {
                macBytes = hmac.ComputeHash(macInput);
            }

            return EncryptedPrefix
                + Convert.ToBase64String(iv) + ":"
                + Convert.ToBase64String(cipherBytes) + ":"
                + Convert.ToBase64String(macBytes);
        }

        public static string Decrypt(string storedValue)
        {
            if (string.IsNullOrEmpty(storedValue)) return storedValue ?? "";
            if (!storedValue.StartsWith(EncryptedPrefix, StringComparison.Ordinal)) return storedValue;

            try
            {
                string payload = storedValue.Substring(EncryptedPrefix.Length);
                string[] parts = payload.Split(':');
                if (parts.Length != 3) return storedValue;

                byte[] iv = Convert.FromBase64String(parts[0]);
                byte[] cipherBytes = Convert.FromBase64String(parts[1]);
                byte[] actualMac = Convert.FromBase64String(parts[2]);

                byte[] macInput = new byte[iv.Length + cipherBytes.Length];
                Buffer.BlockCopy(iv, 0, macInput, 0, iv.Length);
                Buffer.BlockCopy(cipherBytes, 0, macInput, iv.Length, cipherBytes.Length);

                byte[] expectedMac;
                using (HMACSHA256 hmac = new HMACSHA256(HmacKey))
                {
                    expectedMac = hmac.ComputeHash(macInput);
                }

                if (!FixedTimeEquals(actualMac, expectedMac)) return storedValue;

                using (Aes aes = Aes.Create())
                {
                    aes.KeySize = 256;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = AesKey;
                    aes.IV = iv;

                    using (MemoryStream ms = new MemoryStream())
                    using (ICryptoTransform decryptor = aes.CreateDecryptor(aes.Key, iv))
                    using (CryptoStream cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Write))
                    {
                        cs.Write(cipherBytes, 0, cipherBytes.Length);
                        cs.FlushFinalBlock();
                        return Encoding.UTF8.GetString(ms.ToArray());
                    }
                }
            }
            catch
            {
                return storedValue;
            }
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }
    }
}