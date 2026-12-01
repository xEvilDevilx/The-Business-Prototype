using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Configuration;
using System.Data;
using System.Data.Common;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

using BP.Database.Base.Constants;
using BP.Database.Base.Delegates;
using BP.Database.Base.Enums;
using BP.Database.Interfaces;
using BP.Database.Properties;
using BP.SDK.Log;

namespace BP.Database
{
    /// <summary>
    /// Implements Database Manager functionality
    /// 
    /// 2018/09/09 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    /// <remarks>
    /// NOT thread-safe: holds a single <see cref="IDatabase"/> with one connection/transaction.
    /// </remarks>
    public class DatabaseManager : IDatabaseManager
    {
        #region Variables

        private const string _batchSeparatorPattern =
            @"^(/\*.\*/)?\s*GO\s*(/\*.*\*/)?\s*(--.*)?$";

        private static readonly Regex _batchSeparatorRegex =
            new Regex(_batchSeparatorPattern, RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>Flag for IDisposable pattern</summary>
        private bool _disposed;
        /// <summary>DB connection string</summary>
        private string _connectionString;
        /// <summary>Database functionality</summary>
        private IDatabase _database;

        #endregion

        #region Properties

        /// <summary>Object of the Base functionality of the Database</summary>
        public IDatabase DatabaseBase
        {
            get { return _database; }
            private set { _database = value; }
        }

        /// <summary>DB connection string</summary>
        public string ConnectionString
        {
            get { return _connectionString; }
            private set { _connectionString = value; }
        }

        #endregion

        #region Events

        /// <summary>Database Event Handler</summary>
        public event DatabaseEventHandler DatabaseEvent;

        #endregion

        #region Constructors

        /// <summary>
        /// Constructor
        /// </summary>
        public DatabaseManager() : this(ReadConnectionStringFromConfigSafe())
        {
        }

        /// <summary>
        /// Constructor
        /// </summary>
        /// <param name="connectionString">The Connection string</param>
        public DatabaseManager(string connectionString)
        {
            Logger.Log.Debug("DatabaseManager. Ctr. Enter");

            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("Connection string is empty.", nameof(connectionString));

            try
            {
                _connectionString = connectionString;
                _database = new Database(_connectionString);

                var sqlServerExists = _database.CheckSqlServerExists();
                if (!sqlServerExists)
                {
                    SendEvent(_database.DBState, null);
                    (_database as IDisposable)?.Dispose();
                    _database = null;
                }
            }
            catch (Exception ex)
            {
                Logger.Log.Error("DatabaseManager. Ctr. ", ex);
                (_database as IDisposable)?.Dispose();
                _database = null;
                throw;
            }

            Logger.Log.Debug("DatabaseManager. Ctr. Exit");
        }

        #endregion

        #region Methods

        #region IDisposable implementation

        /// <summary>
        /// Implements IDisposable interface
        /// </summary>
        public void Dispose()
        {
            Logger.Log.Debug("DatabaseManager. Dispose. Enter");

            Dispose(true);
            GC.SuppressFinalize(this);

            Logger.Log.Debug("DatabaseManager. Dispose. Exit");
        }

        /// <summary>
        /// Implements IDisposable interface
        /// </summary>
        /// <param name="disposing">Flag shows is need dispose or not need</param>
        protected virtual void Dispose(bool disposing)
        {
            Logger.Log.Debug("DatabaseManager. Dispose(bool). Enter");

            if (_disposed)
                return;

            if (disposing)
            {
                try
                {
                    (_database as IDisposable)?.Dispose();
                }
                catch (Exception ex)
                {
                    Logger.Log.Warn("DatabaseManager. Dispose. Database dispose failed: " + ex.Message);
                }
                finally
                {
                    _database = null;
                }
            }

            _disposed = true;

            Logger.Log.Debug("DatabaseManager. Dispose(bool). Exit");
        }

        #endregion

        #region Execute

        /// <summary>
        /// Use for Execute Non Query with some queries in a string with some GO commands
        /// </summary>
        /// <param name="sqlQuery">Sql Query</param>
        /// <param name="cmdType">Sql command type</param>
        /// <param name="parameters">Sql Parameters</param>
        public void ExecuteNonQuery(string sqlQuery, CommandType cmdType, DbParameter[] parameters)
        {
            Logger.Log.Debug("DatabaseManager. ExecuteNonQuery. Enter");

            ExecuteCore(
                sqlQuery,
                cmdType,
                parameters,
                (query, type, prms) => { _database.ExecuteNonQuery(query, type, prms); return (object)null; },
                "DatabaseManager. ExecuteNonQuery");

            Logger.Log.Debug("DatabaseManager. ExecuteNonQuery. Exit");
        }

        /// <summary>
        /// Use for Execute Scalar with some queries in a string with some GO commands
        /// </summary>
        /// <param name="sqlQuery">Sql Query</param>
        /// <param name="cmdType">Sql command type</param>
        /// <param name="parameters">Sql Parameters</param>
        public object ExecuteScalar(string sqlQuery, CommandType cmdType, DbParameter[] parameters)
        {
            Logger.Log.Debug("DatabaseManager. ExecuteScalar. Enter");

            var result = ExecuteCore(
                sqlQuery,
                cmdType,
                parameters,
                (query, type, prms) => _database.ExecuteScalar(query, type, prms),
                "DatabaseManager. ExecuteScalar");

            Logger.Log.Debug("DatabaseManager. ExecuteScalar. Exit");
            return result;
        }

        /// <summary>
        /// Use for Execute Query
        /// </summary>
        /// <typeparam name="T">Type of returning object</typeparam>
        /// <param name="sqlQuery">Sql Query</param>
        /// <param name="cmdType">Sql Command Type</param>
        /// <param name="parameters">Sql Parameters</param>
        /// <param name="populator">Populator method link</param>
        /// <returns>T type object</returns>
        public T Execute<T>(string sqlQuery, CommandType cmdType, DbParameter[] parameters, Populator<T> populator)
        {
            Logger.Log.Debug("DatabaseManager. Execute. Enter");

            if (populator == null)
                throw new ArgumentNullException(nameof(populator));

            ThrowIfDisposed();

            try
            {
                OpenConnectionSafe();
                var obj = _database.Execute<T>(sqlQuery, cmdType, parameters, populator);

                Logger.Log.Debug("DatabaseManager. Execute. Exit");
                return obj;
            }
            catch (Exception ex)
            {
                Logger.Log.Error("DatabaseManager. Execute.", ex);
                SendEvent(DBStateTypes.ExecuteFailed, ex);
                throw;
            }
            finally
            {
                CloseConnectionSafe();
            }
        }

        /// <summary>
        /// Use for Execute List Query
        /// </summary>
        /// <typeparam name="T">Type of returning object</typeparam>
        /// <param name="sqlQuery">Sql Query</param>
        /// <param name="cmdType">Sql Command Type</param>
        /// <param name="parameters">Sql Parameters</param>
        /// <param name="populator">Populator method link</param>
        /// <returns>T type object</returns>
        public List<T> ExecuteList<T>(string sqlQuery, CommandType cmdType, DbParameter[] parameters,
            Populator<T> populator) where T : new()
        {
            Logger.Log.Debug("DatabaseManager. ExecuteList. Enter");

            if (populator == null)
                throw new ArgumentNullException(nameof(populator));

            ThrowIfDisposed();

            try
            {
                OpenConnectionSafe();
                var obj = _database.ExecuteList<T>(sqlQuery, cmdType, parameters, populator);

                Logger.Log.Debug("DatabaseManager. ExecuteList. Exit");
                return obj;
            }
            catch (Exception ex)
            {
                Logger.Log.Error("DatabaseManager. ExecuteList.", ex);
                SendEvent(DBStateTypes.ExecuteFailed, ex);
                throw;
            }
            finally
            {
                CloseConnectionSafe();
            }
        }

        #endregion

        #region Execute with Transaction

        /// <summary>
        /// Use for Execute Non Query with some queries in a string with some GO commands
        /// </summary>
        /// <param name="sqlQuery">Sql Query</param>
        /// <param name="cmdType">Sql command type</param>
        /// <param name="parameters">Sql Parameters</param>
        public void ExecuteNonQueryTransaction(string sqlQuery, CommandType cmdType, DbParameter[] parameters)
        {
            Logger.Log.Debug("DatabaseManager. ExecuteNonQueryTransaction. Enter");

            ExecuteTransactionCore(
                sqlQuery,
                cmdType,
                parameters,
                (query, type, prms) => { _database.ExecuteNonQuery(query, type, prms); return (object)null; },
                "DatabaseManager. ExecuteNonQueryTransaction");

            Logger.Log.Debug("DatabaseManager. ExecuteNonQueryTransaction. Exit");
        }

        /// <summary>
        /// Use for Execute Scalar with some queries in a string with some GO commands
        /// </summary>
        /// <param name="sqlQuery">Sql Query</param>
        /// <param name="cmdType">Sql command type</param>
        /// <param name="parameters">Sql Parameters</param>
        public object ExecuteScalarTransaction(string sqlQuery, CommandType cmdType, DbParameter[] parameters)
        {
            Logger.Log.Debug("DatabaseManager. ExecuteScalarTransaction. Enter");

            var result = ExecuteTransactionCore(
                sqlQuery,
                cmdType,
                parameters,
                (query, type, prms) => _database.ExecuteScalar(query, type, prms),
                "DatabaseManager. ExecuteScalarTransaction");

            Logger.Log.Debug("DatabaseManager. ExecuteScalarTransaction. Exit");
            return result;
        }

        /// <summary>
        /// Use for Execute Query
        /// </summary>
        /// <typeparam name="T">Type of returning object</typeparam>
        /// <param name="sqlQuery">Sql Query</param>
        /// <param name="cmdType">Sql Command Type</param>
        /// <param name="parameters">Sql Parameters</param>
        /// <param name="populator">Populator method link</param>
        /// <returns>T type object</returns>
        public T ExecuteTransaction<T>(string sqlQuery, CommandType cmdType, DbParameter[] parameters, Populator<T> populator)
        {
            Logger.Log.Debug("DatabaseManager. ExecuteTransaction. Enter");

            if (populator == null)
                throw new ArgumentNullException(nameof(populator));

            ThrowIfDisposed();

            try
            {
                OpenConnectionSafe();
                _database.BeginTransaction();
                var obj = _database.Execute<T>(sqlQuery, cmdType, parameters, populator);
                _database.Commit();

                Logger.Log.Debug("DatabaseManager. ExecuteTransaction. Exit");
                return obj;
            }
            catch (Exception ex)
            {
                Logger.Log.Error("DatabaseManager. ExecuteTransaction.", ex);
                SendEvent(DBStateTypes.ExecuteFailed, ex);
                RollbackSafe();
                throw;
            }
            finally
            {
                CloseConnectionSafe();
            }
        }

        /// <summary>
        /// Use for Execute List Query
        /// </summary>
        /// <typeparam name="T">Type of returning object</typeparam>
        /// <param name="sqlQuery">Sql Query</param>
        /// <param name="cmdType">Sql Command Type</param>
        /// <param name="parameters">Sql Parameters</param>
        /// <param name="populator">Populator method link</param>
        /// <returns>T type object</returns>
        public List<T> ExecuteListTransaction<T>(string sqlQuery, CommandType cmdType, DbParameter[] parameters,
            Populator<T> populator) where T : new()
        {
            Logger.Log.Debug("DatabaseManager. ExecuteListTransaction. Enter");

            if (populator == null)
                throw new ArgumentNullException(nameof(populator));

            ThrowIfDisposed();

            try
            {
                OpenConnectionSafe();
                _database.BeginTransaction();
                var obj = _database.ExecuteList<T>(sqlQuery, cmdType, parameters, populator);
                _database.Commit();

                Logger.Log.Debug("DatabaseManager. ExecuteListTransaction. Exit");
                return obj;
            }
            catch (Exception ex)
            {
                Logger.Log.Error("DatabaseManager. ExecuteListTransaction.", ex);
                SendEvent(DBStateTypes.ExecuteFailed, ex);
                RollbackSafe();
                throw;
            }
            finally
            {
                CloseConnectionSafe();
            }
        }

        #endregion

        #region Helpers

        private object ExecuteCore(string sqlQuery, CommandType cmdType, DbParameter[] parameters,
            Func<string, CommandType, DbParameter[], object> executor, string logPrefix)
        {
            ThrowIfDisposed();

            if (string.IsNullOrWhiteSpace(sqlQuery))
                throw new ArgumentException("Sql query is empty.", nameof(sqlQuery));

            if (executor == null)
                throw new ArgumentNullException(nameof(executor));

            try
            {
                OpenConnectionSafe();

                object result = null;

                switch (cmdType)
                {
                    case CommandType.StoredProcedure:
                    case CommandType.TableDirect:
                        result = executor(sqlQuery, cmdType, parameters);
                        break;
                    case CommandType.Text:
                        foreach (var part in GetSqlParts(sqlQuery))
                            result = executor(part, cmdType, parameters);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(cmdType), cmdType, "Unsupported command type.");
                }

                return result;
            }
            catch (Exception ex)
            {
                Logger.Log.Error(logPrefix + ".", ex);
                SendEvent(DBStateTypes.ExecuteFailed, ex);
                throw;
            }
            finally
            {
                CloseConnectionSafe();
            }
        }

