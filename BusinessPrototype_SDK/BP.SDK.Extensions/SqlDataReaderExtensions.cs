using System;
using System.Data.Common;

using BP.SDK.Log;

namespace BP.SDK.Extensions
{
    /// <summary>
    /// Implements DbDataReader Extensions functionality
    /// 
    /// 2018/11/06 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    /// <remarks>
    /// Works with any ADO.NET provider (SqlClient, Microsoft.Data.SqlClient, Npgsql, etc.)
    /// </remarks>
    public static class SqlDataReaderExtensions
    {
        /// <summary>
        /// Use for Get Data Type from Data Reader
        /// </summary>
        /// <typeparam name="T">Type of the Data object</typeparam>
        /// <param name="reader">Data reader object</param>
        /// <param name="name">Name of the column</param>
        /// <param name="defaulValue">Default value of the column</param>
        /// <returns>
        /// Column value converted to <typeparamref name="T"/>, or <paramref name="defaulValue"/>
        /// (or <c>default(T)</c> for value types) when the column is missing or <c>NULL</c>.
        /// </returns>
        public static T GetDataType<T>(this DbDataReader reader, string name, object defaulValue = null)
        {
            Logger.Log.Debug("SqlDataReaderExtensions. GetDataType. Enter");

            if (reader == null)
                throw new ArgumentNullException(nameof(reader));

            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Column name is empty.", nameof(name));

            int ordinal;
            try
            {
                ordinal = reader.GetOrdinal(name);
            }
            catch (IndexOutOfRangeException ex)
            {
                Logger.Log.Warn($"SqlDataReaderExtensions. GetDataType. Column '{name}' was not found; returning default.", ex);
                return ToTargetType<T>(defaulValue, name);
            }
            catch (InvalidOperationException ex)
            {
                Logger.Log.Error("SqlDataReaderExtensions. GetDataType. Reader is not usable.", ex);
                throw;
            }

            if (reader.IsDBNull(ordinal))
            {
                Logger.Log.Debug($"SqlDataReaderExtensions. GetDataType. Column '{name}' is NULL; returning default.");
                return ToTargetType<T>(defaulValue, name);
            }

            var value = reader.GetValue(ordinal);
            var result = ConvertValue<T>(value, name);

            Logger.Log.Debug("SqlDataReaderExtensions. GetDataType. Exit");
            return result;
        }

        private static T ConvertValue<T>(object value, string columnName)
        {
            if (value == null || value == DBNull.Value)
                return default(T);

            // Fast path: exact type match
            if (value is T typed)
                return typed;

            var targetType = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);

            try
            {
                if (targetType.IsEnum)
                {
                    if (value is string s)
                        return (T)Enum.Parse(targetType, s, ignoreCase: true);

                    return (T)Enum.ToObject(targetType, value);
                }

                if (targetType == typeof(Guid))
                {
                    if (value is Guid g)
                        return (T)(object)g;

                    return (T)(object)new Guid(value.ToString());
                }

                if (targetType == typeof(TimeSpan))
                {
                    if (value is TimeSpan ts)
                        return (T)(object)ts;

                    return (T)(object)TimeSpan.Parse(value.ToString());
                }

                if (targetType == typeof(DateTimeOffset))
                {
                    if (value is DateTimeOffset dto)
                        return (T)(object)dto;

                    return (T)(object)DateTimeOffset.Parse(value.ToString());
                }

                var converted = Convert.ChangeType(value, targetType);
                return (T)converted;
            }
            catch (FormatException ex)
            {
                Logger.Log.Error($"SqlDataReaderExtensions. GetDataType. Cannot convert column '{columnName}' to {typeof(T).Name}.", ex);
                throw;
            }
            catch (InvalidCastException ex)
            {
                Logger.Log.Error($"SqlDataReaderExtensions. GetDataType. Cannot cast column '{columnName}' to {typeof(T).Name}.", ex);
                throw;
            }
            catch (OverflowException ex)
            {
                Logger.Log.Error($"SqlDataReaderExtensions. GetDataType. Column '{columnName}' value overflows {typeof(T).Name}.", ex);
                throw;
            }
        }

        private static T ToTargetType<T>(object defaultValue, string columnName)
        {
            if (defaultValue == null)
                return default(T);

            try
            {
                return ConvertValue<T>(defaultValue, columnName);
            }
            catch (Exception ex)
            {
                Logger.Log.Warn($"SqlDataReaderExtensions. GetDataType. Default value for column '{columnName}' is incompatible with {typeof(T).Name}; returning default(T).", ex);
                return default(T);
            }
        }
    }
}