using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;

using BP.Database.Base.Delegates;
using BP.Database.Base.Enums;
using BP.Database.Interfaces;
using BP.SDK.Log;

namespace BP.Database
{
    /// <summary>
    /// Implements Database operations functionality
    /// 
    /// 2018/02/01 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    /// <remarks>
    /// Provider-agnostic implementation of <see cref="IDatabase"/> based on <see cref="DbProviderFactory"/>.
    /// NOT thread-safe: holds a single connection/transaction.
    /// </remarks>
    internal sealed class Database : IDatabase
    {
        #region Variables

        private const int _commandTimeoutSeconds = 0;

        private readonly DbProviderFactory _factory;
        private readonly string _connectionString;

        private DbConnection _connection;
        private DbTransaction _transaction;
        private bool _disposed;

        #endregion

        #region Properties

        /// <summary>Database State Type object</summary>
        public DBStateTypes DBState { get; private set; }

        #endregion

        #region Constructors

        /// <summary>
        /// Constructor
        /// </summary>
        /// <param name="connectionString">The Connection string</param>
        /// <param name="factory">
        /// ADO.NET provider factory. If <c>null</c>, <see cref="System.Data.SqlClient.SqlClientFactory.Instance"/> is used.
        /// </param>
        public Database(string connectionString, DbProviderFactory factory = null)
        {
            Logger.Log.Debug("Database. Ctr. Enter");

            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("Connection string is empty.", nameof(connectionString));

            _connectionString = connectionString;
            _factory = factory ?? System.Data.SqlClient.SqlClientFactory.Instance;
            _connection = _factory.CreateConnection();

            if (_connection == null)
                throw new InvalidOperationException("DbProviderFactory did not create a connection.");

            _connection.ConnectionString = _connectionString;

            Logger.Log.Debug("Database. Ctr. Exit");
        }

        #endregion

        #region Methods

        /// <summary>
        /// Use for Check Sql Server exists
        /// </summary>
        public bool CheckSqlServerExists()
        {
            Logger.Log.Debug("Database. CheckSqlServerExists. Enter");

            if (_connection == null)
            {
                DBState = DBStateTypes.SqlServerNotInstalled;
                Logger.Log.Warn("Database. CheckSqlServerExists. MS Sql Server does not exists!");
                return false;
            }

            try
            {
                // Ensure the server is reachable; open/close is a real connectivity check.
                if (_connection.State != ConnectionState.Open)
                {
                    _connection.Open();
                    _connection.Close();
                }

                Logger.Log.Debug("Database. CheckSqlServerExists. Exit");
                return true;
            }
            catch (DbException ex)
            {
                DBState = DBStateTypes.SqlServerNotInstalled;
                Logger.Log.Error("Database. CheckSqlServerExists. Server is not reachable.", ex);
                return false;
            }
            catch (InvalidOperationException ex)
            {
                DBState = DBStateTypes.SqlServerNotInstalled;
                Logger.Log.Error("Database. CheckSqlServerExists. Invalid connection state.", ex);
                return false;
            }
        }

