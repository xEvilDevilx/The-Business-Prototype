using System;

namespace BP.SDK.Base.Plugins
{
    /// <summary>
    /// Presents Plugin object
    /// 
    /// 2018/09/21 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    /// <typeparam name="T">Type of the Plugin</typeparam>
    public class Plugin<T> : IDisposable
    {
        private bool _disposed;

        /// <summary>Name of the Plugin</summary>
        public string PluginName { get; set; }
        /// <summary>Name of the Plugin File</summary>
        public string PluginFileName { get; set; }
        /// <summary>Data of the Plugin</summary>
        public T PluginData { get; set; }
        /// <summary>Status of the plugin activity</summary>
        public bool IsActive { get; set; }

        /// <summary>
        /// Use for Dispose Plugin object
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            try
            {
                var disposable = PluginData as IDisposable;
                disposable?.Dispose();
            }
            finally
            {
                PluginName = string.Empty;
                PluginFileName = string.Empty;
                PluginData = default(T);
                IsActive = false;
                _disposed = true;
            }

            GC.SuppressFinalize(this);
        }
    }
}