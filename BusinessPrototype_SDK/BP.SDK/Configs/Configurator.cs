using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

using BP.SDK.Advanced;
using BP.SDK.Interfaces.Configs;
using BP.SDK.Log;
using BP.SDK.Properties;

namespace BP.SDK.Configs
{
    /// <summary>
    /// Implements Configurator functionality
    /// 
    /// 2018/10/10 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    /// <remarks>
    /// Read/Write operations are serialized with an internal lock.
    /// Writes are atomic (temp file + replace) to avoid corrupting the config on failure.
    /// </remarks>
    public class Configurator : IConfigurator
    {
        #region Variables

        private const string _fileNamePattern = "^[a-zA-Z0-9]+$";

        private static readonly Regex _fileNameRegex =
            new Regex(_fileNamePattern, RegexOptions.Compiled);

        private readonly object _syncRoot = new object();

        /// <summary>Path of the config file</summary>
        private string _configFilePath;
        /// <summary>Name of the config file</summary>
        private string _configFileName;
        /// <summary>Format of the config file</summary>
        private string _configFileFormat;
        private string _fullPath;

        #endregion

        #region Properties

        /// <summary>
        /// Full Path to config file
        /// </summary>
        public string FullPath
        {
            get
            {
                if (!string.IsNullOrEmpty(_fullPath))
                {
                    return _fullPath;
                }

                if (string.IsNullOrEmpty(_configFilePath))
                    throw new InvalidOperationException("Configurator. FullPath. There is no config file path!");

                if (string.IsNullOrEmpty(_configFileName))
                    throw new InvalidOperationException("Configurator. FullPath. There is no config file name!");

                if (string.IsNullOrEmpty(_configFileFormat))
                    throw new InvalidOperationException("Configurator. FullPath. There is no config file format!");

                EnsureDirectoryExists(_configFilePath);

                _fullPath = string.Concat(_configFilePath, _configFileName, _configFileFormat);
                return _fullPath;
            }
        }

        #endregion

        #region Constructors

        /// <summary>
        /// Constructor. It use path of the config file and file name by default
        /// </summary>
        public Configurator() : this(BuildDefaultDirectory(), Resource.СonfigFileName)
        {
        }

        /// <summary>
        /// Constructor. It use path of the config file from parameter and file name by default
        /// </summary>
        /// <param name="configFileName">Name of the config file</param>
        public Configurator(string configFileName) : this(BuildDefaultDirectory(), configFileName)
        {
        }

        /// <summary>
        /// Constructor. It use path of the config file from parameter and file name by default
        /// </summary>
        /// <param name="configFilePath">Path of the config file</param>
        /// <param name="configFileName">Name of the config file</param>
        public Configurator(string configFilePath, string configFileName)
        {
            Logger.Log.Debug("Configurator. Ctr. Enter");

            if (string.IsNullOrWhiteSpace(configFilePath))
                throw new ArgumentException("Configurator. Ctr. File path is empty!", nameof(configFilePath));

            if (string.IsNullOrWhiteSpace(configFileName))
                throw new ArgumentException("Configurator. Ctr. File name is empty!", nameof(configFileName));

            if (!_fileNameRegex.IsMatch(configFileName))
                throw new ArgumentException("Config file name can contain only 'a-z', 'A-Z' and '0-9' characters!", nameof(configFileName));

            _configFilePath = NormalizeDirectoryPath(configFilePath);
            _configFileName = configFileName;
            _configFileFormat = Resource.ConfigFileFormat;

            CreateConfigFile();

            Logger.Log.Debug("Configurator. Ctr. Exit");
        }

        #endregion

        #region Methods

        /// <summary>
        /// Use for Read Value from a config file
        /// </summary>
        /// <param name="configName">Name of the config string</param>
        /// <returns>Value of the config string or <see cref="string.Empty"/> if not found.</returns>
        public string ReadValue(string configName)
        {
            Logger.Log.Debug("Configurator. ReadValue. Enter");

            if (string.IsNullOrWhiteSpace(configName))
                throw new ArgumentException("Config name is empty.", nameof(configName));

            lock (_syncRoot)
            {
                try
                {
                    if (!ConfigFileExists())
                        CreateConfigFile();

                    var xml = XDocument.Load(FullPath);
                    var section = xml.Element(Resource.ConfigSectionTag);
                    if (section != null)
                    {
                        var tagNode = section.Element(configName);
                        if (tagNode != null)
                        {
                            Logger.Log.Debug("Configurator. ReadValue. Exit");
                            return tagNode.Value;
                        }
                    }

                    Logger.Log.WarnFormat("Configurator. ReadValue. There is no tag with name '{0}' in the config file: '{1}'", configName, FullPath);
                    Logger.Log.Debug("Configurator. ReadValue. Exit");
                    return string.Empty;
                }
                catch (XmlException ex)
                {
                    Logger.Log.Error("Configurator. ReadValue. Config file is malformed: " + FullPath, ex);
                    throw;
                }
            }
        }