        /// <summary>
        /// Use for Check Database exists
        /// </summary>
        /// <param name="dbName">The Database name</param>
        public bool CheckDBExists(string dbName)
        {
            Logger.Log.Debug("Database. CheckDBExists. Enter");

            if (string.IsNullOrWhiteSpace(dbName))
                throw new ArgumentException("Database name is empty.", nameof(dbName));

            bool result;
            try
            {
                if (_connection == null)
                    throw new InvalidOperationException("DbConnection is not initialized.");

                var tmpConnectionStr = BuildTempConnectionString(_connection.ConnectionString);

                using (var tmpConn = _factory.CreateConnection())
                {
                    if (tmpConn == null)
                        throw new InvalidOperationException("DbProviderFactory did not create a connection.");

                    tmpConn.ConnectionString = tmpConnectionStr;

                    using (var sqlCmd = _factory.CreateCommand())
                    {
                        if (sqlCmd == null)
                            throw new InvalidOperationException("DbProviderFactory did not create a command.");

                        sqlCmd.Connection = tmpConn;
                        sqlCmd.CommandText =
                            "SELECT database_id FROM sys.databases WHERE Name = @dbName";

                        var p = sqlCmd.CreateParameter();
                        p.ParameterName = "@dbName";
                        p.DbType = DbType.String;
                        p.Size = 128;
                        p.Value = dbName;
                        sqlCmd.Parameters.Add(p);

                        tmpConn.Open();
                        var resultObj = sqlCmd.ExecuteScalar();

                        int databaseId = 0;
                        if (resultObj != null && resultObj != DBNull.Value)
                            int.TryParse(resultObj.ToString(), out databaseId);

                        result = databaseId > 0;
                    }
                }
            }
            catch (DbException ex)
            {
                Logger.Log.Error("Database. CheckDBExists. Db error while checking database existence.", ex);
                result = false;
            }
            catch (InvalidOperationException ex)
            {
                Logger.Log.Error("Database. CheckDBExists. Invalid state while checking database existence.", ex);
                result = false;
            }
            catch (Exception ex)
            {
                Logger.Log.Error("Database. CheckDBExists. Unexpected error.", ex);
                result = false;
            }

            if (!result)
                DBState = DBStateTypes.DatabaseNotExists;

            Logger.Log.Debug("Database. CheckDBExists. Exit");
            return result;
        }

        /// <summary>
        /// Use for Check Table Exists
        /// </summary>
        /// <param name="tableName">Name of the table</param>
        public bool CheckTableExists(string tableName)
        {
            Logger.Log.Debug("Database. CheckTableExists. Enter");

            if (string.IsNullOrWhiteSpace(tableName))
                throw new ArgumentException("Table name is empty.", nameof(tableName));

            bool result;
            try
            {
                const string sqlQuery =
                    "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES " +
                    "WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME = @tableName";

                using (var connection = _factory.CreateConnection())
                {
                    if (connection == null)
                        throw new InvalidOperationException("DbProviderFactory did not create a connection.");

                    connection.ConnectionString = _connectionString;

                    using (var sqlCmd = _factory.CreateCommand())
                    {
                        if (sqlCmd == null)
                            throw new InvalidOperationException("DbProviderFactory did not create a command.");

                        sqlCmd.Connection = connection;
                        sqlCmd.CommandText = sqlQuery;

                        var p = sqlCmd.CreateParameter();
                        p.ParameterName = "@tableName";
                        p.DbType = DbType.String;
                        p.Size = 128;
                        p.Value = tableName;
                        sqlCmd.Parameters.Add(p);

                        connection.Open();
                        var resultObj = sqlCmd.ExecuteScalar();

                        int tableCount = 0;
                        if (resultObj != null && resultObj != DBNull.Value)
                            int.TryParse(resultObj.ToString(), out tableCount);

                        result = tableCount > 0;
                    }
                }
            }
            catch (DbException ex)
            {
                Logger.Log.Error("Database. CheckTableExists. Db error while checking table existence.", ex);
                result = false;
            }
            catch (InvalidOperationException ex)
            {
                Logger.Log.Error("Database. CheckTableExists. Invalid state while checking table existence.", ex);
                result = false;
            }
            catch (Exception ex)
            {
                Logger.Log.Error("Database. CheckTableExists. Unexpected error.", ex);
                result = false;
            }

            Logger.Log.Debug("Database. CheckTableExists. Exit");
            return result;
        }

