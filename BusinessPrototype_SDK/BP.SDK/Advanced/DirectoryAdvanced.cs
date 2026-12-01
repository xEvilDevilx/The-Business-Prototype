using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

using BP.SDK.Log;

namespace BP.SDK.Advanced
{
    /// <summary>
    /// Implements Directory Advanced functionality
    /// 
    /// 2018/10/10 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    /// <remarks>
    /// ACL APIs (<see cref="DirectorySecurity"/>) are Windows-only.
    /// On .NET Core add the <c>System.IO.FileSystem.AccessControl</c> package.
    /// </remarks>
    public static class DirectoryAdvanced
    {
        /// <summary>
        /// Use for Create Directory with Full Access
        /// </summary>
        /// <param name="path">Path of the directory</param>
        /// <returns>Directory info of the created (or existing) directory.</returns>
        public static DirectoryInfo CreateDirectoryFullAcess(string path)
        {
            Logger.Log.Debug("DirectoryAdvanced. CreateDirectoryFullAcess. Enter");

            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Directory path is empty.", nameof(path));

            try
            {
                var securityRules = BuildFullControlDirectorySecurity();
                DirectoryInfo di = Directory.CreateDirectory(path, securityRules);

                try
                {
                    di.SetAccessControl(securityRules);
                }
                catch (Exception ex)
                {
                    Logger.Log.Warn("DirectoryAdvanced. CreateDirectoryFullAcess. Failed to apply ACL to '" + path + "': " + ex.Message);
                }

                Logger.Log.Debug("DirectoryAdvanced. CreateDirectoryFullAcess. Exit");
                return di;
            }
            catch (PlatformNotSupportedException ex)
            {
                Logger.Log.Error("DirectoryAdvanced. CreateDirectoryFullAcess. ACL APIs are not supported on this platform.", ex);
                throw;
            }
            catch (UnauthorizedAccessException ex)
            {
                Logger.Log.Error("DirectoryAdvanced. CreateDirectoryFullAcess. Access denied for '" + path + "'.", ex);
                throw;
            }
            catch (Exception ex)
            {
                Logger.Log.Error("DirectoryAdvanced. CreateDirectoryFullAcess. Failed to create directory '" + path + "'.", ex);
                throw;
            }
        }

        private static DirectorySecurity BuildFullControlDirectorySecurity()
        {
            var securityRules = new DirectorySecurity();
            var everyone = new SecurityIdentifier(WellKnownSidType.WorldSid, null);
            securityRules.AddAccessRule(new FileSystemAccessRule(everyone,
                FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None,
                AccessControlType.Allow));

            return securityRules;
        }
    }
}