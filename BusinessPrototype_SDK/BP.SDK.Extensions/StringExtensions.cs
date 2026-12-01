using System;
using System.Security;

using BP.SDK.Log;

namespace BP.SDK.Extensions
{
    /// <summary>
    /// Implements String Extensions functionality
    /// 
    /// 2018/10/06 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    public static class StringExtension
    {
        /// <summary>
        /// Use for Convert to a SecureString
        /// </summary>
        /// <param name="password">Password string</param>
        /// <returns>A read-only <see cref="SecureString"/> with the same characters.</returns>
        public static SecureString ConvertToSecureString(this string password)
        {
            Logger.Log.Debug("StringExtension. ConvertToSecureString. Enter");

            if (password == null)
                throw new ArgumentNullException(nameof(password));

            if (password.Length == 0)
                throw new ArgumentException("Password string is empty.", nameof(password));

            var securePassword = new SecureString();

            foreach (char c in password)
                securePassword.AppendChar(c);

            securePassword.MakeReadOnly();

            Logger.Log.Debug("StringExtension. ConvertToSecureString. Exit");
            return securePassword;
        }
    }
}