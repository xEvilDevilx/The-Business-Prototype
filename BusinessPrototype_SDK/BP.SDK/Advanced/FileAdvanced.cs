using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

using BP.SDK.Log;

namespace BP.SDK.Advanced
{
    /// <summary>
    /// Implements File Advanced functionality
    /// 
    /// 2018/10/10 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    /// <remarks>
    /// ACL APIs (<see cref="FileSecurity"/>) are Windows-only.
    /// On .NET Core add the <c>System.IO.FileSystem.AccessControl</c> package.
    /// </remarks>
    public static class FileAdvanced
    {
        private const int _defaultBufferSize = 4096;

        /// <summary>
        /// Use for Create File with Full Access
        /// </summary>
        /// <param name="path">Path of the file</param>
        /// <returns>Stream of the created file. Caller owns the stream.</returns>
        public static FileStream CreateFileFullAcess(string path)
        {
            Logger.Log.Debug("FileAdvanced. CreateFileFullAcess. Enter");

            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("File path is empty.", nameof(path));

            try
            {
                var securityRules = BuildFullControlFileSecurity();
                FileStream fs = File.Create(path, _defaultBufferSize, FileOptions.Asynchronous, securityRules);

                Logger.Log.Debug("FileAdvanced. CreateFileFullAcess. Exit");
                return fs;
            }
            catch (PlatformNotSupportedException ex)
            {
                Logger.Log.Error("FileAdvanced. CreateFileFullAcess. ACL APIs are not supported on this platform.", ex);
                throw;
            }
            catch (UnauthorizedAccessException ex)
            {
                Logger.Log.Error("FileAdvanced. CreateFileFullAcess. Access denied for '" + path + "'.", ex);
                throw;
            }
            catch (DirectoryNotFoundException ex)
            {
                Logger.Log.Error("FileAdvanced. CreateFileFullAcess. Directory not found for '" + path + "'.", ex);
                throw;
            }
            catch (Exception ex)
            {
                Logger.Log.Error("FileAdvanced. CreateFileFullAcess. Failed to create file '" + path + "'.", ex);
                throw;
            }
        }

        private static FileSecurity BuildFullControlFileSecurity()
        {
            var securityRules = new FileSecurity();
            var everyone = new SecurityIdentifier(WellKnownSidType.WorldSid, null);
            securityRules.AddAccessRule(new FileSystemAccessRule(everyone,
                FileSystemRights.FullControl,
                AccessControlType.Allow));

            return securityRules;
        }
    }
}