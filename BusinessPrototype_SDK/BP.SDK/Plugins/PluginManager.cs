using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

using BP.SDK.Base.Plugins;
using BP.SDK.Interfaces.Plugins;
using BP.SDK.Log;

namespace BP.SDK.Plugins
{
    /// <summary>
    /// Implements Plugin Manager functionality
    /// 
    /// 2018/09/21 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    /// <remarks>
    /// NOT thread-safe: <see cref="Plugins"/> is a plain <see cref="Dictionary{TKey,TValue}"/>.
    /// </remarks>
    public class PluginManager<T> : IPluginManager<T>
    {
        #region Variables

        private bool _disposed;

        #endregion

        #region Properties

        /// <summary>Collection of the plugins</summary>
        public Dictionary<string, Plugin<T>> Plugins { get; private set; }

        #endregion

        #region Constructors

        /// <summary>
        /// Constructor
        /// </summary>
        public PluginManager()
        {
            Logger.Log.Debug("PluginManager. Ctr. Enter");

            if (!typeof(T).IsInterface)
                Logger.Log.Warn("PluginManager. Ctr. T is not an interface; Assembly type discovery uses GetInterface and will not match class types.");

            Plugins = new Dictionary<string, Plugin<T>>(StringComparer.OrdinalIgnoreCase);

            Logger.Log.Debug("PluginManager. Ctr. Exit");
        }

        #endregion

        #region Methods

        #region IDisposable

        /// <summary>
        /// Use for Dispose current object
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            Logger.Log.Debug("PluginManager. Dispose. Enter");

            if (Plugins != null)
            {
                foreach (var pair in Plugins)
                {
                    try
                    {
                        pair.Value?.Dispose();
                    }
                    catch (Exception ex)
                    {
                        Logger.Log.Error("PluginManager. Dispose. Failed to dispose plugin '" + pair.Key + "'.", ex);
                    }
                }

                Plugins.Clear();
            }

            _disposed = true;
            GC.SuppressFinalize(this);

            Logger.Log.Debug("PluginManager. Dispose. Exit");
        }

        #endregion

        /// <summary>
        /// Use for load Plugin&lt;T&gt; object from plugin dll
        /// </summary>
        /// <param name="filePath">File path</param>
        private Plugin<T> LoadAssembly(string filePath)
        {
            Logger.Log.Debug("PluginManager. LoadAssembly. Enter");

            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path is empty.", nameof(filePath));

            try
            {
                Module[] modules = Assembly.LoadFrom(filePath).GetModules();
                foreach (var module in modules)
                {
                    Type[] types;
                    try
                    {
                        types = module.GetTypes();
                    }
                    catch (ReflectionTypeLoadException ex)
                    {
                        Logger.Log.Warn("PluginManager. LoadAssembly. Some types failed to load from '"
                                        + filePath + "': " + ex.Message);
                        types = ex.Types ?? Array.Empty<Type>();
                    }

                    foreach (var type in types)
                    {
                        if (type == null || !type.IsClass || type.IsAbstract)
                            continue;

                        var typeInterface = type.GetInterface(typeof(T).FullName);
                        if (typeInterface == null)
                            continue;

                        T pluginInst;
                        try
                        {
                            pluginInst = (T)Activator.CreateInstance(type);
                        }
                        catch (Exception ex)
                        {
                            Logger.Log.Error("PluginManager. LoadAssembly. Failed to create instance of '"
                                             + type.FullName + "'.", ex);
                            continue;
                        }

                        if (pluginInst == null)
                            continue;

                        var plugin = new Plugin<T>
                        {
                            PluginName = type.FullName,
                            PluginFileName = type.Module.Name,
                            IsActive = false,
                            PluginData = pluginInst
                        };

                        Logger.Log.Debug("PluginManager. LoadAssembly. Exit");
                        return plugin;
                    }
                }

                Logger.Log.Debug("PluginManager. LoadAssembly. Exit");
                return null;
            }
            catch (Exception ex)
            {
                Logger.Log.Error("PluginManager. LoadAssembly. ", ex);
                throw;
            }
        }

        /// <summary>
        /// Use for load plugin dll name from client config xml
        /// </summary>
        /// <param name="pluginsPath">Path of plugins</param>
        public void LoadPlugins(string pluginsPath)
        {
            Logger.Log.Debug("PluginManager. LoadPlugins. Enter");

            if (string.IsNullOrWhiteSpace(pluginsPath))
                throw new ArgumentException("Plugins path is empty.", nameof(pluginsPath));

            ThrowIfDisposed();

            try
            {
                var last = pluginsPath[pluginsPath.Length - 1];
                if (last != Path.DirectorySeparatorChar && last != Path.AltDirectorySeparatorChar)
                    pluginsPath += Path.DirectorySeparatorChar;

                var pluginNames = Directory.GetFiles(pluginsPath);
                foreach (var pluginName in pluginNames)
                {
                    if (!pluginName.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var plugin = LoadAssembly(pluginName);
                    if (plugin == null)
                        continue;

                    Plugin<T> existing;
                    if (Plugins.TryGetValue(plugin.PluginFileName, out existing))
                    {
                        Logger.Log.Warn("PluginManager. LoadPlugins. Plugin with file name '"
                                        + plugin.PluginFileName + "' already loaded; replacing.");
                        try { existing?.Dispose(); }
                        catch (Exception ex)
                        {
                            Logger.Log.Warn("PluginManager. LoadPlugins. Failed to dispose replaced plugin: "
                                            + ex.Message);
                        }
                    }

                    Plugins[plugin.PluginFileName] = plugin;
                }

                Logger.Log.Debug("PluginManager. LoadPlugins. Exit");
            }
            catch (Exception ex)
            {
                Logger.Log.Error("PluginManager. LoadPlugins. ", ex);
                throw;
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(PluginManager<T>));
        }

        #endregion
    }
}