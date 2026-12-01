using System;
using System.IO;
using System.ServiceModel;
using System.Threading.Tasks;

using BP.DataService.Base;
using BP.DataService.Common;
using BP.DataService.Interfaces;
using BP.DataService.WinService.Interfaces;
using BP.SDK.Base.Enums;
using BP.SDK.Interfaces.Plugins;
using BP.SDK.Log;
using BP.SDK.Plugins;

namespace BP.DataService.WinService.Contracts
{
    /// <summary>
    /// Presents Data Service Contract functionality
    /// 
    /// 2018/09/17 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    [ServiceBehavior(ConcurrencyMode = ConcurrencyMode.Reentrant, IncludeExceptionDetailInFaults = true, InstanceContextMode = InstanceContextMode.Single)]
    public class DataServiceContract : DataServiceHostPlugin<IDataServiceContract>, IDataServiceContract, IDisposable
    {
        #region Variables

        private readonly IPluginManager<IDataServiceHostPlugin> _pluginManager;
        private bool _disposed;

        #endregion

        #region Constructors

        /// <summary>
        /// Constructor
        /// </summary>
        public DataServiceContract()
        {
            Logger.Log.Debug("DataServiceContract. Ctr. Enter");

            _pluginManager = new PluginManager<IDataServiceHostPlugin>();

            var pluginsPath = Path.Combine(Directory.GetCurrentDirectory(), "Plugins");
            _pluginManager.LoadPlugins(pluginsPath);

            Logger.Log.Debug("DataServiceContract. Ctr. Exit");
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

            Logger.Log.Debug("DataServiceContract. Dispose. Enter");

            try
            {
                // Deactivate plugins before disposing the manager.
                foreach (var plugin in _pluginManager.Plugins.Values)
                {
                    if (plugin.IsActive)
                    {
                        try
                        {
                            plugin.PluginData?.Stop();
                        }
                        catch (Exception ex)
                        {
                            Logger.Log.Error($"DataServiceContract. Dispose. Failed to stop plugin: {ex.Message}");
                        }
                    }
                }

                (_pluginManager as IDisposable)?.Dispose();
            }
            finally
            {
                _disposed = true;
                base.Dispose();
                GC.SuppressFinalize(this);
            }

            Logger.Log.Debug("DataServiceContract. Dispose. Exit");
        }

        #endregion

        /// <summary>
        /// Use for Start Plugin by plugin name
        /// </summary>
        /// <param name="pluginName">Name of the Plugin</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult> StartPlugin(string pluginName)
        {
            Logger.Log.Debug($"DataServiceContract. StartPlugin. Plugin: {pluginName}");

            if (string.IsNullOrWhiteSpace(pluginName))
                throw new ArgumentException("Plugin name is empty.", nameof(pluginName));

            ThrowIfDisposed();

            return await Task.Run(() =>
            {
                try
                {
                    var pluginExists = CheckPluginExists(pluginName);
                    if (pluginExists.ResultState == ResultStateTypes.Failed)
                        return pluginExists;

                    var plugin = _pluginManager.Plugins[pluginName];
                    if (!plugin.IsActive)
                    {
                        plugin.PluginData.Start(ConnectionSettings);
                        plugin.IsActive = true;
                        Logger.Log.Info($"DataServiceContract. StartPlugin. {pluginName} started.");
                        return new DataContractQueryResult(ResultStateTypes.Success, -1, string.Empty);
                    }

                    var message = $"Plugin {pluginName} already started!";
                    Logger.Log.Info($"DataServiceContract. StartPlugin. {message}");
                    return new DataContractQueryResult(ResultStateTypes.Success, -1, message);
                }
                catch (Exception ex)
                {
                    var message = $"Error occured in Start {pluginName} plugin!";
                    Logger.Log.Error($"DataServiceContract. StartPlugin. Details: {message}. {ex.Message}. Stacktrace: {ex.StackTrace}");
                    return new DataContractQueryResult(ResultStateTypes.Failed, -1, message);
                }
            });
        }

        /// <summary>
        /// Use for Stop Plugin by plugin name
        /// </summary>
        /// <param name="pluginName">Name of the Plugin</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult> StopPlugin(string pluginName)
        {
            Logger.Log.Debug($"DataServiceContract. StopPlugin. Plugin: {pluginName}");

            if (string.IsNullOrWhiteSpace(pluginName))
                throw new ArgumentException("Plugin name is empty.", nameof(pluginName));

            ThrowIfDisposed();

            return await Task.Run(() =>
            {
                try
                {
                    var pluginExists = CheckPluginExists(pluginName);
                    if (pluginExists.ResultState == ResultStateTypes.Failed)
                        return pluginExists;

                    var plugin = _pluginManager.Plugins[pluginName];
                    if (plugin.IsActive)
                    {
                        plugin.PluginData.Stop();
                        plugin.IsActive = false;
                        Logger.Log.Info($"DataServiceContract. StopPlugin. {pluginName} stopped.");
                        return new DataContractQueryResult(ResultStateTypes.Success, -1, string.Empty);
                    }

                    var message = $"Plugin {pluginName} already stopped!";
                    Logger.Log.Info($"DataServiceContract. StopPlugin. {message}");
                    return new DataContractQueryResult(ResultStateTypes.Success, -1, message);
                }
                catch (Exception ex)
                {
                    var message = $"Error occured in Stop {pluginName} plugin!";
                    Logger.Log.Error($"DataServiceContract. StopPlugin. Details: {message}. {ex.Message}. Stacktrace: {ex.StackTrace}");
                    return new DataContractQueryResult(ResultStateTypes.Failed, -1, message);
                }
            });
        }

        /// <summary>
        /// Use for Check current Connection state
        /// </summary>
        /// <returns></returns>
        public async Task<ResultStateTypes> CheckConnection()
        {
            Logger.Log.Debug("DataServiceContract. CheckConnection. Enter");

            if (_disposed)
                return ResultStateTypes.Failed;

            return await Task.FromResult(ResultStateTypes.Success);
        }

        /// <summary>
        /// Use for Check Plugin Exists
        /// </summary>
        /// <param name="pluginName">Name of the Plugin</param>
        /// <returns></returns>
        private DataContractQueryResult CheckPluginExists(string pluginName)
        {
            Logger.Log.Debug($"DataServiceContract. CheckPluginExists. Plugin: {pluginName}");

            if (!_pluginManager.Plugins.ContainsKey(pluginName))
            {
                var message = $"There is no {pluginName} plugin in Plugin collection!";
                Logger.Log.Info($"DataServiceContract. CheckPluginExists. {message}");
                return new DataContractQueryResult(ResultStateTypes.Failed, -1, message);
            }

            return new DataContractQueryResult(ResultStateTypes.Success, -1, string.Empty);
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(DataServiceContract));
        }

        #endregion
    }
}