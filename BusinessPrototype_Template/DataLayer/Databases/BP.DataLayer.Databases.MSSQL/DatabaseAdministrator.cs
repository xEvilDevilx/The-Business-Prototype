using System;
using System.Data;
using System.Data.Common;

using BP.Database;
using BP.DataLayer.Databases.Base;
using BP.DataLayer.Databases.Base.Enums;
using BP.DataLayer.Databases.Interfaces;
using BP.SDK.Log;

namespace BP.DataLayer.Databases.MSSQL
{
    /// <summary>
    /// Presents Base Database functionality interface for work with different databases (MSSQL, MySQL, etc)
    /// 
    /// 2018/10/08 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    public class DatabaseAdministrator : IBaseDatabase
    {
        #region Variables

        private readonly ISQLScriptsManager _sqlScriptsManager;

        private const string DefaultDatabaseName = "BPDB";
        private const string VersionTableName = "VERSION";
        private const string DbVersionKey = "DBVersion";
        private const string MasterDatabaseName = "master";

        #region SQL

        private const string DatabaseExistsSql = @"
            IF NOT EXISTS (SELECT [NAME] FROM SYS.DATABASES WHERE [NAME] = @dbName)
            BEGIN
                SELECT 0 as 'RESULT';
            END
            ELSE
            BEGIN
                SELECT 1 as 'RESULT';
            END";

        private const string CreateDatabaseSql = @"
            IF NOT EXISTS (SELECT [NAME] FROM SYS.DATABASES WHERE [NAME] = @dbName)
            BEGIN
                DECLARE @DataDir NVARCHAR(4000);
                SET @DataDir = @dataDir;

                DECLARE @CreateDBSql NVARCHAR(MAX);
                SELECT @CreateDBSql =
                    'CREATE DATABASE ' + QUOTENAME(@dbName) + '
                    ON
                    (NAME = ' + QUOTENAME(@dbName + '_dat') + ',
                        FILENAME = ''' + @DataDir + @dbName + '_dat.mdf'',
                        SIZE = 200,
                        MAXSIZE = UNLIMITED,
                        FILEGROWTH = 20%)
                    LOG ON
                    (NAME = ' + QUOTENAME(@dbName + '_log') + ',
                        FILENAME = ''' + @DataDir + @dbName + '_log.ldf'',
                        SIZE = 20MB,
                        MAXSIZE = 200MB,
                        FILEGROWTH = 5MB)';

                EXEC(@CreateDBSql);
            END";

        private const string DefaultDataDirSql = @"
            (SELECT SUBSTRING(physical_name, 1, CHARINDEX(N'master.mdf', LOWER(physical_name)) - 1)
                    FROM master.sys.master_files
                    WHERE database_id = 1 AND file_id = 1)";

        private const string CreateVersionTableSql = @"
            IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES
                WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = @tableName)
            BEGIN
              CREATE TABLE [dbo].[VERSION] (
                [KEY] [NVARCHAR](20) NOT NULL,
                [VALUE] [NVARCHAR](10) NOT NULL DEFAULT (''),
                CONSTRAINT [PK_VERSION] PRIMARY KEY CLUSTERED ([KEY] ASC)
              )
            END";

        private const string UpdateDatabaseVersionSql = @"
            UPDATE [dbo].[VERSION] SET [VALUE] = @value WHERE [KEY] = @key";

        #endregion

        #endregion

        #region Constructors

        /// <summary>
        /// Constructor
        /// </summary>
        public DatabaseAdministrator()
        {
            Logger.Log.Debug("DatabaseAdministrator. Ctr. Enter");

            _sqlScriptsManager = new SQLScriptsManager();

            Logger.Log.Debug("DatabaseAdministrator. Ctr. Exit");
        }

        #endregion

        #region Methods

        /// <summary>
        /// Use for Check a Database Exists
        /// </summary>
        /// <param name="connectionSettings">Connection Settings object</param>
        /// <returns></returns>
        public bool CheckDatabaseExists(ConnectionSettingsExt connectionSettings)
        {
            Logger.Log.Debug("DatabaseAdministrator. CheckDatabaseExists. Enter");

            if (connectionSettings == null)
                throw new ArgumentNullException(nameof(connectionSettings));

            var newDbName = string.IsNullOrEmpty(connectionSettings.DatabaseName) ? DefaultDatabaseName : connectionSettings.DatabaseName;

            ValidateSimpleIdentifier(newDbName, nameof(connectionSettings.DatabaseName));

            var originalDbName = connectionSettings.DatabaseName;

            try
            {
                connectionSettings.DatabaseName = MasterDatabaseName;
                var connectionString = CreateConnectionString(connectionSettings);
                using (var databaseManager = new DatabaseManager(connectionString))
                {
                    var parameters = new DbParameter[]
                    {
                        new System.Data.SqlClient.SqlParameter("@dbName", newDbName)
                    };

                    return databaseManager.Execute(DatabaseExistsSql, CommandType.Text, parameters, DatabaseExistsPopulator);
                }
            }
            finally
            {
                connectionSettings.DatabaseName = originalDbName;
            }
        }