        /// <summary>
        /// Use for Write Value to a config file
        /// </summary>
        /// <param name="configName">Name of the config string</param>
        /// <param name="configValue">Value of the config string (null is treated as empty).</param>
        public void WriteValue(string configName, string configValue)
        {
            Logger.Log.Debug("Configurator. WriteValue. Enter");

            if (string.IsNullOrWhiteSpace(configName))
                throw new ArgumentException("Config name is empty.", nameof(configName));

            var value = configValue ?? string.Empty;

            lock (_syncRoot)
            {
                try
                {
                    if (!ConfigFileExists())
                        CreateConfigFile();

                    var xml = XDocument.Load(FullPath);
                    var section = xml.Element(Resource.ConfigSectionTag);
                    if (section == null)
                    {
                        section = new XElement(Resource.ConfigSectionTag);
                        xml.Add(section);
                    }

                    var configNameElement = section.Element(configName);
                    if (configNameElement != null)
                        configNameElement.Value = value;
                    else section.Add(new XElement(configName, value));

                    SaveAtomically(xml);

                    Logger.Log.InfoFormat("Configurator. WriteValue. New value '{0}' was written in the '{1}' tag", value, configName);
                    Logger.Log.Debug("Configurator. WriteValue. Exit");
                }
                catch (XmlException ex)
                {
                    Logger.Log.Error("Configurator. WriteValue. Config file is malformed: " + FullPath, ex);
                    throw;
                }
            }
        }

        /// <summary>
        /// Use for Create Config File
        /// </summary>
        private void CreateConfigFile()
        {
            Logger.Log.Debug("Configurator. CreateConfigFile. Enter");

            if (ConfigFileExists())
            {
                Logger.Log.DebugFormat("Configurator. CreateConfigFile. The config file '{0}' already exists.", FullPath);
                return;
            }

            EnsureDirectoryExists(_configFilePath);

            try
            {
                using (var fs = FileAdvanced.CreateFileFullAcess(FullPath))
                {
                    var configFile = new XDocument(new XElement(Resource.ConfigSectionTag, string.Empty));
                    configFile.Save(fs);
                }

                Logger.Log.InfoFormat("Configurator. CreateConfigFile. The config file '{0}' was created.", FullPath);
                Logger.Log.Debug("Configurator. CreateConfigFile. Exit");
            }
            catch (Exception ex)
            {
                Logger.Log.Error("Configurator. CreateConfigFile. Failed to create config file: " + FullPath, ex);
                throw;
            }
        }

        /// <summary>
        /// Use for Check Config File Exists
        /// </summary>
        private bool ConfigFileExists()
        {
            return File.Exists(FullPath);
        }

        /// <summary>
        /// Saves the document atomically: write to a temp file, then replace the target.
        /// </summary>
        private void SaveAtomically(XDocument xml)
        {
            var targetPath = FullPath;
            var directory = Path.GetDirectoryName(targetPath);

            if (string.IsNullOrEmpty(directory))
                throw new InvalidOperationException("Cannot resolve directory of config file: " + targetPath);

            var tempPath = Path.Combine(directory, Path.GetRandomFileName());

            try
            {
                using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    xml.Save(fs);
                    fs.Flush(true);
                }

                if (File.Exists(targetPath))
                {
                    try
                    {
                        File.Replace(tempPath, targetPath, null);
                    }
                    catch (PlatformNotSupportedException)
                    {
                        // Fallback for platforms without File.Replace.
                        File.Delete(targetPath);
                        File.Move(tempPath, targetPath);
                    }
                    catch (IOException)
                    {
                        // e.g. different volume: fall back to move.
                        File.Delete(targetPath);
                        File.Move(tempPath, targetPath);
                    }
                }
                else
                {
                    File.Move(tempPath, targetPath);
                }
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); }
                    catch (Exception ex)
                    {
                        Logger.Log.Warn("Configurator. SaveAtomically. Failed to delete temp file: " + ex.Message);
                    }
                }
            }
        }

        private static string BuildDefaultDirectory()
        {
            var drive = Path.GetPathRoot(Environment.SystemDirectory);
            return NormalizeDirectoryPath(string.Concat(drive, Resource.СonfigFilePathWithoutDrive));
        }

        private static string NormalizeDirectoryPath(string path)
        {
            if (string.IsNullOrEmpty(path))
                return path;

            var last = path[path.Length - 1];
            if (last != Path.DirectorySeparatorChar && last != Path.AltDirectorySeparatorChar)
                path += Path.DirectorySeparatorChar;

            return path;
        }

        private static void EnsureDirectoryExists(string directoryPath)
        {
            if (string.IsNullOrEmpty(directoryPath))
                return;

            if (!Directory.Exists(directoryPath))
                DirectoryAdvanced.CreateDirectoryFullAcess(directoryPath);
        }

        #endregion
    }
}