        private object ExecuteTransactionCore(string sqlQuery, CommandType cmdType, DbParameter[] parameters,
            Func<string, CommandType, DbParameter[], object> executor, string logPrefix)
        {
            ThrowIfDisposed();

            if (string.IsNullOrWhiteSpace(sqlQuery))
                throw new ArgumentException("Sql query is empty.", nameof(sqlQuery));

            if (executor == null)
                throw new ArgumentNullException(nameof(executor));

            try
            {
                OpenConnectionSafe();
                _database.BeginTransaction();

                object result = null;

                switch (cmdType)
                {
                    case CommandType.StoredProcedure:
                    case CommandType.TableDirect:
                        result = executor(sqlQuery, cmdType, parameters);
                        break;
                    case CommandType.Text:
                        foreach (var part in GetSqlParts(sqlQuery))
                            result = executor(part, cmdType, parameters);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(cmdType), cmdType, "Unsupported command type.");
                }

                _database.Commit();
                return result;
            }
            catch (Exception ex)
            {
                Logger.Log.Error(logPrefix + ".", ex);
                SendEvent(DBStateTypes.ExecuteFailed, ex);
                RollbackSafe();
                throw;
            }
            finally
            {
                CloseConnectionSafe();
            }
        }

        private void OpenConnectionSafe()
        {
            try
            {
                _database.OpenConnection(_connectionString);
            }
            catch (Exception ex)
            {
                Logger.Log.Error("DatabaseManager. OpenConnectionSafe. Failed to open connection.", ex);
                throw;
            }
        }