        /// <summary>
        /// Use for Open connection
        /// </summary>
        public void OpenConnection()
        {
            Logger.Log.Debug("Database. OpenConnection. Enter");

            ThrowIfDisposed();

            try
            {
                if (_connection == null)
                    throw new InvalidOperationException("DbConnection is not initialized.");

                if (_connection.State != ConnectionState.Open)
                    _connection.Open();
            }
            catch (DbException ex)
            {
                Logger.Log.Error("Database. OpenConnection. Failed to open connection.", ex);
                throw;
            }
            catch (InvalidOperationException ex)
            {
                Logger.Log.Error("Database. OpenConnection. Invalid connection state.", ex);
                throw;
            }

            Logger.Log.Debug("Database. OpenConnection. Exit");
        }

        /// <summary>
        /// Use for Open connection
        /// </summary>
        /// <param name="connectionString">Connection string</param>
        public void OpenConnection(string connectionString)
        {
            Logger.Log.Debug("Database. OpenConnection. Enter");

            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("Connection string is empty.", nameof(connectionString));

            ThrowIfDisposed();

            try
            {
                // Dispose previous connection to avoid leaking it.
                _connection?.Dispose();

                _connection = _factory.CreateConnection();
                if (_connection == null)
                    throw new InvalidOperationException("DbProviderFactory did not create a connection.");

                _connection.ConnectionString = connectionString;
                _connection.Open();
            }
            catch (DbException ex)
            {
                Logger.Log.Error("Database. OpenConnection(string). Failed to open connection.", ex);
                throw;
            }
            catch (InvalidOperationException ex)
            {
                Logger.Log.Error("Database. OpenConnection(string). Invalid connection state.", ex);
                throw;
            }

            Logger.Log.Debug("Database. OpenConnection. Exit");
        }

        /// <summary>
        /// Use for Close connection
        /// </summary>
        public void CloseConnection()
        {
            Logger.Log.Debug("Database. CloseConnection. Enter");

            try
            {
                if (_connection != null && _connection.State != ConnectionState.Closed)
                    _connection.Close();
            }
            catch (DbException ex)
            {
                Logger.Log.Error("Database. CloseConnection. Failed to close connection.", ex);
                throw;
            }

            Logger.Log.Debug("Database. CloseConnection. Exit");
        }

        /// <summary>
        /// Use for start Begin Transaction actions
        /// </summary>
        public void BeginTransaction()
        {
            Logger.Log.Debug("Database. BeginTransaction. Enter");

            ThrowIfDisposed();

            if (_transaction != null)
                throw new InvalidOperationException("Transaction is already in progress.");

            try
            {
                if (_connection == null)
                    throw new InvalidOperationException("DbConnection is not initialized.");

                if (_connection.State != ConnectionState.Open)
                    throw new InvalidOperationException("Connection must be open before starting a transaction.");

                _transaction = _connection.BeginTransaction();
            }
            catch (DbException ex)
            {
                Logger.Log.Error("Database. BeginTransaction. Failed to begin transaction.", ex);
                throw;
            }
            catch (InvalidOperationException ex)
            {
                Logger.Log.Error("Database. BeginTransaction. Invalid state.", ex);
                throw;
            }

            Logger.Log.Debug("Database. BeginTransaction. Exit");
        }

        /// <summary>
        /// Use for Commit transaction
        /// </summary>
        public void Commit()
        {
            Logger.Log.Debug("Database. Commit. Enter");

            if (_transaction == null)
                throw new InvalidOperationException("There is no active transaction to commit.");

            try
            {
                _transaction.Commit();
            }
            catch (DbException ex)
            {
                Logger.Log.Error("Database. Commit. Failed to commit transaction.", ex);
                throw;
            }
            catch (InvalidOperationException ex)
            {
                Logger.Log.Error("Database. Commit. Invalid transaction state.", ex);
                throw;
            }
            finally
            {
                try { _transaction.Dispose(); }
                catch (Exception ex) { Logger.Log.Warn("Database. Commit. Dispose failed: " + ex.Message); }
                _transaction = null;
            }

            Logger.Log.Debug("Database. Commit. Exit");
        }

