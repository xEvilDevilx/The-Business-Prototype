using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

using BP.DataLayer.Databases.Interfaces;

namespace BP.DataLayer.Databases.MSSQL
{
    /// <summary>
    /// Implements SQL Scripts Manager functionality
    /// 
    /// 2018/10/16 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    public class SQLScriptsManager : ISQLScriptsManager
    {
        private static readonly string AssemblyName = Assembly.GetExecutingAssembly().GetName().Name;

        /// <summary>
        /// Use for Get Clean script name from Full name
        /// </summary>
        /// <param name="fullScriptName">Full script name</param>
        /// <param name="databaseTypeName">Name of the Database Type</param>
        /// <returns></returns>
        public string GetCleanScriptName(string fullScriptName, string databaseTypeName)
        {
            if (string.IsNullOrEmpty(fullScriptName) || string.IsNullOrEmpty(databaseTypeName))
                return fullScriptName ?? string.Empty;

            var prefix = $"{AssemblyName}.{databaseTypeName}.";
            var result = fullScriptName;

            if (result.StartsWith(prefix, StringComparison.Ordinal))
            {
                result = result.Substring(prefix.Length);
            }
            else
            {
                if (!result.Contains(AssemblyName) ||
                    !result.Contains(databaseTypeName) ||
                    !result.Contains(InternalConstants.PostfixExtensionName))
                    return fullScriptName;

                result = result.Replace($"{AssemblyName}.", string.Empty).Replace($"{databaseTypeName}.", string.Empty);
            }

            if (result.EndsWith(InternalConstants.PostfixExtensionName, StringComparison.Ordinal))
                result = result.Substring(0, result.Length - InternalConstants.PostfixExtensionName.Length);

            return result;
        }

        /// <summary>
        /// Use for Get Clean script name from Full name
        /// </summary>
        /// <param name="fullScriptNames">Full script names</param>
        /// <param name="databaseTypeName">Name of the Database Type</param>
        /// <returns></returns>
        public List<int> GetCleanScriptVers(string[] fullScriptNames, string databaseTypeName)
        {
            if (fullScriptNames == null)
                throw new ArgumentNullException(nameof(fullScriptNames));

            var result = new List<int>(fullScriptNames.Length);

            foreach (var fullScriptName in fullScriptNames)
            {
                var cleanScriptName = GetCleanScriptName(fullScriptName, databaseTypeName);
                int scriptVer;
                if (!int.TryParse(cleanScriptName, out scriptVer))
                    throw new FormatException($"Cannot parse SQL script version from '{fullScriptName}'.");

                result.Add(scriptVer);
            }

            return result;
        }

        /// <summary>
        /// Use for Get script names array
        /// </summary>
        /// <param name="databaseTypeName">Name of the Database Type</param>
        /// <returns></returns>
        public List<string> GetScriptNames(string databaseTypeName)
        {
            if (string.IsNullOrEmpty(databaseTypeName))
                throw new ArgumentException("Database type name is empty.", nameof(databaseTypeName));

            var dbScripts = new List<string>();
            var assembly = Assembly.GetExecutingAssembly();
            var sqlScriptFullNames = assembly.GetManifestResourceNames();

            foreach (var name in sqlScriptFullNames)
            {
                if (name.IndexOf(databaseTypeName, StringComparison.Ordinal) >= 0)
                    dbScripts.Add(name);
            }

            dbScripts.Sort(StringComparer.Ordinal);
            return dbScripts;
        }

        /// <summary>
        /// Use for Get script by script id
        /// </summary>
        /// <param name="scriptID">Script ID</param>
        /// <returns></returns>
        public string GetScript(string scriptID)
        {
            if (string.IsNullOrEmpty(scriptID))
                throw new ArgumentException("Script ID is empty.", nameof(scriptID));

            var assembly = Assembly.GetExecutingAssembly();
            using (var stream = assembly.GetManifestResourceStream(scriptID))
            {
                if (stream == null)
                    throw new FileNotFoundException($"SQL script resource '{scriptID}' was not found.");

                using (var reader = new StreamReader(stream))
                    return reader.ReadToEnd();
            }
        }
    }
}