        /// <summary>
        /// Use for Create a Connection String
        /// </summary>
        private string CreateConnectionString(ConnectionSettingsExt connectionSettings)
        {
            Logger.Log.Debug("DatabaseAdministrator. CreateConnectionString. Enter");

            if (connectionSettings == null)
                throw new ArgumentNullException(nameof(connectionSettings));

            if (string.IsNullOrEmpty(connectionSettings.SqlServerName))
                throw new ArgumentNullException(nameof(connectionSettings), "SqlServerName must be set.");

            if (!connectionSettings.WindowsAuth && string.IsNullOrEmpty(connectionSettings.DatabaseUserName))
                throw new ArgumentNullException(nameof(connectionSettings), "SQL Server Authentication is enabled, so DatabaseUserName is required.");

            if (!connectionSettings.WindowsAuth && string.IsNullOrEmpty(connectionSettings.DatabaseUserPassword))
                throw new ArgumentNullException(nameof(connectionSettings), "SQL Server Authentication is enabled, so DatabaseUserPassword is required.");

            var dbName = string.IsNullOrEmpty(connectionSettings.DatabaseName) ? DefaultDatabaseName : connectionSettings.DatabaseName;

            var windowsAuth = connectionSettings.WindowsAuth;

            var connectionString = DatabaseUtils.CreateConnectionString(
                connectionSettings.SqlServerName,
                dbName,
                windowsAuth,
                windowsAuth ? string.Empty : connectionSettings.DatabaseUserName,
                windowsAuth ? string.Empty : connectionSettings.DatabaseUserPassword,
                connectionSettings.ConnectionType);

            Logger.Log.Debug($"DatabaseAdministrator. CreateConnectionString. Connection String created: [{MaskPassword(connectionString)}]");
            Logger.Log.Debug("DatabaseAdministrator. CreateConnectionString. Exit");
            return connectionString;
        }

        /// <summary>
        /// Use for Create Database
        /// </summary>
        /// <param name="connectionSettings">Connection Settings object</param>
        public void CreateDatabase(ConnectionSettingsExt connectionSettings)
        {
            Logger.Log.Debug("DatabaseAdministrator. CreateDatabase. Enter");

            if (connectionSettings == null)
                throw new ArgumentNullException(nameof(connectionSettings));

            var newDbName = string.IsNullOrEmpty(connectionSettings.DatabaseName) ? DefaultDatabaseName : connectionSettings.DatabaseName;

            ValidateSimpleIdentifier(newDbName, nameof(connectionSettings.DatabaseName));

            var dataDir = string.IsNullOrEmpty(connectionSettings.DataDir) ? DefaultDataDirSql : connectionSettings.DataDir;
            var originalDbName = connectionSettings.DatabaseName;

            try
            {
                // ---- Step 1: create the database (connect to master) ----
                connectionSettings.DatabaseName = MasterDatabaseName;
                var masterConnectionString = CreateConnectionString(connectionSettings);
                using (var databaseManager = new DatabaseManager(masterConnectionString))
                {
                    var parameters = new DbParameter[]
                    {
                        new System.Data.SqlClient.SqlParameter("@dbName", newDbName),
                        new System.Data.SqlClient.SqlParameter("@dataDir", dataDir)
                    };

                    databaseManager.ExecuteNonQuery(CreateDatabaseSql, CommandType.Text, parameters);

                    if (!databaseManager.DatabaseBase.CheckDBExists(newDbName))
                        throw new InvalidOperationException($"Database with name '{newDbName}' wasn't created! Please check connection settings.");

                    Logger.Log.Info($"DatabaseAdministrator. CreateDatabase. The Database with name '{newDbName}' was created successful!");
                }

                // ---- Step 2: create VERSION table and seed the row ----
                connectionSettings.DatabaseName = newDbName;
                var dbConnectionString = CreateConnectionString(connectionSettings);
                using (var databaseManager = new DatabaseManager(dbConnectionString))
                {
                    var tableParams = new DbParameter[]
                    {
                        new System.Data.SqlClient.SqlParameter("@tableName", VersionTableName)
                    };
                    databaseManager.ExecuteNonQuery(CreateVersionTableSql, CommandType.Text, tableParams);

                    if (!databaseManager.DatabaseBase.CheckTableExists(VersionTableName))
                        throw new InvalidOperationException($"Table with name '{VersionTableName}' wasn't created in the {newDbName} database! Please check connection settings.");

                    Logger.Log.Info($"DatabaseAdministrator. CreateDatabase. The table with name '{VersionTableName}' in the {newDbName} database was created successful!");

                    const string insertRow = "INSERT INTO [dbo].[VERSION] ([KEY], [VALUE]) VALUES (@key, @value)";
                    var insertParams = new DbParameter[]
                    {
                        new System.Data.SqlClient.SqlParameter("@key", DbVersionKey),
                        new System.Data.SqlClient.SqlParameter("@value", "0")
                    };
                    databaseManager.ExecuteNonQuery(insertRow, CommandType.Text, insertParams);

                    Logger.Log.Info("DatabaseAdministrator. CreateDatabase. Operation complete.");
                }
            }
            finally
            {
                connectionSettings.DatabaseName = originalDbName;
            }

            Logger.Log.Debug("DatabaseAdministrator. CreateDatabase. Exit");
        }

