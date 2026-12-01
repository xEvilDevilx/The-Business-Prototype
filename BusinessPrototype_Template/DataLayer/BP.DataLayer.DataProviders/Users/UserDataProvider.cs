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
    /// Implements the User Data Provider functionality
    /// 
    /// 2018/10/23 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    public class UserDataProvider : IDataProvider<User, UserParameters>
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
        public UserDataProvider(ConnectionSettingsExt connectionSettings)
        {
            Logger.Log.Debug("UserDataProvider. Ctr. Enter");

            if (connectionSettings == null)
                throw new ArgumentNullException(nameof(connectionSettings));

            _connectionString = connectionSettings.ConnectionString;
            _databaseManager = new DatabaseManager(_connectionString);

            Logger.Log.Debug("UserDataProvider. Ctr. Exit");
        }

        #endregion

        #region Methods

        #region IDisposable implementation

        /// <summary>
        /// Implements IDisposable interface
        /// </summary>
        public void Dispose()
        {
            Logger.Log.Debug("UserDataProvider. Dispose. Enter");

            Dispose(true);
            GC.SuppressFinalize(this);

            Logger.Log.Debug("UserDataProvider. Dispose. Exit");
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
        /// Use for Add User to the table
        /// </summary>
        /// <param name="userParameters">User parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult Add(UserParameters userParameters)
        {
            Logger.Log.Debug("UserDataProvider. Add. Enter");

            if (userParameters == null)
                throw new ArgumentNullException(nameof(userParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userParameters, OperationKeyTypes.Add);
            _databaseManager.ExecuteNonQueryTransaction("PROC_ADDNEWUSER", CommandType.StoredProcedure, parameters);

            var result = ToQueryResult(parameters);

            Logger.Log.Info($"UserDataProvider. Add. User[Login: '{userParameters.Login}'] added. Result: {result.QueryResultType}");
            return result;
        }

        /// <summary>
        /// Use for Update the User in the table
        /// </summary>
        /// <param name="userParameters">User parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult Update(UserParameters userParameters)
        {
            Logger.Log.Debug("UserDataProvider. Update. Enter");

            if (userParameters == null)
                throw new ArgumentNullException(nameof(userParameters));

            if (userParameters.ID == Guid.Empty)
                throw new ArgumentException("Update. User ID cannot be empty.", nameof(userParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userParameters, OperationKeyTypes.Update);
            _databaseManager.ExecuteNonQueryTransaction("PROC_UPDATEUSER", CommandType.StoredProcedure, parameters);

            var result = ToQueryResult(parameters);

            Logger.Log.Info($"UserDataProvider. Update. User[Login: '{userParameters.Login}'] updated. Result: {result.QueryResultType}");
            return result;
        }

        /// <summary>
        /// Use for Get the User from table
        /// </summary>
        /// <param name="userParameters">User parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult<User> Get(UserParameters userParameters)
        {
            Logger.Log.Debug("UserDataProvider. Get. Enter");

            if (userParameters == null)
                throw new ArgumentNullException(nameof(userParameters));

            if (userParameters.ID == Guid.Empty)
                throw new ArgumentException("Get. User ID cannot be empty.", nameof(userParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userParameters, OperationKeyTypes.Get);
            var user = _databaseManager.ExecuteTransaction<User>("PROC_GETUSER", CommandType.StoredProcedure, parameters, UserPopulator);
            var result = ToQueryResult(parameters, user);

            Logger.Log.Info($"UserDataProvider. Get. User[Login: '{userParameters.Login}'] retrieved. Result: {result.QueryResultType}");
            return result;
        }

        /// <summary>
        /// Use for Populate a User object
        /// </summary>
        private static User UserPopulator(DbDataReader reader)
        {
            return new User
            {
                ID = reader.GetDataType<Guid>("USERID"),
                UserGroupID = reader.GetDataType<Guid>("USERGROUPID"),
                Login = reader.GetDataType<string>("LOGIN"),
                PasswordHash = reader.GetDataType<string>("PASSWORD"),
                FirstName = reader.GetDataType<string>("FIRSTNAME", string.Empty),
                MiddleName = reader.GetDataType<string>("MIDDLENAME", string.Empty),
                LastName = reader.GetDataType<string>("LASTNAME", string.Empty),
                CreateDateTime = reader.GetDataType<DateTime>("CREATIONDATETIME"),
                LastLoginDateTime = reader.GetDataType<DateTime?>("LASTLOGINDATETIME"),
                Blocked = reader.GetDataType<bool>("BLOCKED")
            };
        }

        /// <summary>
        /// Use for Get List of Users from the table
        /// </summary>
        /// <param name="userParameters">User parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult<List<User>> GetList(UserParameters userParameters)
        {
            Logger.Log.Debug("UserDataProvider. GetList. Enter");

            if (userParameters == null)
                throw new ArgumentNullException(nameof(userParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userParameters, OperationKeyTypes.GetList);
            var users = _databaseManager.ExecuteListTransaction<User>("PROC_GETUSERLIST", CommandType.StoredProcedure, parameters, UserPopulator);
            var result = ToQueryResult(parameters, users);

            Logger.Log.Info($"UserDataProvider. GetList. Retrieved {users?.Count ?? 0} users. Result: {result.QueryResultType}");
            return result;
        }

        /// <summary>
        /// Use for Delete the User from table
        /// </summary>
        /// <param name="userParameters">User parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult Delete(UserParameters userParameters)
        {
            Logger.Log.Debug("UserDataProvider. Delete. Enter");

            if (userParameters == null)
                throw new ArgumentNullException(nameof(userParameters));

            if (userParameters.ID == Guid.Empty)
                throw new ArgumentException("Delete. User ID cannot be empty.", nameof(userParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userParameters, OperationKeyTypes.Delete);
            _databaseManager.ExecuteNonQueryTransaction("PROC_DELETEUSER", CommandType.StoredProcedure, parameters);

            var result = ToQueryResult(parameters);

            Logger.Log.Info($"UserDataProvider. Delete. User[Login: '{userParameters.Login}'] deleted. Result: {result.QueryResultType}");
            return result;
        }

        /// <summary>
        /// Use for Search the List of Users by Parameters
        /// </summary>
        /// <param name="userParameters">User parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult<List<User>> Search(UserParameters userParameters)
        {
            Logger.Log.Debug("UserDataProvider. Search. Enter");

            if (userParameters == null)
                throw new ArgumentNullException(nameof(userParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userParameters, OperationKeyTypes.Search);
            var users = _databaseManager.ExecuteListTransaction<User>("PROC_SEARCHUSERS", CommandType.StoredProcedure, parameters, UserPopulator);
            var result = ToQueryResult(parameters, users);

            Logger.Log.Info($"UserDataProvider. Search. Found {users?.Count ?? 0} users. Result: {result.QueryResultType}");
            return result;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(UserDataProvider));
        }

        #endregion
    }
}