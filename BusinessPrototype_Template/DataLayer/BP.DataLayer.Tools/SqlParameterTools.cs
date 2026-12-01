using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Data.SqlClient;
using System.Linq;
using System.Reflection;
using System.Security;

using BP.DataLayer.Base.Attributes;
using BP.DataLayer.Base.Enums;
using BP.SDK.Extensions;
using BP.SDK.Log;

namespace BP.DataLayer.Tools
{
    /// <summary>
    /// Presents SqlParameter Tools functionality
    /// 
    /// 2018/11/04 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    public static class SqlParameterTools
    {
        /// <summary>
        /// Use for Create DbParameters array
        /// </summary>
        /// <typeparam name="TObject">Type of the object for create sql parameters</typeparam>
        /// <param name="tObj">Object of the TObject type</param>
        /// <param name="operationKey">Business object property Operation Key</param>
        /// <returns></returns>
        public static DbParameter[] CreateSqlParameters<TObject>(TObject tObj, OperationKeyTypes operationKey)
        {
            Logger.Log.Debug("SqlParameterTools. CreateSqlParameters. Enter");

            if (tObj == null)
                throw new ArgumentNullException(nameof(tObj));

            var type = tObj.GetType();
            var properties = type.GetProperties();
            var sqlParameters = new List<DbParameter>();
            foreach (var property in properties)
            {
                var operationsAttr = property.GetCustomAttribute<OperationsAttribute>();
                if (operationsAttr == null || !operationsAttr.OperationKeys.HasFlag(operationKey))
                    continue;

                var parametersAttr = property.GetCustomAttribute<ParametersAttribute>();
                var propertyValue = property.GetValue(tObj);
                var sqlParameter = CreateSqlParameter(parametersAttr, propertyValue);
                if (sqlParameter != null)
                    sqlParameters.Add(sqlParameter);
            }

            Logger.Log.Debug("SqlParameterTools. CreateSqlParameters. Exit");
            return sqlParameters.ToArray();
        }

        /// <summary>
        /// Use for Create DbParameters array
        /// </summary>
        /// <typeparam name="TObject">Type of the object for create sql parameters</typeparam>
        /// <param name="tObj">Object of the TObject type</param>
        /// <param name="tPropertiesEnumType">Business object property Operation Key</param>
        /// <returns></returns>
        public static DbParameter[] CreateSqlParameters<TObject, TPropertiesEnum>(TObject tObj, TPropertiesEnum tPropertiesEnumType)
        {
            Logger.Log.Debug("SqlParameterTools. CreateSqlParameters. Enter");

            if (tObj == null)
                throw new ArgumentNullException(nameof(tObj));

            if (!typeof(TPropertiesEnum).IsEnum)
                throw new ArgumentException("TPropertiesEnum must be an enumerated type.", nameof(tPropertiesEnumType));

            var type = tObj.GetType();
            var properties = type.GetProperties();
            var sqlParameters = new List<DbParameter>();
            foreach (var property in properties)
            {
                var operationsAttr = property.GetCustomAttribute<OperationsEnumAttribute>();
                if (operationsAttr == null || !operationsAttr.OperationKeys.HasFlag(tPropertiesEnumType as Enum))
                    continue;

                var parametersAttr = property.GetCustomAttribute<ParametersAttribute>();
                var propertyValue = property.GetValue(tObj);
                var sqlParameter = CreateSqlParameter(parametersAttr, propertyValue);
                if (sqlParameter != null)
                    sqlParameters.Add(sqlParameter);
            }

            Logger.Log.Debug("SqlParameterTools. CreateSqlParameters. Exit");
            return sqlParameters.ToArray();
        }

        /// <summary>
        /// Use for Create DbParameter object
        /// </summary>
        /// <typeparam name="T">Type of the object with value for set as SqlParameter Value</typeparam>
        /// <param name="parametersAttr">Object of the ParametersAttribute</param>
        /// <param name="valueForSet">Object with value for set as SqlParameter Value</param>
        /// <returns></returns>
        private static DbParameter CreateSqlParameter<T>(ParametersAttribute parametersAttr, T valueForSet)
        {
            Logger.Log.Debug("SqlParameterTools. CreateSqlParameter. Enter");

            if (parametersAttr == null)
                throw new ArgumentNullException(nameof(parametersAttr));

            var sqlParameter = new SqlParameter(parametersAttr.Name, parametersAttr.Type)
            {
                Direction = parametersAttr.Direction
            };

            if (valueForSet == null)
            {
                sqlParameter.Value = DBNull.Value;
                return sqlParameter;
            }

            if (valueForSet is SecureString secureString)
            {
                sqlParameter.Value = secureString.SecureStringToHash();
            }
            else
            {
                sqlParameter.Value = valueForSet;
            }

            Logger.Log.Debug("SqlParameterTools. CreateSqlParameter. Exit");
            return sqlParameter;
        }

        /// <summary>
        /// Use for Get Object from Sql Parameters
        /// </summary>
        /// <typeparam name="T">Type of the object to return</typeparam>
        /// <param name="sqlParameters">SqlParameters collection</param>
        /// <returns></returns>
        public static T GetObjectFromSqlParameters<T>(DbParameter[] sqlParameters)
        {
            Logger.Log.Debug("SqlParameterTools. GetObjectFromSqlParameters. Enter");

            if (sqlParameters == null)
                throw new ArgumentNullException(nameof(sqlParameters));

            var tObj = Activator.CreateInstance<T>();
            var type = tObj.GetType();
            var properties = type.GetProperties();

            foreach (var property in properties)
            {
                var parametersAttr = property.GetCustomAttribute<ParametersAttribute>();
                if (parametersAttr == null)
                    continue;

                var parameter = sqlParameters.FirstOrDefault(a => a.ParameterName == parametersAttr.Name);
                if (parameter == null || parameter.Value == null || parameter.Value == DBNull.Value || parameter.Direction == ParameterDirection.Input)
                    continue;

                var targetType = property.PropertyType;

                // DbParameter.Value is object. Handle nullable and types requiring special conversion
                if (targetType.IsInstanceOfType(parameter.Value))
                {
                    property.SetValue(tObj, parameter.Value);
                }
                else
                {
                    try
                    {
                        property.SetValue(tObj, Convert.ChangeType(parameter.Value, Nullable.GetUnderlyingType(targetType) ?? targetType));
                    }
                    catch (Exception ex)
                    {
                        Logger.Log.Error($"SqlParameterTools. GetObjectFromSqlParameters. Failed to set property '{property.Name}'.", ex);
                        throw;
                    }
                }
            }

            Logger.Log.Debug("SqlParameterTools. GetObjectFromSqlParameters. Exit");
            return tObj;
        }
    }
}