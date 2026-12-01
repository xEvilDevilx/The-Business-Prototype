using System;
using System.Linq;
using System.Reflection;

using BP.SDK.Interfaces.Common;

namespace BP.SDK.Common
{
    /// <summary>
    /// Implements Property Utils
    /// 
    /// 2017/08/03 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    public class PropertyUtils : IPropertyUtils
    {
        #region Methods

        /// <summary>
        /// Use for sort of object property names
        /// </summary>
        /// <param name="obj">Object for sort a properties</param>
        /// <returns>
        /// Lazily ordered public instance properties. Re-enumerating the result
        /// re-runs the sort; materialize it (e.g. <c>.ToList()</c>) if reused.
        /// </returns>
        public IOrderedEnumerable<PropertyInfo> GetOrderedProperties(object obj)
        {
            if (obj == null)
                throw new ArgumentNullException(nameof(obj));

            var type = obj.GetType();
            var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);

            return properties.OrderBy(item => item.Name, StringComparer.Ordinal);
        }

        /// <summary>
        /// Use for Return property value
        /// </summary>
        /// <param name="obj">Object for return of property value</param>
        /// <param name="propertyName">Property name</param>
        /// <returns>Property value.</returns>
        public object GetPropertyValue(object obj, string propertyName)
        {
            if (obj == null)
                throw new ArgumentNullException(nameof(obj));

            if (string.IsNullOrWhiteSpace(propertyName))
                throw new ArgumentException("Property name is empty.", nameof(propertyName));

            var propertyInfo = obj.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);

            if (propertyInfo == null)
                throw new ArgumentException(string.Format("Property '{0}' was not found on type '{1}'.", propertyName, obj.GetType().FullName), nameof(propertyName));

            if (propertyInfo.GetIndexParameters().Length > 0)
                throw new ArgumentException(string.Format("Property '{0}' is an indexer and cannot be read without index arguments.", propertyName), nameof(propertyName));

            if (!propertyInfo.CanRead)
                throw new ArgumentException(string.Format("Property '{0}' has no public getter.", propertyName), nameof(propertyName));

            return propertyInfo.GetValue(obj, null);
        }

        /// <summary>
        /// Use for Set property value
        /// </summary>
        /// <param name="obj">Object for set of property value</param>
        /// <param name="propertyName">Property name</param>
        /// <param name="newValue">New value for property (may be <c>null</c>).</param>
        public void SetPropertyValue(object obj, string propertyName, object newValue)
        {
            if (obj == null)
                throw new ArgumentNullException(nameof(obj));

            if (string.IsNullOrWhiteSpace(propertyName))
                throw new ArgumentException("Property name is empty.", nameof(propertyName));

            var propertyInfo = obj.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);

            if (propertyInfo == null)
                throw new ArgumentException(string.Format("Property '{0}' was not found on type '{1}'.", propertyName, obj.GetType().FullName), nameof(propertyName));

            if (propertyInfo.GetIndexParameters().Length > 0)
                throw new ArgumentException(string.Format("Property '{0}' is an indexer and cannot be set without index arguments.", propertyName), nameof(propertyName));

            if (!propertyInfo.CanWrite)
                throw new ArgumentException(string.Format("Property '{0}' has no public setter.", propertyName), nameof(propertyName));

            propertyInfo.SetValue(obj, newValue, null);
        }

        #endregion
    }
}