        /// <summary>
        /// Use for Update Database
        /// </summary>
        /// <param name="connectionSettings">Connection Settings object</param>
        public void UpdateDatabase(ConnectionSettingsExt connectionSettings)
        {
            Logger.Log.Debug("DatabaseAdministrator. UpdateDatabase. Enter");

            if (connectionSettings == null)
                throw new ArgumentNullException(nameof(connectionSettings));

            var currentDbVersion = GetDatabaseVersion(connectionSettings);

            var scriptsFolder = GetSqlScriptsFolderName(connectionSettings.DatabaseType);
            var scriptNames = _sqlScriptsManager.GetScriptNames(scriptsFolder);
            if (scriptNames == null)
                throw new InvalidOperationException($"SQL script names collection is null for folder '{scriptsFolder}'.");

            var connectionString = DatabaseUtils.CreateConnectionString(
                connectionSettings.SqlServerName,
                connectionSettings.DatabaseName,
                connectionSettings.WindowsAuth,
                connectionSettings.WindowsAuth ? string.Empty : connectionSettings.DatabaseUserName,
                connectionSettings.WindowsAuth ? string.Empty : connectionSettings.DatabaseUserPassword,
                connectionSettings.ConnectionType);

            var nextVersion = currentDbVersion + 1;

            using (var databaseManager = new DatabaseManager(connectionString))
            {
                databaseManager.ExecuteNonQueryTransaction("BEGIN", CommandType.Text, null);

                databaseManager.DatabaseBase.OpenConnection();

                try
                {
                    databaseManager.DatabaseBase.BeginTransaction();

                    foreach (var scriptFullName in scriptNames)
                    {
                        if (!scriptFullName.Contains(nextVersion.ToString("D6")))
                            continue;

                        var sqlScript = _sqlScriptsManager.GetScript(scriptFullName);
                        databaseManager.DatabaseBase.ExecuteNonQuery(sqlScript, CommandType.Text, null);

                        nextVersion++;
                    }

                    var appliedVersion = nextVersion - 1;
                    if (appliedVersion > currentDbVersion)
                    {
                        var updateParams = new DbParameter[]
                        {
                            new System.Data.SqlClient.SqlParameter("@value", appliedVersion),
                            new System.Data.SqlClient.SqlParameter("@key", DbVersionKey)
                        };
                        databaseManager.DatabaseBase.ExecuteNonQuery(UpdateDatabaseVersionSql, CommandType.Text, updateParams);

                        Logger.Log.Info($"DatabaseAdministrator. UpdateDatabase. The Database was updated from version '{currentDbVersion}' to '{appliedVersion}'.");
                    }

                    databaseManager.DatabaseBase.Commit();
                }
                catch
                {
                    try { databaseManager.DatabaseBase.Rollback(); }
                    catch (Exception rbEx)
                    {
                        Logger.Log.Error("DatabaseAdministrator. UpdateDatabase. Rollback failed.", rbEx);
                    }
                    throw;
                }
                finally
                {
                    databaseManager.DatabaseBase.CloseConnection();
                }
            }

            Logger.Log.Debug("DatabaseAdministrator. UpdateDatabase. Exit");
        }