        /// <summary>
        /// Use for RollBack transaction
        /// </summary>
        public void Rollback()
        {
            Logger.Log.Debug("Database. Rollback. Enter");

            if (_transaction == null)
                throw new InvalidOperationException("There is no active transaction to rollback.");

            try
            {
                _transaction.Rollback();
            }
            catch (DbException ex)
            {
                Logger.Log.Error("Database. Rollback. Failed to rollback transaction.", ex);
                throw;
            }
            catch (InvalidOperationException ex)
            {
                Logger.Log.Error("Database. Rollback. Invalid transaction state.", ex);
                throw;
            }
            finally
            {
                try { _transaction.Dispose(); }
                catch (Exception ex) { Logger.Log.Warn("Database. Rollback. Dispose failed: " + ex.Message); }
                _transaction = null;
            }

            Logger.Log.Debug("Database. Rollback. Exit");
        }

        /// <summary>
        /// Use for Execute Non Query sql
        /// </summary>
        /// <param name="sql">Sql query</param>
        /// <param name="cmdType">Sql command type</param>
        /// <param name="parameters">Sql Parameters</param>
        public int ExecuteNonQuery(string sql, CommandType cmdType, DbParameter[] parameters)
        {
            Logger.Log.Debug("Database. ExecuteNonQuery. Enter");

            ThrowIfDisposed();

            try
            {
                using (var command = CreateCommand(sql, cmdType, parameters))
                {
                    var affected = command.ExecuteNonQuery();
                    Logger.Log.Debug("Database. ExecuteNonQuery. Exit");
                    return affected;
                }
            }
            catch (DbException ex)
            {
                Logger.Log.Error("Database. ExecuteNonQuery. Db error while executing sql query.", ex);
                throw;
            }
            catch (InvalidOperationException ex)
            {
                Logger.Log.Error("Database. ExecuteNonQuery. Invalid state while executing sql query.", ex);
                throw;
            }
        }

        /// <summary>
        /// Use for Execute Scalar sql
        /// </summary>
        /// <param name="sql">Sql query</param>
        /// <param name="cmdType">Sql command type</param>
        /// <param name="parameters">Sql Parameters</param>
        public object ExecuteScalar(string sql, CommandType cmdType, DbParameter[] parameters)
        {
            Logger.Log.Debug("Database. ExecuteScalar. Enter");

            ThrowIfDisposed();

            try
            {
                using (var command = CreateCommand(sql, cmdType, parameters))
                {
                    var result = command.ExecuteScalar();
                    Logger.Log.Debug("Database. ExecuteScalar. Exit");
                    return result;
                }
            }
            catch (DbException ex)
            {
                Logger.Log.Error("Database. ExecuteScalar. Db error while executing sql query.", ex);
                throw;
            }
            catch (InvalidOperationException ex)
            {
                Logger.Log.Error("Database. ExecuteScalar. Invalid state while executing sql query.", ex);
                throw;
            }
        }

        /// <summary>
        /// Use for Execute sql query
        /// </summary>
        /// <typeparam name="T">Type of returning object</typeparam>
        /// <param name="sql">Sql query</param>
        /// <param name="cmdType">Sql Command Type</param>
        /// <param name="parameters">Sql Parameters</param>
        /// <param name="populator">Populator method link</param>
        /// <returns>T type object</returns>
        public T Execute<T>(string sql, CommandType cmdType, DbParameter[] parameters, Populator<T> populator)
        {
            Logger.Log.Debug("Database. Execute. Enter");

            if (populator == null)
                throw new ArgumentNullException(nameof(populator));

            ThrowIfDisposed();

            try
            {
                using (var command = CreateCommand(sql, cmdType, parameters))
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                        throw new InvalidOperationException("No rows returned by the query.");

                    var result = populator(reader);
                    Logger.Log.Debug("Database. Execute. Exit");
                    return result;
                }
            }
            catch (DbException ex)
            {
                Logger.Log.Error("Database. Execute. Db error while executing sql query.", ex);
                throw;
            }
            catch (InvalidOperationException ex)
            {
                Logger.Log.Error("Database. Execute. Invalid state while executing sql query.", ex);
                throw;
            }
        }

