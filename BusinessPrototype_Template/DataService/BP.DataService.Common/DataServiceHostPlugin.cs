using System;
using System.Net.Security;
using System.ServiceModel;
using System.ServiceModel.Description;
using System.Xml;

using BP.DataLayer.Databases.Base;
using BP.DataService.WinService.Interfaces;
using BP.SDK.Log;

namespace BP.DataService.Common
{
    /// <summary>
    /// Implements Data Service Plugin functionality
    /// 
    /// 2018/09/27 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    /// <typeparam name="T">Type of the plugin interface</typeparam>
    public abstract class DataServiceHostPlugin<T> : IDataServiceHostPlugin
    {
        #region Variables

        private static readonly string TypeName = typeof(T).Name;

        private bool _disposed;
        private ServiceHost _serviceHost;

        // TODO: Move to settngs
        private const string _dataServiceHostUri = "net.tcp://localhost:9002/";

        #endregion

        #region Properties

        /// <summary>
        /// Connection Settings
        /// </summary>
        public ConnectionSettingsExt ConnectionSettings { get; private set; }

        #endregion

        #region Methods

        /// <summary>
        /// Use for Start Plugin host
        /// </summary>
        /// <param name="connectionSettings">Connection Settings</param>
        public void Start(ConnectionSettingsExt connectionSettings)
        {
            Logger.Log.Debug($"DataServiceHostPlugin<{TypeName}>. Start. Enter");

            ThrowIfDisposed();

            if (connectionSettings == null)
                throw new ArgumentNullException(nameof(connectionSettings),
                    "Connection Settings in the Start method parameter of the Data Service Host Plugin is null!");

            ConnectionSettings = connectionSettings;

            try
            {
                if (_serviceHost != null)
                {
                    try { _serviceHost.Close(); }
                    catch (Exception ex)
                    {
                        Logger.Log.Warn($"DataServiceHostPlugin<{TypeName}>. Start. Failed to close existing host: {ex.Message}");
                        _serviceHost.Abort();
                    }
                    finally
                    {
                        _serviceHost = null;
                    }
                }

                var addressBase = new[] { new Uri(new Uri(_dataServiceHostUri.TrimEnd('/', '\\') + "/"), typeof(T).Name) };

                _serviceHost = new ServiceHost(this, addressBase);

                var serviceThrottlingBehavior = new ServiceThrottlingBehavior
                {
                    MaxConcurrentCalls = 500,
                    MaxConcurrentInstances = 500,
                    MaxConcurrentSessions = 50
                };

                _serviceHost.Description.Behaviors.Add(new ServiceMetadataBehavior());
                _serviceHost.Description.Behaviors.Add(serviceThrottlingBehavior);

                var debugBehavior = _serviceHost.Description.Behaviors.Find<ServiceDebugBehavior>();
                if (debugBehavior == null)
                {
                    debugBehavior = new ServiceDebugBehavior();
                    _serviceHost.Description.Behaviors.Add(debugBehavior);
                }
                debugBehavior.IncludeExceptionDetailInFaults = true;

                var netTcpBinding = new NetTcpBinding
                {
                    MaxBufferSize = int.MaxValue,
                    MaxReceivedMessageSize = int.MaxValue,
                    ReaderQuotas = new XmlDictionaryReaderQuotas { MaxStringContentLength = int.MaxValue },
                    ReceiveTimeout = TimeSpan.MaxValue,
                    ReliableSession = new OptionalReliableSession { InactivityTimeout = TimeSpan.MaxValue },
                    SendTimeout = TimeSpan.FromSeconds(60)
                };

                netTcpBinding.Security.Mode = SecurityMode.Message;
                netTcpBinding.Security.Transport.ClientCredentialType = TcpClientCredentialType.Windows;
                netTcpBinding.Security.Message.ClientCredentialType = MessageCredentialType.Windows;
                netTcpBinding.Security.Transport.ProtectionLevel = ProtectionLevel.EncryptAndSign;

                _serviceHost.AddServiceEndpoint(typeof(T), netTcpBinding, addressBase[0]);
                _serviceHost.AddServiceEndpoint(typeof(IMetadataExchange), MetadataExchangeBindings.CreateMexTcpBinding(), "mex");
                _serviceHost.Open();

                Logger.Log.Info($"DataServiceHostPlugin<{TypeName}>. Start. {_serviceHost.BaseAddresses[0]} host started.");
            }
            catch (Exception ex)
            {
                Logger.Log.Error($"DataServiceHostPlugin<{TypeName}>. Start. Details: {ex.Message}. Stacktrace: {ex.StackTrace}");
                _serviceHost?.Abort();
                _serviceHost = null;
                throw;
            }
        }

        /// <summary>
        /// Use for Stop Plugin host
        /// </summary>
        public void Stop()
        {
            Logger.Log.Debug($"DataServiceHostPlugin<{TypeName}>. Stop. Enter");

            try
            {
                if (_serviceHost != null)
                {
                    var address = _serviceHost.BaseAddresses.Count > 0 ? _serviceHost.BaseAddresses[0].ToString() : "<unknown>";

                    try
                    {
                        _serviceHost.Close();
                    }
                    catch (Exception ex)
                    {
                        Logger.Log.Warn($"DataServiceHostPlugin<{TypeName}>. Stop. Close failed, aborting: {ex.Message}");
                        _serviceHost.Abort();
                    }
                    finally
                    {
                        _serviceHost = null;
                    }

                    Logger.Log.Info($"DataServiceHostPlugin<{TypeName}>. Stop. {address} host stopped.");
                }

                ConnectionSettings = null;
            }
            catch (Exception ex)
            {
                Logger.Log.Error($"DataServiceHostPlugin<{TypeName}>. Stop. Details: {ex.Message}. Stacktrace: {ex.StackTrace}");
                throw;
            }
        }

        /// <summary>
        /// Use for Dispose current object
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            try
            {
                Stop();
            }
            catch (Exception ex)
            {
                Logger.Log.Error($"DataServiceHostPlugin<{TypeName}>. Dispose. Failed to stop host: {ex.Message}");
            }
            finally
            {
                _disposed = true;
                GC.SuppressFinalize(this);
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException($"DataServiceHostPlugin<{TypeName}>");
        }

        #endregion
    }
}