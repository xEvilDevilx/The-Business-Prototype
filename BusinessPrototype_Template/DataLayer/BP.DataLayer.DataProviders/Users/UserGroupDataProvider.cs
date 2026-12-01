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
    /// Implements the User Group Data Provider functionality
    /// 
    /// 2018/11/09 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    public class UserGroupDataProvider : IDataProvider<UserGroup, UserGroupParameters>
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
        public UserGroupDataProvider(ConnectionSettingsExt connectionSettings)
        {
            Logger.Log.Debug("UserGroupDataProvider. Ctr. Enter");

            if (connectionSettings == null)
                throw new ArgumentNullException(nameof(connectionSettings));

            _connectionString = connectionSettings.ConnectionString;
            _databaseManager = new DatabaseManager(_connectionString);

            Logger.Log.Debug("UserGroupDataProvider. Ctr. Exit");
        }

        #endregion

        #region Methods

        #region IDisposable implementation

        /// <summary>
        /// Implements IDisposable interface
        /// </summary>
        public void Dispose()
        {
            Logger.Log.Debug("UserGroupDataProvider. Dispose. Enter");

            Dispose(true);
            GC.SuppressFinalize(this);

            Logger.Log.Debug("UserGroupDataProvider. Dispose. Exit");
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
        /// Use for Add User Group to the table
        /// </summary>
        /// <param name="userGroupParameters">User Group parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult Add(UserGroupParameters userGroupParameters)
        {
            Logger.Log.Debug("UserGroupDataProvider. Add. Enter");

            if (userGroupParameters == null)
                throw new ArgumentNullException(nameof(userGroupParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userGroupParameters, OperationKeyTypes.Add);
            _databaseManager.ExecuteNonQueryTransaction("PROC_ADDNEWUSERGROUP", CommandType.StoredProcedure, parameters);

            var result = ToQueryResult(parameters);

            Logger.Log.Info($"UserGroupDataProvider. Add. UserGroup[GroupName: '{userGroupParameters.GroupName}'] added. Result: {result.QueryResultType}");
            return result;
        }

        /// <summary>
        /// Use for Update the User Group in the table
        /// </summary>
        /// <param name="userGroupParameters">User Group parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult Update(UserGroupParameters userGroupParameters)
        {
            Logger.Log.Debug("UserGroupDataProvider. Update. Enter");

            if (userGroupParameters == null)
                throw new ArgumentNullException(nameof(userGroupParameters));

            if (userGroupParameters.UserGroupID == Guid.Empty)
                throw new ArgumentException("Update. User Group ID cannot be empty.", nameof(userGroupParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userGroupParameters, OperationKeyTypes.Update);
            _databaseManager.ExecuteNonQueryTransaction("PROC_UPDATEUSERGROUP", CommandType.StoredProcedure, parameters);

            var result = ToQueryResult(parameters);

            Logger.Log.Info($"UserGroupDataProvider. Update. User Group[GroupName: '{userGroupParameters.GroupName}'] updated. Result: {result.QueryResultType}");
            return result;
        }

        /// <summary>
        /// Use for Get the User Group from table
        /// </summary>
        /// <param name="userGroupParameters">User Group parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult<UserGroup> Get(UserGroupParameters userGroupParameters)
        {
            Logger.Log.Debug("UserGroupDataProvider. Get. Enter");

            if (userGroupParameters == null)
                throw new ArgumentNullException(nameof(userGroupParameters));

            if (userGroupParameters.UserGroupID == Guid.Empty)
                throw new ArgumentException("Get. User Group ID cannot be empty.", nameof(userGroupParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userGroupParameters, OperationKeyTypes.Get);
            var userGroup = _databaseManager.ExecuteTransaction<UserGroup>("PROC_GETUSERGROUP", CommandType.StoredProcedure, parameters, UserGroupPopulator);
            var result = ToQueryResult(parameters, userGroup);

            Logger.Log.Info($"UserGroupDataProvider. Get. User Group[GroupName: '{userGroupParameters.GroupName}'] retrieved. Result: {result.QueryResultType}");
            return result;
        }

        /// <summary>
        /// Use for Populate a User Group object
        /// </summary>
        private static UserGroup UserGroupPopulator(DbDataReader reader)
        {
            return new UserGroup
            {
                UserGroupID = reader.GetDataType<Guid>("USERGROUPID"),
                GroupName = reader.GetDataType<string>("GROUPNAME"),
                GroupNameTranslation = reader.GetDataType<string>("TEXT"),
                GroupDescription = reader.GetDataType<string>("GROUPDESCRIPTION"),
                Blocked = reader.GetDataType<bool>("BLOCKED")
            };
        }

        /// <summary>
        /// Use for Get List of User Groups from the table
        /// </summary>
        /// <param name="userGroupParameters">User Group parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult<List<UserGroup>> GetList(UserGroupParameters userGroupParameters)
        {
            Logger.Log.Debug("UserGroupDataProvider. GetList. Enter");

            if (userGroupParameters == null)
                throw new ArgumentNullException(nameof(userGroupParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userGroupParameters, OperationKeyTypes.GetList);
            var userGroups = _databaseManager.ExecuteListTransaction<UserGroup>("PROC_GETUSERGROUPLIST", CommandType.StoredProcedure, parameters, UserGroupPopulator);
            var result = ToQueryResult(parameters, userGroups);

            Logger.Log.Info($"UserGroupDataProvider. GetList. Retrieved {userGroups?.Count ?? 0} user groups. Result: {result.QueryResultType}");
            return result;
        }

        /// <summary>
        /// Use for Delete a User Group from the table
        /// </summary>
        /// <param name="userGroupParameters">User Group parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult Delete(UserGroupParameters userGroupParameters)
        {
            Logger.Log.Debug("UserGroupDataProvider. Delete. Enter");

            if (userGroupParameters == null)
                throw new ArgumentNullException(nameof(userGroupParameters));

            if (userGroupParameters.UserGroupID == Guid.Empty)
                throw new ArgumentException("Delete. User Group ID cannot be empty.", nameof(userGroupParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userGroupParameters, OperationKeyTypes.Delete);
            _databaseManager.ExecuteNonQueryTransaction("PROC_DELETEUSERGROUP", CommandType.StoredProcedure, parameters);

            var result = ToQueryResult(parameters);

            Logger.Log.Info($"UserGroupDataProvider. Delete. User Group[GroupName: '{userGroupParameters.GroupName}'] deleted. Result: {result.QueryResultType}");
            return result;
        }

        /// <summary>
        /// Use for Search the List of User Groups by Parameters
        /// </summary>
        /// <param name="userGroupParameters">User Group parameters object</param>
        /// <returns></returns>
        public DatabaseQueryResult<List<UserGroup>> Search(UserGroupParameters userGroupParameters)
        {
            Logger.Log.Debug("UserGroupDataProvider. Search. Enter");

            if (userGroupParameters == null)
                throw new ArgumentNullException(nameof(userGroupParameters));

            ThrowIfDisposed();

            var parameters = BuildParameters(userGroupParameters, OperationKeyTypes.Search);
            var userGroups = _databaseManager.ExecuteListTransaction<UserGroup>("PROC_SEARCHUSERGROUPS", CommandType.StoredProcedure, parameters, UserGroupPopulator);
            var result = ToQueryResult(parameters, userGroups);

            Logger.Log.Info($"UserGroupDataProvider. Search. Found {userGroups?.Count ?? 0} user groups. Result: {result.QueryResultType}");
            return result;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(UserGroupDataProvider));
        }

        #endregion
    }
}