        private void CloseConnectionSafe()
        {
            try
            {
                _database?.CloseConnection();
            }
            catch (Exception ex)
            {
                Logger.Log.Warn("DatabaseManager. CloseConnectionSafe. Failed to close connection: " + ex.Message);
            }
        }

        private void RollbackSafe()
        {
            try
            {
                _database?.Rollback();
            }
            catch (Exception ex)
            {
                Logger.Log.Warn("DatabaseManager. RollbackSafe. Failed to rollback transaction: " + ex.Message);
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(DatabaseManager));

            if (_database == null)
                throw new InvalidOperationException("Database is not initialized.");
        }

        /// <summary>
        /// Use for split sql query and get sql parts
        /// </summary>
        /// <param name="sql">Sql query</param>
        private IEnumerable<string> GetSqlParts(string sql)
        {
            using (var sr = new StringReader(sql))
            {
                var sb = new StringBuilder();
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (!_batchSeparatorRegex.IsMatch(line))
                        sb.AppendLine(line);
                    else
                    {
                        var part = sb.ToString();
                        if (!string.IsNullOrEmpty(part))
                            yield return part;
                        sb.Clear();
                    }
                }

                var lastPart = sb.ToString();
                if (!string.IsNullOrEmpty(lastPart))
                    yield return lastPart;
            }
        }

        /// <summary>
        /// Use for Send Event to all subscribers
        /// </summary>
        /// <param name="dbState">DB State</param>
        /// <param name="detailsObject">Object for transfer details into event</param>
        private void SendEvent(DBStateTypes dbState, object detailsObject)
        {
            var handler = DatabaseEvent;
            if (handler == null)
                return;

            try
            {
                handler(dbState, detailsObject);
            }
            catch (Exception ex)
            {
                Logger.Log.Error("DatabaseManager. SendEvent. Subscriber threw an exception.", ex);
            }
        }

        /// <summary>
        /// Use for Read Connection String From Config file
        /// </summary>
        private static string ReadConnectionStringFromConfigSafe()
        {
            Logger.Log.Debug("DatabaseManager. ReadConnectionStringFromConfig. Enter");

            var config = (NameValueCollection)ConfigurationManager.GetSection(DatabaseConfigConstants.DBConfigSection);
            if (config == null)
            {
                var message = string.Format(Resource.NoDBSection, DatabaseConfigConstants.DBConfigSection);
                Logger.Log.WarnFormat("DatabaseManager. ReadConnectionStringFromConfig. {0}", message);
                throw new ConfigurationErrorsException(message);
            }

            var sqlServerNameStr = config[DatabaseConfigConstants.DBSqlServerNameConfigTag];
            var dbNameStr = config[DatabaseConfigConstants.DBNameConfigTag];
            var windowsAuthStr = config[DatabaseConfigConstants.DBWindowsAuthConfigTag];
            var dbUserNameStr = config[DatabaseConfigConstants.DBUserNameConfigTag];
            var dbUserPasswordStr = config[DatabaseConfigConstants.DBUserPasswordConfigTag];
            var connectionTypeStr = config[DatabaseConfigConstants.DBConnectionTypeConfigTag];

            var isWindowsAuth = windowsAuthStr == "1";

            byte connectionTypeByte;
            if (!byte.TryParse(connectionTypeStr, out connectionTypeByte))
            {
                var message = string.Format(
                    "Invalid DB connection type value '{0}' in section '{1}'.",
                    connectionTypeStr, DatabaseConfigConstants.DBConfigSection);
                Logger.Log.Error("DatabaseManager. ReadConnectionStringFromConfig. " + message);
                throw new ConfigurationErrorsException(message);
            }

            var connectionType = (ConnectionTypes)connectionTypeByte;
            var connectionString = DatabaseUtils.CreateConnectionString(
                sqlServerNameStr, dbNameStr, isWindowsAuth,
                dbUserNameStr, dbUserPasswordStr, connectionType);

            Logger.Log.Debug("DatabaseManager. ReadConnectionStringFromConfig. Exit");
            return connectionString;
        }

        #endregion

        #endregion
    }
}