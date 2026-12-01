using System;
using System.Security.Cryptography;
using System.Text.Json;

using BP.SDK.Interfaces.Serialize;
using BP.SDK.Log;

namespace BP.SDK.Serialize
{
    /// <summary>
    /// Presents Encipher Functionality
    /// 
    /// 2017/07/13 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    public class Encipher : IEncipher
    {
        #region Variables

        /// <summary>Encryption Key</summary>
        private readonly byte[] _keyBytes;

        #endregion

        #region Constructors

        /// <summary>
        /// Constructor
        /// </summary>
        /// <param name="keyBytes">Key material (must not be null or empty).</param>
        public Encipher(byte[] keyBytes)
        {
            if (keyBytes == null || keyBytes.Length < 1)
                throw new ArgumentNullException(nameof(keyBytes), "Parameter \"keyBytes\" is null or empty");

            // Copy to prevent external mutation of the key
            _keyBytes = (byte[])keyBytes.Clone();
        }

        #endregion

        #region Methods

        /// <summary>
        /// Use for Encode object
        /// </summary>
        /// <param name="obj">Object for encode</param>
        /// <returns>Base64 encoded string, or <see cref="string.Empty"/> if <paramref name="obj"/> is null.</returns>
        public string Encode(object obj)
        {
            if (obj == null)
            {
                Logger.Log.Warn("Encipher. Encode. Parameter \"obj\" is null.");
                return string.Empty;
            }

            try
            {
                var serialized = Serialize(obj);
                if (serialized == null)
                    return null;

                var encrypted = Encrypt(serialized);
                return Convert.ToBase64String(encrypted);
            }
            catch (CryptographicException ex)
            {
                Logger.Log.Error("Encipher. Encode. Cryptographic error.", ex);
                return null;
            }
            catch (Exception ex)
            {
                Logger.Log.Error("Encipher. Encode. Unexpected error.", ex);
                return null;
            }
        }

        /// <summary>
        /// Use for Decode object
        /// </summary>
        /// <param name="encodedString">Base64 encoded string.</param>
        /// <returns>Decoded object (<see cref="JsonElement"/>), or <c>null</c> on failure.</returns>
        public object Decode(string encodedString)
        {
            if (string.IsNullOrEmpty(encodedString))
            {
                Logger.Log.Warn("Encipher. Decode. Parameter \"encodedString\" is null or empty.");
                return null;
            }

            try
            {
                var encrypted = Convert.FromBase64String(encodedString);
                var serialized = Decrypt(encrypted);
                return Deserialize(serialized);
            }
            catch (FormatException ex)
            {
                Logger.Log.Error("Encipher. Decode. Invalid Base64 payload.", ex);
                return null;
            }
            catch (CryptographicException ex)
            {
                Logger.Log.Error("Encipher. Decode. Cryptographic error.", ex);
                return null;
            }
            catch (JsonException ex)
            {
                Logger.Log.Error("Encipher. Decode. JSON deserialization failed.", ex);
                return null;
            }
            catch (Exception ex)
            {
                Logger.Log.Error("Encipher. Decode. Unexpected error.", ex);
                return null;
            }
        }

        /// <summary>
        /// Use for Decode object into a concrete type.
        /// </summary>
        /// <typeparam name="T">Target type.</typeparam>
        /// <param name="encodedString">Base64 encoded string.</param>
        /// <returns>Decoded <typeparamref name="T"/> object, or <c>default</c> on failure.</returns>
        public T Decode<T>(string encodedString)
        {
            if (string.IsNullOrEmpty(encodedString))
            {
                Logger.Log.Warn("Encipher. Decode<T>. Parameter \"encodedString\" is null or empty.");
                return default(T);
            }

            try
            {
                var encrypted = Convert.FromBase64String(encodedString);
                var serialized = Decrypt(encrypted);
                return Deserialize<T>(serialized);
            }
            catch (FormatException ex)
            {
                Logger.Log.Error("Encipher. Decode<T>. Invalid Base64 payload.", ex);
                return default(T);
            }
            catch (CryptographicException ex)
            {
                Logger.Log.Error("Encipher. Decode<T>. Cryptographic error.", ex);
                return default(T);
            }
            catch (JsonException ex)
            {
                Logger.Log.Error("Encipher. Decode<T>. JSON deserialization failed.", ex);
                return default(T);
            }
            catch (Exception ex)
            {
                Logger.Log.Error("Encipher. Decode<T>. Unexpected error.", ex);
                return default(T);
            }
        }

        /// <summary>
        /// Use for convert Hex-code string to Bytes Array
        /// </summary>
        /// <param name="hex">Hex-code string</param>
        /// <returns>Converted bytes array, or <c>null</c> on invalid input.</returns>
        public byte[] HexStringToByteArray(string hex)
        {
            if (string.IsNullOrEmpty(hex))
            {
                Logger.Log.Warn("Encipher. HexStringToByteArray. Parameter \"hex\" is null or empty.");
                return null;
            }

            if ((hex.Length & 1) != 0)
            {
                Logger.Log.Error("Encipher. HexStringToByteArray. Hex string has an odd length.");
                return null;
            }

            var result = new byte[hex.Length / 2];
            for (int i = 0; i < result.Length; i++)
            {
                int hi = HexValue(hex[i * 2]);
                int lo = HexValue(hex[i * 2 + 1]);
                if (hi < 0 || lo < 0)
                {
                    Logger.Log.Error("Encipher. HexStringToByteArray. Invalid hex character.");
                    return null;
                }

                result[i] = (byte)((hi << 4) | lo);
            }

            return result;
        }

        /// <summary>
        /// Use for convert Bytes Array to Hex-code string
        /// </summary>
        /// <param name="bytesArray">Bytes array</param>
        /// <returns>Converted Hex-code string, or <see cref="string.Empty"/> if <paramref name="bytesArray"/> is null.</returns>
        public string ByteArrayToHexString(byte[] bytesArray)
        {
            if (bytesArray == null)
            {
                Logger.Log.Warn("Encipher. ByteArrayToHexString. Parameter \"bytesArray\" is null.");
                return string.Empty;
            }

            const string hexDigits = "0123456789ABCDEF";
            var chars = new char[bytesArray.Length * 2];

            for (int i = 0; i < bytesArray.Length; i++)
            {
                chars[i * 2] = hexDigits[bytesArray[i] >> 4];
                chars[i * 2 + 1] = hexDigits[bytesArray[i] & 0x0F];
            }

            return new string(chars);
        }

        /// <summary>
        /// Use for serialize object to bytes array (UTF8 JSON).
        /// </summary>
        /// <param name="t">Object.</param>
        /// <returns>Serialized bytes array, or <c>null</c> on failure.</returns>
        public byte[] Serialize<T>(T t)
        {
            if (t == null)
            {
                Logger.Log.Warn("Encipher. Serialize. Parameter \"t\" is null.");
                return null;
            }

            try
            {
                return JsonSerializer.SerializeToUtf8Bytes(t);
            }
            catch (NotSupportedException ex)
            {
                Logger.Log.Error("Encipher. Serialize. Type is not supported by JSON serializer.", ex);
                return null;
            }
            catch (JsonException ex)
            {
                Logger.Log.Error("Encipher. Serialize. JSON serialization failed.", ex);
                return null;
            }
            catch (Exception ex)
            {
                Logger.Log.Error("Encipher. Serialize. Unexpected error.", ex);
                return null;
            }
        }

        /// <summary>
        /// Use for Deserialize object from bytes array (UTF8 JSON).
        /// </summary>
        /// <param name="bytesArray">Bytes array.</param>
        /// <returns>Deserialized object (<see cref="JsonElement"/>), or <c>null</c> on failure.</returns>
        public object Deserialize(byte[] bytesArray)
        {
            if (bytesArray == null || bytesArray.Length == 0)
            {
                Logger.Log.Warn("Encipher. Deserialize. Parameter \"bytesArray\" is null or empty.");
                return null;
            }

            try
            {
                var reader = new Utf8JsonReader(new ReadOnlySpan<byte>(bytesArray));
                return JsonSerializer.Deserialize<object>(ref reader);
            }
            catch (JsonException ex)
            {
                Logger.Log.Error("Encipher. Deserialize. JSON deserialization failed.", ex);
                return null;
            }
            catch (NotSupportedException ex)
            {
                Logger.Log.Error("Encipher. Deserialize. Type is not supported by JSON serializer.", ex);
                return null;
            }
        }

        /// <summary>
        /// Use for Deserialize object from bytes array into a concrete type.
        /// </summary>
        /// <typeparam name="T">Target type.</typeparam>
        /// <param name="bytesArray">Bytes array.</param>
        /// <returns>Deserialized <typeparamref name="T"/> object, or <c>default</c> on failure.</returns>
        public T Deserialize<T>(byte[] bytesArray)
        {
            if (bytesArray == null || bytesArray.Length == 0)
            {
                Logger.Log.Warn("Encipher. Deserialize<T>. Parameter \"bytesArray\" is null or empty.");
                return default(T);
            }

            try
            {
                var reader = new Utf8JsonReader(new ReadOnlySpan<byte>(bytesArray));
                return JsonSerializer.Deserialize<T>(ref reader);
            }
            catch (JsonException ex)
            {
                Logger.Log.Error("Encipher. Deserialize<T>. JSON deserialization failed.", ex);
                return default(T);
            }
            catch (NotSupportedException ex)
            {
                Logger.Log.Error("Encipher. Deserialize<T>. Type is not supported by JSON serializer.", ex);
                return default(T);
            }
        }

        #endregion

        #region AES helpers

        private byte[] Encrypt(byte[] plaintext)
        {
            using (var aes = Aes.Create())
            {
                aes.Key = DeriveKey();
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.GenerateIV();

                using (var encryptor = aes.CreateEncryptor())
                {
                    var ciphertext = encryptor.TransformFinalBlock(plaintext, 0, plaintext.Length);
                    var result = new byte[aes.IV.Length + ciphertext.Length];
                    Buffer.BlockCopy(aes.IV, 0, result, 0, aes.IV.Length);
                    Buffer.BlockCopy(ciphertext, 0, result, aes.IV.Length, ciphertext.Length);
                    return result;
                }
            }
        }

        private byte[] Decrypt(byte[] ivAndCiphertext)
        {
            using (var aes = Aes.Create())
            {
                aes.Key = DeriveKey();
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;

                int ivLength = aes.BlockSize / 8;
                if (ivAndCiphertext.Length < ivLength)
                    throw new CryptographicException("Payload is too short to contain an IV.");

                var iv = new byte[ivLength];
                Buffer.BlockCopy(ivAndCiphertext, 0, iv, 0, ivLength);
                aes.IV = iv;

                using (var decryptor = aes.CreateDecryptor())
                {
                    return decryptor.TransformFinalBlock(
                        ivAndCiphertext, ivLength, ivAndCiphertext.Length - ivLength);
                }
            }
        }

        private byte[] DeriveKey()
        {
            using (var sha = SHA256.Create())
                return sha.ComputeHash(_keyBytes);
        }

        private static int HexValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            return -1;
        }

        #endregion
    }
}