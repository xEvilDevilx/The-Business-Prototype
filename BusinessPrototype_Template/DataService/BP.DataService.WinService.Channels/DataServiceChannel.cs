using System;
using System.Threading.Tasks;

using BP.DataService.Base;
using BP.DataService.Common;
using BP.DataService.Interfaces;
using BP.SDK.Base.Enums;
using BP.SDK.Log;

namespace BP.DataService.WinService.Channels
{
    /// <summary>
    /// Presents Data Service Channel functionality
    /// 
    /// 2018/09/30 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    public class DataServiceChannel : DataServiceClientPlugin<IDataServiceContract>, IDataServiceContract
    {
        #region Methods

        /// <summary>
        /// Use for Start Plugin by plugin name
        /// </summary>
        /// <param name="pluginName">Name of the Plugin</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult> StartPlugin(string pluginName)
        {
            Logger.Log.Debug("DataServiceChannel. StartPlugin. Enter");

            if (string.IsNullOrWhiteSpace(pluginName))
                throw new ArgumentException("Plugin name is empty.", nameof(pluginName));

            if (TObject == null)
                throw new InvalidOperationException("DataServiceChannel is not connected. Call Connect() first.");

            return await TObject.StartPlugin(pluginName);
        }

        /// <summary>
        /// Use for Stop Plugin by plugin name
        /// </summary>
        /// <param name="pluginName">Name of the Plugin</param>
        /// <returns></returns>
        public async Task<DataContractQueryResult> StopPlugin(string pluginName)
        {
            Logger.Log.Debug("DataServiceChannel. StopPlugin. Enter");

            if (string.IsNullOrWhiteSpace(pluginName))
                throw new ArgumentException("Plugin name is empty.", nameof(pluginName));

            if (TObject == null)
                throw new InvalidOperationException("DataServiceChannel is not connected. Call Connect() first.");

            return await TObject.StopPlugin(pluginName);
        }

        /// <summary>
        /// Use for Check current Connection state
        /// </summary>
        /// <returns></returns>
        public async Task<ResultStateTypes> CheckConnection()
        {
            Logger.Log.Debug("DataServiceChannel. CheckConnection. Enter");

            if (TObject == null)
                return ResultStateTypes.Failed;

            return await TObject.CheckConnection();
        }

        #endregion
    }
}