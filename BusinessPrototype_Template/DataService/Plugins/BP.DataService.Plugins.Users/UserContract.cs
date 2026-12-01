using System.Collections.Generic;
using System.ServiceModel;
using System.Threading.Tasks;

using BP.DataLayer.BusinessObjects.Users;
using BP.DataLayer.Databases.Base;
using BP.DataLayer.Databases.Base.Enums;
using BP.DataLayer.DataProviders;
using BP.DataLayer.DataProviders.Users;
using BP.DataLayer.Interfaces;
using BP.DataService.Base;
using BP.DataService.Common;
using BP.DataService.Plugins.Interfaces;
using BP.SDK.Base.Enums;
using BP.SDK.Log;

namespace BP.DataService.Plugins.Users
{
    /// <summary>
    /// Implements User Host Plugin functionality
    /// 
    /// 2018/10/01 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    [ServiceBehavior(ConcurrencyMode = ConcurrencyMode.Reentrant, IncludeExceptionDetailInFaults = true,
        InstanceContextMode = InstanceContextMode.Single)]
    public class UserContract : DataServiceHostPlugin<IUserPlugin>, IUserPlugin
    {
        #region Helpers

        private DataContractQueryResult ToResult(DatabaseQueryResult dbResult)
        {
            if (dbResult.QueryResultType != DatabaseQueryResultTypes.Success)
                return new DataContractQueryResult(ResultStateTypes.Failed, (int)dbResult.QueryResultType, dbResult.ResultMessage);

            return new DataContractQueryResult(ResultStateTypes.Success, (int)dbResult.QueryResultType);
        }

        private DataContractQueryResult<T> ToResult<T>(DatabaseQueryResult<T> dbResult)
        {
            if (dbResult.QueryResultType != DatabaseQueryResultTypes.Success)
                return new DataContractQueryResult<T>(ResultStateTypes.Failed, (int)dbResult.QueryResultType, dbResult.ResultMessage);

            return new DataContractQueryResult<T>(ResultStateTypes.Success, (int)dbResult.QueryResultType, string.Empty, dbResult.ResultObject);
        }

        #endregion

        #region Users

        /// <summary>
        /// Use for Save User
        /// </summary>
        /// <param name="userParameters">User Parameters</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult> SaveUser(UserParameters userParameters)
        {
            Logger.Log.Debug("UserContract. SaveUser. Enter");

            return await Task.Run(() =>
            {
                using (IDataProvider<User, UserParameters> dataprovider = new UserDataProvider(ConnectionSettings))
                {
                    return ToResult(dataprovider.Add(userParameters));
                }
            });
        }

        /// <summary>
        /// Use for Update User
        /// </summary>
        /// <param name="userParameters">User Parameters</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult> UpdateUser(UserParameters userParameters)
        {
            Logger.Log.Debug("UserContract. UpdateUser. Enter");

            return await Task.Run(() =>
            {
                using (IDataProvider<User, UserParameters> dataprovider = new UserDataProvider(ConnectionSettings))
                {
                    return ToResult(dataprovider.Update(userParameters));
                }
            });
        }

        /// <summary>
        /// Use for Get User
        /// </summary>
        /// <param name="userParameters">User Parameters</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult<User>> GetUser(UserParameters userParameters)
        {
            Logger.Log.Debug("UserContract. GetUser. Enter");

            return await Task.Run(() =>
            {
                using (IDataProvider<User, UserParameters> dataprovider = new UserDataProvider(ConnectionSettings))
                {
                    return ToResult(dataprovider.Get(userParameters));
                }
            });
        }

        /// <summary>
        /// Use for Get User List
        /// </summary>
        /// <returns></returns>
        public async Task<DataContractQueryResult<List<User>>> GetUserList()
        {
            Logger.Log.Debug("UserContract. GetUserList. Enter");

            return await Task.Run(() =>
            {
                using (IDataProvider<User, UserParameters> dataprovider = new UserDataProvider(ConnectionSettings))
                {
                    return ToResult(dataprovider.GetList(new UserParameters()));
                }
            });
        }

        /// <summary>
        /// Use for Delete User
        /// </summary>
        /// <param name="userParameters">User Parameters</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult> DeleteUser(UserParameters userParameters)
        {
            Logger.Log.Debug("UserContract. DeleteUser. Enter");

            return await Task.Run(() =>
            {
                using (IDataProvider<User, UserParameters> dataprovider = new UserDataProvider(ConnectionSettings))
                {
                    return ToResult(dataprovider.Delete(userParameters));
                }
            });
        }

        /// <summary>
        /// Use for Search User
        /// </summary>
        /// <param name="userParameters">User Parameters</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult<List<User>>> SearchUser(UserParameters userParameters)
        {
            Logger.Log.Debug("UserContract. SearchUser. Enter");

            return await Task.Run(() =>
            {
                using (IDataProvider<User, UserParameters> dataprovider = new UserDataProvider(ConnectionSettings))
                {
                    return ToResult(dataprovider.Search(userParameters));
                }
            });
        }

        #endregion

        #region User Groups

        /// <summary>
        /// Use for Save User Group
        /// </summary>
        /// <param name="userGroupParameters">User Group Parameters</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult> SaveUserGroup(UserGroupParameters userGroupParameters)
        {
            Logger.Log.Debug("UserContract. SaveUserGroup. Enter");

            return await Task.Run(() =>
            {
                using (IDataProvider<UserGroup, UserGroupParameters> dataprovider = new UserGroupDataProvider(ConnectionSettings))
                {
                    return ToResult(dataprovider.Add(userGroupParameters));
                }
            });
        }

        /// <summary>
        /// Use for Update User Group
        /// </summary>
        /// <param name="userGroupParameters">User Group Parameters</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult> UpdateUserGroup(UserGroupParameters userGroupParameters)
        {
            Logger.Log.Debug("UserContract. UpdateUserGroup. Enter");

            return await Task.Run(() =>
            {
                using (IDataProvider<UserGroup, UserGroupParameters> dataprovider = new UserGroupDataProvider(ConnectionSettings))
                {
                    return ToResult(dataprovider.Update(userGroupParameters));
                }
            });
        }

        /// <summary>
        /// Use for Get User Group
        /// </summary>
        /// <param name="userGroupParameters">User Group Parameters</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult<UserGroup>> GetUserGroup(UserGroupParameters userGroupParameters)
        {
            Logger.Log.Debug("UserContract. GetUserGroup. Enter");

            return await Task.Run(() =>
            {
                using (IDataProvider<UserGroup, UserGroupParameters> dataprovider = new UserGroupDataProvider(ConnectionSettings))
                {
                    return ToResult(dataprovider.Get(userGroupParameters));
                }
            });
        }

        /// <summary>
        /// Use for Get User Group List
        /// </summary>
        /// <param name="userGroupParameters">User Group Parameters</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult<List<UserGroup>>> GetUserGroupList(UserGroupParameters userGroupParameters)
        {
            Logger.Log.Debug("UserContract. GetUserGroupList. Enter");

            return await Task.Run(() =>
            {
                using (IDataProvider<UserGroup, UserGroupParameters> dataprovider = new UserGroupDataProvider(ConnectionSettings))
                {
                    return ToResult(dataprovider.GetList(userGroupParameters));
                }
            });
        }

        /// <summary>
        /// Use for Delete User Group
        /// </summary>
        /// <param name="userGroupParameters">User Group Parameters</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult> DeleteUserGroup(UserGroupParameters userGroupParameters)
        {
            Logger.Log.Debug("UserContract. DeleteUserGroup. Enter");

            return await Task.Run(() =>
            {
                using (IDataProvider<UserGroup, UserGroupParameters> dataprovider = new UserGroupDataProvider(ConnectionSettings))
                {
                    return ToResult(dataprovider.Delete(userGroupParameters));
                }
            });
        }

        /// <summary>
        /// Use for Search User Group
        /// </summary>
        /// <param name="userGroupParameters">User Group Parameters</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult<List<UserGroup>>> SearchUserGroup(UserGroupParameters userGroupParameters)
        {
            Logger.Log.Debug("UserContract. SearchUserGroup. Enter");

            return await Task.Run(() =>
            {
                using (IDataProvider<UserGroup, UserGroupParameters> dataprovider = new UserGroupDataProvider(ConnectionSettings))
                {
                    return ToResult(dataprovider.Search(userGroupParameters));
                }
            });
        }

        #endregion

        #region User Rights

        #region Additional functionality

        /// <summary>
        /// Use for Change User Right
        /// </summary>
        /// <param name="parameters">User Right Parameters</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult> ChangeUserRight(UserRightParameters parameters)
        {
            Logger.Log.Debug("UserContract. ChangeUserRight. Enter");

            return await Task.Run(() =>
            {
                using (IDataProviderManager dpManager = new DataProviderManager(ConnectionSettings))
                {
                    var dbResult = dpManager.ExecuteNoneQuerySP(parameters.SPNames[UserRightParameterTypes.ChangeUserRight], parameters,
                        UserRightParameterTypes.ChangeUserRight);

                    return ToResult(dbResult);
                }
            });
        }

        /// <summary>
        /// Use for Change User Group Right
        /// </summary>
        /// <param name="parameters">User Right Parameters</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult> ChangeUserGroupRight(UserRightParameters parameters)
        {
            Logger.Log.Debug("UserContract. ChangeUserGroupRight. Enter");

            return await Task.Run(() =>
            {
                using (IDataProviderManager dpManager = new DataProviderManager(ConnectionSettings))
                {
                    var dbResult = dpManager.ExecuteNoneQuerySP(parameters.SPNames[UserRightParameterTypes.ChangeUserGroupRight], parameters,
                        UserRightParameterTypes.ChangeUserGroupRight);

                    return ToResult(dbResult);
                }
            });
        }

        /// <summary>
        /// Use for Get User Right Status type
        /// </summary>
        /// <param name="parameters">User Right Parameters</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult<RightStatusTypes>> GetUserRightStatusType(UserRightParameters parameters)
        {
            Logger.Log.Debug("UserContract. GetUserRightStatusType. Enter");

            return await Task.Run(() =>
            {
                using (IDataProviderManager dpManager = new DataProviderManager(ConnectionSettings))
                {
                    var dbResult = dpManager.ExecuteScalarSP(parameters.SPNames[UserRightParameterTypes.GetUserRightsStatus], parameters,
                        UserRightParameterTypes.GetUserRightsStatus);

                    if (dbResult.QueryResultType != DatabaseQueryResultTypes.Success)
                        return new DataContractQueryResult<RightStatusTypes>(ResultStateTypes.Failed, (int)dbResult.QueryResultType, dbResult.ResultMessage);

                    return new DataContractQueryResult<RightStatusTypes>(
                        ResultStateTypes.Success,
                        (int)dbResult.QueryResultType,
                        dbResult.ResultMessage,
                        (RightStatusTypes)(byte)dbResult.ResultObject);
                }
            });
        }

        /// <summary>
        /// Use for Get User Rights
        /// </summary>
        /// <param name="parameters">User Right Parameters</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult<Dictionary<Right, RightStatusTypes>>> GetUserRights(UserRightParameters parameters)
        {
            Logger.Log.Debug("UserContract. GetUserRights. Enter");

            return await Task.Run(() =>
            {
                using (IDataProviderManager dpManager = new DataProviderManager(ConnectionSettings))
                {
                    // TODO: implement once ExecuteListSP is available.
                    return new DataContractQueryResult<Dictionary<Right, RightStatusTypes>>(ResultStateTypes.Failed, (int)DatabaseQueryResultTypes.None, "Not implemented.");
                }
            });
        }

        #endregion

        #endregion
    }
}