        /// <summary>
        /// Check Database Version and return true if need Update the Database
        /// </summary>
        /// <param name="connectionSettings">Connection Settings object</param>
        public bool IsNeedDatabaseUpdate(ConnectionSettingsExt connectionSettings)
        {
            Logger.Log.Debug("DatabaseAdministrator. IsNeedDatabaseUpdate. Enter");

            if (connectionSettings == null)
                throw new ArgumentNullException(nameof(connectionSettings));

            var scriptsFolder = GetSqlScriptsFolderName(connectionSettings.DatabaseType);
            var dbScripts = _sqlScriptsManager.GetScriptNames(scriptsFolder);
            if (dbScripts == null || dbScripts.Count == 0)
                return false;

            var lastName = _sqlScriptsManager.GetCleanScriptName(
                dbScripts[dbScripts.Count - 1], scriptsFolder);

            if (string.IsNullOrEmpty(lastName))
                throw new FormatException($"Last SQL script name has an empty version part in folder '{scriptsFolder}'.");

            int lastVersion;
            if (!int.TryParse(lastName, out lastVersion))
                throw new FormatException($"Cannot parse SQL script version '{lastName}' in folder '{scriptsFolder}'.");

            var currentDbVersion = GetDatabaseVersion(connectionSettings);
            return currentDbVersion < lastVersion;
        }

        /// <summary>
        /// Use for Get current Database Version
        /// </summary>
        /// <returns></returns>
        public int GetDatabaseVersion(ConnectionSettingsExt connectionSettings)
        {
            Logger.Log.Debug("DatabaseAdministrator. GetDatabaseVersion. Enter");

            if (connectionSettings == null)
                throw new ArgumentNullException(nameof(connectionSettings));

            var connectionString = DatabaseUtils.CreateConnectionString(
                connectionSettings.SqlServerName,
                connectionSettings.DatabaseName,
                connectionSettings.WindowsAuth,
                connectionSettings.WindowsAuth ? string.Empty : connectionSettings.DatabaseUserName,
                connectionSettings.WindowsAuth ? string.Empty : connectionSettings.DatabaseUserPassword,
                connectionSettings.ConnectionType);

            const string sqlQuery = "SELECT [VALUE] FROM [dbo].[VERSION] WHERE [KEY] = @key";

            using (var databaseManager = new DatabaseManager(connectionString))
            {
                var parameters = new DbParameter[]
                {
                    new System.Data.SqlClient.SqlParameter("@key", DbVersionKey)
                };

                var dbVersionStr = databaseManager.Execute<string>(sqlQuery, CommandType.Text, parameters, VersionPopulator);

                int result;
                if (string.IsNullOrEmpty(dbVersionStr) || !int.TryParse(dbVersionStr, out result))
                    throw new InvalidOperationException($"Database version '{dbVersionStr}' is empty or invalid.");

                Logger.Log.Info($"DatabaseAdministrator. GetDatabaseVersion. Current Version of the {connectionSettings.DatabaseName} database is '{dbVersionStr}'.");
                return result;
            }
        }

        /// <summary>
        /// Use for populate Version field
        /// </summary>
        private static string VersionPopulator(DbDataReader reader)
        {
            return reader.IsDBNull(reader.GetOrdinal("VALUE")) ? null : reader.GetString(reader.GetOrdinal("VALUE"));
        }

        /// <summary>
        /// Use for populate Database Exists field
        /// </summary>
        private static bool DatabaseExistsPopulator(DbDataReader reader)
        {
            return Convert.ToInt32(reader["RESULT"]) == 1;
        }

        #endregion

        #region Helpers

        private static string GetSqlScriptsFolderName(DatabaseTypes databaseType)
        {
            switch (databaseType)
            {
                case DatabaseTypes.Main:
                    return "MainDBSQL";
                case DatabaseTypes.Point:
                    return "PointDBSQL";
                case DatabaseTypes.WebSite:
                    return "WebSiteDBSQL";
                default:
                    throw new NotSupportedException($"Unsupported database type: {databaseType}.");
            }
        }

        /// <summary>
        /// Validates that an identifier contains only [A-Za-z0-9_].
        /// DDL does not allow parameters for identifiers, so this whitelist
        /// (combined with QUOTENAME server-side) prevents injection.
        /// </summary>
        private static void ValidateSimpleIdentifier(string value, string paramName)
        {
            if (string.IsNullOrEmpty(value))
                throw new ArgumentException("Identifier is empty.", paramName);

            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_';
                if (!ok)
                    throw new ArgumentException("Identifier may contain only [A-Za-z0-9_]: {value}", paramName);
            }
        }

        private static string MaskPassword(string connectionString)
        {
            if (string.IsNullOrEmpty(connectionString))
                return connectionString;

            try
            {
                var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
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

        #endregion
    }
}