        /// <summary>
        /// Use for Execute sql query to List
        /// </summary>
        /// <typeparam name="T">Type of returning object</typeparam>
        /// <param name="sql">Sql query</param>
        /// <param name="cmdType">Sql Command Type</param>
        /// <param name="parameters">Sql Parameters</param>
        /// <param name="populator">Populator method link</param>
        /// <returns>T type object</returns>
        public List<T> ExecuteList<T>(string sql, CommandType cmdType, DbParameter[] parameters,
            Populator<T> populator) where T : new()
        {
            Logger.Log.Debug("Database. ExecuteList. Enter");

            if (populator == null)
                throw new ArgumentNullException(nameof(populator));

            ThrowIfDisposed();

            var result = new List<T>();

            try
            {
                using (var command = CreateCommand(sql, cmdType, parameters))
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                        result.Add(populator(reader));
                }
            }
            catch (DbException ex)
            {
                Logger.Log.Error("Database. ExecuteList. Db error while executing sql query.", ex);
                throw;
            }
            catch (InvalidOperationException ex)
            {
                Logger.Log.Error("Database. ExecuteList. Invalid state while executing sql query.", ex);
                throw;
            }

            Logger.Log.Debug("Database. ExecuteList. Exit");
            return result;
        }

        #endregion

        #region Helpers

        private DbCommand CreateCommand(string sql, CommandType cmdType, DbParameter[] parameters)
        {
            if (string.IsNullOrWhiteSpace(sql))
                throw new ArgumentException("Sql query is empty.", nameof(sql));

            if (_connection == null)
                throw new InvalidOperationException("DbConnection is not initialized.");

            var command = _factory.CreateCommand();
            if (command == null)
                throw new InvalidOperationException("DbProviderFactory did not create a command.");

            command.Connection = _connection;
            command.CommandText = sql;
            command.CommandType = cmdType;
            command.Transaction = _transaction;
            command.CommandTimeout = _commandTimeoutSeconds;

            if (parameters != null && parameters.Length > 0)
                command.Parameters.AddRange(parameters);

            return command;
        }

        /// <summary>
        /// Builds a connection string for the same server but without a specific database,
        /// used to query <c>sys.databases</c>.
        /// </summary>
        private static string BuildTempConnectionString(string connectionString)
        {
            var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };

            // Try common keys first; otherwise the provider default database is used.
            builder.Remove("Initial Catalog");
            builder.Remove("Database");

            return builder.ConnectionString;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(Database));
        }

        #endregion

        #region IDisposable

        public void Dispose()
        {
            if (_disposed)
                return;

            if (_transaction != null)
            {
                try
                {
                    _transaction.Rollback();
                }
                catch (DbException ex)
                {
                    Logger.Log.Warn("Database. Dispose. Transaction rollback on dispose failed: " + ex.Message);
                }
                catch (InvalidOperationException ex)
                {
                    Logger.Log.Warn("Database. Dispose. Invalid transaction state on dispose: " + ex.Message);
                }
                catch (Exception ex)
                {
                    Logger.Log.Warn("Database. Dispose. Unexpected error during rollback: " + ex.Message);
                }
                finally
                {
                    try { _transaction.Dispose(); }
                    catch (Exception ex) { Logger.Log.Warn("Database. Dispose. Transaction dispose failed: " + ex.Message); }
                    _transaction = null;
                }
            }

            try
            {
                _connection?.Dispose();
            }
            catch (Exception ex)
            {
                Logger.Log.Warn("Database. Dispose. Connection dispose failed: " + ex.Message);
            }
            finally
            {
                _connection = null;
                _disposed = true;
            }

            GC.SuppressFinalize(this);
        }

        #endregion
    }
}