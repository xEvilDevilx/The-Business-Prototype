using System;
using System.ServiceModel;
using System.Xml;

using BP.DataService.WinService.Interfaces;
using BP.SDK.Log;

namespace BP.DataService.Common
{
    /// <summary>
    /// Implements Data Service Client Plugin functionality
    /// 
    /// 2018/09/30 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    /// <typeparam name="T">Type of the plugin interface</typeparam>
    public class DataServiceClientPlugin<T> : IDataServiceClientPlugin, IDisposable
    {
        #region Variables

        private bool _disposed;
        private ChannelFactory<T> _channelFactory;

        // TODO: Move to settngs
        private const int _inactivityTimeout = 5;
        private const int _receiveTimeout = 5;
        private const int _sendTimeout = 5;
        private const string _dataServiceHostUri = "net.tcp://localhost:9002/";

        #endregion

        #region Properties

        /// <summary>Object of the T type</summary>
        public T TObject { get; private set; }

        /// <summary>State of the connection to the Data Service host</summary>
        public CommunicationState State
        {
            get
            {
                if (_channelFactory == null)
                    return CommunicationState.Closed;
                return _channelFactory.State;
            }
        }

        #endregion

        #region Methods

        /// <summary>
        /// Use for a Dispose current object
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            Logger.Log.Debug($"DataServiceClientPlugin<{typeof(T).Name}>. Dispose. Enter");

            Disconnect();
            _disposed = true;
            GC.SuppressFinalize(this);

            Logger.Log.Debug($"DataServiceClientPlugin<{typeof(T).Name}>. Dispose. Exit");
        }

        /// <summary>
        /// Use for Connect to Data Service Plugin host
        /// </summary>
        public void Connect()
        {
            ThrowIfDisposed();

            try
            {
                Logger.Log.Debug($"DataServiceClientPlugin<{typeof(T).Name}>. Connect. Enter");

                var quotas = new XmlDictionaryReaderQuotas
                {
                    MaxStringContentLength = int.MaxValue
                };

                var reliableSession = new OptionalReliableSession
                {
                    InactivityTimeout = TimeSpan.FromMinutes(_inactivityTimeout)
                };

                var binding = new NetTcpBinding(SecurityMode.Message)
                {
                    MaxBufferPoolSize = int.MaxValue,
                    MaxBufferSize = int.MaxValue,
                    MaxReceivedMessageSize = int.MaxValue,
                    ReaderQuotas = quotas,
                    ReceiveTimeout = TimeSpan.FromMinutes(_receiveTimeout),
                    ReliableSession = reliableSession,
                    SendTimeout = TimeSpan.FromMinutes(_sendTimeout)
                };
                binding.Security.Message.ClientCredentialType = MessageCredentialType.Windows;
                binding.Security.Transport.ClientCredentialType = TcpClientCredentialType.Windows;
                binding.Security.Transport.ProtectionLevel = System.Net.Security.ProtectionLevel.EncryptAndSign;

                var type = typeof(T);
                var endpoint = new EndpointAddress(new Uri(new Uri(_dataServiceHostUri.TrimEnd('/', '\\') + "/"), typeof(T).Name));

                _channelFactory = new ChannelFactory<T>(binding, endpoint);
                _channelFactory.Credentials.Windows.ClientCredential.Domain = string.Empty;
                _channelFactory.Credentials.Windows.ClientCredential.UserName = string.Empty;
                _channelFactory.Credentials.Windows.ClientCredential.Password = string.Empty;

                _channelFactory.Closed += OnClosed;
                _channelFactory.Closing += OnClosing;
                _channelFactory.Faulted += OnFaulted;
                _channelFactory.Opened += OnOpened;
                _channelFactory.Opening += OnOpening;

                TObject = _channelFactory.CreateChannel();

                Logger.Log.Info($"DataServiceClientPlugin<{typeof(T).Name}>. Connect. {_channelFactory.Endpoint} Channel created.");
            }
            catch (Exception ex)
            {
                Logger.Log.Error($"DataServiceClientPlugin<{typeof(T).Name}>. Connect. Details: {ex.Message}. Stacktrace: {ex.StackTrace}");
                Disconnect();
                TObject = default(T);
                throw;
            }
        }

        /// <summary>
        /// Use for Disconnect from Data Service Plugin host
        /// </summary>
        public void Disconnect()
        {
            try
            {
                Logger.Log.Debug($"DataServiceClientPlugin<{typeof(T).Name}>. Disconnect. Enter");

                if (_channelFactory == null)
                    return;

                var state = _channelFactory.State;
                if (state == CommunicationState.Faulted)
                {
                    Abort();
                }
                else if (state != CommunicationState.Closed)
                {
                    Close();
                }

                Logger.Log.Info($"DataServiceClientPlugin<{typeof(T).Name}>. Disconnect. Channel closed.");
            }
            catch (Exception ex)
            {
                Logger.Log.Error($"DataServiceClientPlugin<{typeof(T).Name}>. Disconnect. Details: {ex.Message}. Stacktrace: {ex.StackTrace}");
                Abort();
            }
            finally
            {
                TObject = default(T);
                _channelFactory = null;
            }
        }

        private void Abort()
        {
            try
            {
                Logger.Log.Debug($"DataServiceClientPlugin<{typeof(T).Name}>. Abort. Enter");
                _channelFactory?.Abort();
            }
            catch (Exception ex)
            {
                Logger.Log.Error($"DataServiceClientPlugin<{typeof(T).Name}>. Abort. Details: {ex.Message}. Stacktrace: {ex.StackTrace}");
            }
        }

        private void Close()
        {
            try
            {
                Logger.Log.Debug($"DataServiceClientPlugin<{typeof(T).Name}>. Close. Enter");
                _channelFactory?.Close();
            }
            catch (Exception ex)
            {
                Logger.Log.Error($"DataServiceClientPlugin<{typeof(T).Name}>. Close. Details: {ex.Message}. Stacktrace: {ex.StackTrace}");
            }
        }

        #region Events

        private void OnOpening(object sender, EventArgs e)
        {
            Logger.Log.Debug($"DataServiceClientPlugin<{typeof(T).Name}>. OnOpening");
        }

        private void OnOpened(object sender, EventArgs e)
        {
            Logger.Log.Debug($"DataServiceClientPlugin<{typeof(T).Name}>. OnOpened");
        }

        private void OnClosing(object sender, EventArgs e)
        {
            Logger.Log.Debug($"DataServiceClientPlugin<{typeof(T).Name}>. OnClosing");
        }

        private void OnClosed(object sender, EventArgs e)
        {
            Logger.Log.Debug($"DataServiceClientPlugin<{typeof(T).Name}>. OnClosed");
            TObject = default(T);
        }

        private void OnFaulted(object sender, EventArgs e)
        {
            Logger.Log.Debug($"DataServiceClientPlugin<{typeof(T).Name}>. OnFaulted");
            TObject = default(T);
        }

        #endregion

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException($"DataServiceClientPlugin<{typeof(T).Name}>");
        }

        #endregion
    }
}