using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;

using BP.Database;
using BP.Database.Interfaces;
using BP.DataLayer.Base;
using BP.DataLayer.Base.Enums;
using BP.DataLayer.BusinessObjects.Users;
using BP.DataLayer.Databases.Base;
using BP.DataLayer.Databases.Base.Enums;
using BP.DataLayer.Interfaces;
using BP.DataLayer.Tools;
using BP.SDK.Extensions;
using BP.SDK.Log;

namespace BP.DataLayer.DataProviders.Users
{
    /// <summary>
    /// Implements the User Right Data Provider functionality
    /// 
    /// 2018/11/13 - Created, IMasenko
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    public class UserRightDataProvider : IDataProvider<Right, RightParameters>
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
        public UserRightDataProvider(ConnectionSettingsExt connectionSettings)
        {
            Logger.Log.Debug("UserRightDataProvider. Ctr. Enter");

            if (connectionSettings == null)
                throw new ArgumentNullException(nameof(connectionSettings));

            _connectionString = connectionSettings.ConnectionString;
            _databaseManager = new DatabaseManager(_connectionString);

            Logger.Log.Debug("UserRightDataProvider. Ctr. Exit");
        }

        #endregion

        #region Methods

        #region IDisposable implementation

        /// <summary>
        /// Implements IDisposable interface
        /// </summary>
        public void Dispose()
        {
            Logger.Log.Debug("UserRightDataProvider. Dispose. Enter");

            Dispose(true);
            GC.SuppressFinalize(this);

            Logger.Log.Debug("UserRightDataProvider. Dispose. Exit");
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

        private DbParameter[] BuildParameters<TParams>(TParams parameters, OperationKeyTypes operation)
        {
            var input = SqlParameterTools.CreateSqlParameters(parameters, operation);
            var output = SqlParameterTools.CreateSqlParameters(new StoredProcedureResult { Result = 0, ErrorNumber = 0, ErrorMessage = string.Empty }, operation);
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

        /// <summary>
        /// Use for Add User Right to the table
        /// </summary>
        /// <param name="userRightParameters">User Right parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult Add(RightParameters userRightParameters)
        {
            Logger.Log.Debug("UserRightDataProvider. Add. Enter");

            if (userRightParameters == null)
                throw new ArgumentNullException(nameof(userRightParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userRightParameters, OperationKeyTypes.Add);
            _databaseManager.ExecuteNonQueryTransaction("PROC_ADDNEWUSERRIGHT", CommandType.StoredProcedure, parameters);

            var result = ToQueryResult(parameters);

            Logger.Log.Info($"UserRightDataProvider. Add. UserRight[RightName: '{userRightParameters.RightName}'] added. Result: {result.QueryResultType}");
            return result;
        }

        /// <summary>
        /// Use for Update the User Right in the table
        /// </summary>
        /// <param name="userRightParameters">User Right parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult Update(RightParameters userRightParameters)
        {
            Logger.Log.Debug("UserRightDataProvider. Update. Enter");

            if (userRightParameters == null)
                throw new ArgumentNullException(nameof(userRightParameters));

            if (userRightParameters.RightID == Guid.Empty)
                throw new ArgumentException("Update. User Right ID cannot be empty.", nameof(userRightParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userRightParameters, OperationKeyTypes.Update);
            _databaseManager.ExecuteNonQueryTransaction("PROC_UPDATEUSERRIGHT", CommandType.StoredProcedure, parameters);

            var result = ToQueryResult(parameters);

            Logger.Log.Info($"UserRightDataProvider. Update. User Right[RightName: '{userRightParameters.RightName}'] updated. Result: {result.QueryResultType}");
            return result;
        }

        /// <summary>
        /// Use for Get the User Right from table
        /// </summary>
        /// <param name="userRightParameters">User Right parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult<Right> Get(RightParameters userRightParameters)
        {
            Logger.Log.Debug("UserRightDataProvider. Get. Enter");

            if (userRightParameters == null)
                throw new ArgumentNullException(nameof(userRightParameters));

            if (userRightParameters.RightID == Guid.Empty)
                throw new ArgumentException("Get. User Right ID cannot be empty.", nameof(userRightParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userRightParameters, OperationKeyTypes.Get);
            var right = _databaseManager.ExecuteTransaction<Right>("PROC_GETUSERRIGHT", CommandType.StoredProcedure, parameters, UserRightPopulator);
            var result = ToQueryResult(parameters, right);

            Logger.Log.Info($"UserRightDataProvider. Get. User Right[RightName: '{userRightParameters.RightName}'] retrieved. Result: {result.QueryResultType}");
            return result;
        }

        /// <summary>
        /// Use for Populate a User Right object
        /// </summary>
        private static Right UserRightPopulator(DbDataReader reader)
        {
            return new Right
            {
                RightID = reader.GetDataType<Guid>("USERRIGHTID"),
                RightName = reader.GetDataType<string>("RIGHTNAME"),
                RightNameTranslation = reader.GetDataType<string>("USERRIGHTLOCALIZEID")
            };
        }

        /// <summary>
        /// Use for Get List of User Rights from the table
        /// </summary>
        /// <param name="userRightParameters">User Right parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult<List<Right>> GetList(RightParameters userRightParameters)
        {
            Logger.Log.Debug("UserRightDataProvider. GetList. Enter");

            if (userRightParameters == null)
                throw new ArgumentNullException(nameof(userRightParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userRightParameters, OperationKeyTypes.GetList);
            var rights = _databaseManager.ExecuteListTransaction<Right>("PROC_GETUSERRIGHTLIST", CommandType.StoredProcedure, parameters, UserRightPopulator);
            var result = ToQueryResult(parameters, rights);

            Logger.Log.Info($"UserRightDataProvider. GetList. Retrieved {rights?.Count ?? 0} user rights. Result: {result.QueryResultType}");
            return result;
        }

        /// <summary>
        /// Use for Delete a User Right from the table
        /// </summary>
        /// <param name="userRightParameters">User Right parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult Delete(RightParameters userRightParameters)
        {
            Logger.Log.Debug("UserRightDataProvider. Delete. Enter");

            if (userRightParameters == null)
                throw new ArgumentNullException(nameof(userRightParameters));

            if (userRightParameters.RightID == Guid.Empty)
                throw new ArgumentException("Delete. User Right ID cannot be empty.", nameof(userRightParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userRightParameters, OperationKeyTypes.Delete);
            _databaseManager.ExecuteNonQueryTransaction("PROC_DELETEUSERRIGHT", CommandType.StoredProcedure, parameters);

            var result = ToQueryResult(parameters);

            Logger.Log.Info($"UserRightDataProvider. Delete. User Right[RightName: '{userRightParameters.RightName}'] deleted. Result: {result.QueryResultType}");
            return result;
        }

        /// <summary>
        /// Use for Search the List of User Rights by Parameters
        /// </summary>
        /// <param name="userRightParameters">User Right parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult<List<Right>> Search(RightParameters userRightParameters)
        {
            Logger.Log.Debug("UserRightDataProvider. Search. Enter");

            if (userRightParameters == null)
                throw new ArgumentNullException(nameof(userRightParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userRightParameters, OperationKeyTypes.Search);
            var rights = _databaseManager.ExecuteListTransaction<Right>("PROC_SEARCHUSERRIGHTS", CommandType.StoredProcedure, parameters, UserRightPopulator);
            var result = ToQueryResult(parameters, rights);

            Logger.Log.Info($"UserRightDataProvider. Search. Found {rights?.Count ?? 0} user rights. Result: {result.QueryResultType}");
            return result;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(UserRightDataProvider));
        }

        #endregion
    }
}