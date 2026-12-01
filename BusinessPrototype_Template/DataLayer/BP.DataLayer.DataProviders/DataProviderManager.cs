using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;

using BP.Database;
using BP.Database.Interfaces;
using BP.DataLayer.Base;
using BP.DataLayer.Base.Enums;
using BP.DataLayer.Databases.Base;
using BP.DataLayer.Databases.Base.Enums;
using BP.DataLayer.Interfaces;
using BP.DataLayer.Tools;
using BP.SDK.Log;

namespace BP.DataLayer.DataProviders
{
    /// <summary>
    /// Implements functionality for common database queries
    /// 
    /// 2018/11/18 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    public class DataProviderManager : IDataProviderManager
    {
        #region Variables

        private bool _disposed;
        private readonly string _connectionString;
        private readonly IDatabaseManager _databaseManager;

        #endregion

        #region Constructors

        /// <summary>
        /// Constructor
        /// </summary>
        /// <param name="connectionSettings">Connection Settings object</param>
        public DataProviderManager(ConnectionSettingsExt connectionSettings)
        {
            Logger.Log.Debug("DataProviderManager. Ctr. Enter");

            if (connectionSettings == null)
                throw new ArgumentNullException(nameof(connectionSettings));

            _connectionString = connectionSettings.ConnectionString;
            _databaseManager = new DatabaseManager(_connectionString);

            Logger.Log.Debug("DataProviderManager. Ctr. Exit");
        }

        #endregion

        #region Methods

        #region IDisposable implementation

        /// <summary>
        /// Implements IDisposable interface
        /// </summary>
        public void Dispose()
        {
            Logger.Log.Debug("DataProviderManager. Dispose. Enter");

            Dispose(true);
            GC.SuppressFinalize(this);

            Logger.Log.Debug("DataProviderManager. Dispose. Exit");
        }

        /// <summary>
        /// Implements IDisposable interface
        /// </summary>
        /// <param name="disposing">Flag shows is need dispose or not need</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_disposed)
                return;

            if (disposing)
                _databaseManager?.Dispose();

            _disposed = true;
        }

        #endregion

        private void ValidateArguments<TObject, TPropertiesEnum>(string storedProcName, TObject tObj)
        {
            if (string.IsNullOrEmpty(storedProcName))
                throw new ArgumentException("Stored procedure name is empty.", nameof(storedProcName));

            if (tObj == null)
                throw new ArgumentNullException(nameof(tObj));

            if (!typeof(TPropertiesEnum).IsEnum)
                throw new ArgumentException("TPropertiesEnum must be an enumerated type.", nameof(TPropertiesEnum));
        }

        private DbParameter[] BuildParameters<TObject, TPropertiesEnum>(TObject tObj, TPropertiesEnum tPropertiesEnumType)
        {
            var input = SqlParameterTools.CreateSqlParameters(tObj, tPropertiesEnumType);
            var output = SqlParameterTools.CreateSqlParameters(new StoredProcedureResult { Result = 0, ErrorNumber = 0, ErrorMessage = string.Empty }, OperationKeyTypes.Update);
            var result = new DbParameter[input.Length + output.Length];
            Array.Copy(input, result, input.Length);
            Array.Copy(output, 0, result, input.Length, output.Length);
            return result;
        }

        private DatabaseQueryResult ToQueryResult(DbParameter[] parameters)
        {
            var spResult = SqlParameterTools.GetObjectFromSqlParameters<StoredProcedureResult>(parameters);
            return new DatabaseQueryResult((DatabaseQueryResultTypes)spResult.Result, spResult.ErrorMessage as string ?? string.Empty);
        }

        private DatabaseQueryResult<T> ToQueryResult<T>(DbParameter[] parameters, T value)
        {
            var spResult = SqlParameterTools.GetObjectFromSqlParameters<StoredProcedureResult>(parameters);
            return new DatabaseQueryResult<T>((DatabaseQueryResultTypes)spResult.Result, spResult.ErrorMessage as string ?? string.Empty, value);
        }

        public DatabaseQueryResult ExecuteNoneQuerySP<TObject, TPropertiesEnum>(string storedProcName, TObject tObj, TPropertiesEnum tPropertiesEnumType)
        {
            Logger.Log.Debug("DataProviderManager. ExecuteNoneQuerySP. Enter");

            ValidateArguments<TObject, TPropertiesEnum>(storedProcName, tObj);
            ThrowIfDisposed();

            var parameters = BuildParameters(tObj, tPropertiesEnumType);
            _databaseManager.ExecuteNonQueryTransaction(storedProcName, CommandType.StoredProcedure, parameters);

            var result = ToQueryResult(parameters);

            Logger.Log.Info($"DataProviderManager. ExecuteNoneQuerySP. Stored Proc: '{storedProcName}'. Result: {result.QueryResultType}");
            return result;
        }

        public DatabaseQueryResult<object> ExecuteScalarSP<TObject, TPropertiesEnum>(string storedProcName, TObject tObj, TPropertiesEnum tPropertiesEnumType)
        {
            Logger.Log.Debug("DataProviderManager. ExecuteScalarSP. Enter");

            ValidateArguments<TObject, TPropertiesEnum>(storedProcName, tObj);
            ThrowIfDisposed();

            var parameters = BuildParameters(tObj, tPropertiesEnumType);
            var resultObj = _databaseManager.ExecuteScalarTransaction(storedProcName, CommandType.StoredProcedure, parameters);
            var result = ToQueryResult(parameters, resultObj);

            Logger.Log.Info($"DataProviderManager. ExecuteScalarSP. Stored Proc: '{storedProcName}'. Result: {result.QueryResultType}");
            return result;
        }

        public DatabaseQueryResult<TReturn> ExecuteSP<TReturn, TObject, TPropertiesEnum>(string storedProcName, TObject tObj, TPropertiesEnum tPropertiesEnumType)
        {
            Logger.Log.Debug("DataProviderManager. ExecuteSP. Enter");

            ValidateArguments<TObject, TPropertiesEnum>(storedProcName, tObj);
            ThrowIfDisposed();

            var parameters = BuildParameters(tObj, tPropertiesEnumType);

            // TODO: restore execution once the populator is provided by the caller.
            // TReturn resultObj = _databaseManager.ExecuteTransaction<TReturn>(
            //     storedProcName, CommandType.StoredProcedure, parameters, populator);

            var resultObj = default(TReturn);
            var result = ToQueryResult(parameters, resultObj);

            Logger.Log.Info($"DataProviderManager. ExecuteSP. Stored Proc: '{storedProcName}'. Result: {result.QueryResultType}");
            return result;
        }

        public DatabaseQueryResult<List<TReturn>> ExecuteListSP<TReturn, TObject, TPropertiesEnum>(string storedProcName, TObject tObj, TPropertiesEnum tPropertiesEnumType)
        {
            Logger.Log.Debug("DataProviderManager. ExecuteListSP. Enter");

            ValidateArguments<TObject, TPropertiesEnum>(storedProcName, tObj);
            ThrowIfDisposed();

            // TODO: implement once the populator is provided by the caller
            throw new NotImplementedException($"ExecuteListSP is not implemented. Stored Proc: '{storedProcName}'.");
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(DataProviderManager));
        }

        #endregion
    }
}