using System;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;

using BP.SDK.Log;

namespace BP.SDK.Extensions
{
    /// <summary>
    /// Implements SecureString Extensions functionality
    /// 
    /// 2018/11/04 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    public static class SecureStringExtensions
    {
        /// <summary>
        /// Use for convert SecureString object to Hash string
        /// </summary>
        /// <param name="secureString">Secure String</param>
        /// <returns>Base64-encoded SHA-256 hash of the SecureString content.</returns>
        public static string SecureStringToHash(this SecureString secureString)
        {
            Logger.Log.Debug("SecureStringExtensions. SecureStringToHash. Enter");

            if (secureString == null)
                throw new ArgumentNullException(nameof(secureString));

            // The unmanaged buffer contains a null terminator, so its length in bytes
            // is (Length + 1) * sizeof(char)
            var buffer = new byte[(secureString.Length + 1) * 2];
            IntPtr ptr = IntPtr.Zero;

            try
            {
                ptr = Marshal.SecureStringToGlobalAllocUnicode(secureString);
                Marshal.Copy(ptr, buffer, 0, buffer.Length);

                using (var sha256 = SHA256.Create())
                {
                    byte[] hash = sha256.ComputeHash(buffer);
                    var hashStr = Convert.ToBase64String(hash);

                    Logger.Log.Debug("SecureStringExtensions. SecureStringToHash. Exit");
                    return hashStr;
                }
            }
            catch (ObjectDisposedException ex)
            {
                Logger.Log.Error("SecureStringExtensions. SecureStringToHash. SecureString is disposed.", ex);
                throw;
            }
            catch (Exception ex)
            {
                Logger.Log.Error("SecureStringExtensions. SecureStringToHash. Failed to hash SecureString.", ex);
                throw;
            }
            finally
            {
                Array.Clear(buffer, 0, buffer.Length);

                if (ptr != IntPtr.Zero)
                    Marshal.ZeroFreeGlobalAllocUnicode(ptr);
            }
        }
    }
}