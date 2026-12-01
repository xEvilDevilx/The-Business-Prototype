using System;

using BP.Database;
using BP.Database.Base;
using BP.DataLayer.Databases.Base.Enums;
using BP.SDK.Log;

namespace BP.DataLayer.Databases.Base
{
    /// <summary>
    /// Presents Connection Settings data
    /// 
    /// 2018/10/17 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    public class ConnectionSettingsExt : ConnectionSettings
    {
        /// <summary>
        /// Database Type
        /// </summary>
        public DatabaseTypes DatabaseType { get; set; }

        /// <summary>
        /// Connection String
        /// </summary>
        public string ConnectionString
        {
            get { return CreateConnectionString(); }
        }

        /// <summary>
        /// Use for Create a Connection String
        /// </summary>
        private string CreateConnectionString()
        {
            Logger.Log.Debug("ConnectionSettingsExt. CreateConnectionString. Enter");

            var sqlServerName = SqlServerName;
            var dbName = DatabaseName;
            var windowsAuth = WindowsAuth;
            var dbUserName = DatabaseUserName;
            var dbUserPassword = DatabaseUserPassword;
            var connectionType = ConnectionType;

            if (string.IsNullOrEmpty(sqlServerName))
                throw new ArgumentNullException(nameof(SqlServerName), "SqlServerName must be set.");

            if (string.IsNullOrEmpty(dbName))
                throw new ArgumentNullException(nameof(DatabaseName), "DatabaseName must be set.");

            if (!windowsAuth && string.IsNullOrEmpty(dbUserName))
                throw new ArgumentNullException(nameof(DatabaseUserName), "SQL Server Authentication is enabled, so DatabaseUserName is required.");

            if (!windowsAuth && string.IsNullOrEmpty(dbUserPassword))
                throw new ArgumentNullException(nameof(DatabaseUserPassword), "SQL Server Authentication is enabled, so DatabaseUserPassword is required.");

            var connectionString = DatabaseUtils.CreateConnectionString(
                sqlServerName,
                dbName,
                windowsAuth,
                windowsAuth ? string.Empty : dbUserName,
                windowsAuth ? string.Empty : dbUserPassword,
                connectionType);

            Logger.Log.Debug($"ConnectionSettingsExt. CreateConnectionString. Connection String created: [{MaskPassword(connectionString)}]");
            Logger.Log.Debug("ConnectionSettingsExt. CreateConnectionString. Exit");
            return connectionString;
        }

        /// <summary>
        /// Masks Password/Pwd values in a connection string for safe logging.
        /// </summary>
        private static string MaskPassword(string connectionString)
        {
            if (string.IsNullOrEmpty(connectionString))
                return connectionString;

            try
            {
                var builder = new System.Data.Common.DbConnectionStringBuilder
                {
                    ConnectionString = connectionString
                };

                foreach (var key in new[] { "Password", "Pwd" })
                {
                    if (builder.ContainsKey(key))
                        builder[key] = "***";
                }

                return builder.ConnectionString;
            }
            catch
            {
                return "<unprintable connection string>";
            }
        }
    }
}