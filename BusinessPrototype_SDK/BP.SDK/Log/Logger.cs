using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

using log4net;
using log4net.Config;

namespace BP.SDK.Log
{
    /// <summary>
    /// Implements static class for log4net using
    /// 
    /// 2016/12/21 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    /// <remarks>
    /// Call <see cref="InitLogger()"/> (or one of its overloads) once at startup,
    /// or add <c>[assembly: XmlConfigurator]</c> in AssemblyInfo.
    /// </remarks>
    public static class Logger
    {
        #region Variables

        private static readonly object _syncRoot = new object();
        private static readonly ILog _log = LogManager.GetLogger(typeof(Logger));
        private static int _initialized;
        private static bool _watching;

        #endregion

        #region Properties

        /// <summary>
        /// Get logger object
        /// </summary>
        public static ILog Log
        {
            get { return _log; }
        }

        #endregion

        #region Init

        /// <summary>
        /// Using for initialization of Logger (default log4net config discovery).
        /// </summary>
        public static void InitLogger()
        {
            InitCore(() => XmlConfigurator.Configure(), watchFile: null);
        }

        /// <summary>
        /// Using for initialization of Logger from the specified config file.
        /// </summary>
        /// <param name="configFilePath">Path to the log4net config file.</param>
        public static void InitLogger(string configFilePath)
        {
            if (string.IsNullOrWhiteSpace(configFilePath))
                throw new ArgumentException("Config file path is empty.", nameof(configFilePath));

            var file = new FileInfo(configFilePath);
            if (!file.Exists)
                throw new FileNotFoundException("log4net config file was not found.", configFilePath);

            InitCore(() => XmlConfigurator.Configure(file), watchFile: null);
        }

        /// <summary>
        /// Using for initialization of Logger from the specified config file with change watching.
        /// </summary>
        /// <param name="configFilePath">Path to the log4net config file.</param>
        public static void InitLoggerAndWatch(string configFilePath)
        {
            if (string.IsNullOrWhiteSpace(configFilePath))
                throw new ArgumentException("Config file path is empty.", nameof(configFilePath));

            var file = new FileInfo(configFilePath);
            if (!file.Exists)
                throw new FileNotFoundException("log4net config file was not found.", configFilePath);

            InitCore(() => XmlConfigurator.ConfigureAndWatch(file), watchFile: file.FullName);
        }

        private static void InitCore(Action configureAction, string watchFile)
        {
            lock (_syncRoot)
            {
                if (Interlocked.CompareExchange(ref _initialized, 1, 0) != 0)
                {
                    // Already initialized
                    return;
                }

                try
                {
                    configureAction();

                    // Detect the "silent NullLogger" case: if no appenders are configured
                    // for the repository, logging will be a no-op
                    var repository = LogManager.GetRepository();
                    if (repository != null && repository.GetAppenders().Length == 0)
                    {
                        var message = $"Logger. InitCore. log4net has no appenders configured; logging will be a no-op.{(watchFile != null ? $" Config: {watchFile}" : string.Empty)}";
                        Trace.WriteLine(message);
                        Trace.Flush();
                    }
                    else
                    {
                        Trace.WriteLine($"Logger. InitCore. log4net initialized{(watchFile != null ? $" (watching {watchFile})" : string.Empty)}.");
                    }

                    _watching = watchFile != null;
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"Logger. InitCore. Failed to configure log4net: {ex}");
                    Trace.Flush();

                    // Allow a retry on next call
                    Interlocked.Exchange(ref _initialized, 0);
                    throw;
                }
            }
        }

        #endregion

        #region Factory

        /// <summary>
        /// Returns a logger named after <paramref name="type"/>.
        /// </summary>
        public static ILog GetLogger(Type type)
        {
            if (type == null)
                throw new ArgumentNullException(nameof(type));

            return LogManager.GetLogger(type);
        }

        /// <summary>
        /// Returns a logger with the specified name.
        /// </summary>
        public static ILog GetLogger(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Logger name is empty.", nameof(name));

            return LogManager.GetLogger(name);
        }

        #endregion

        #region Shutdown

        /// <summary>
        /// Flushes and shuts down the log4net repository.
        /// Useful for tests and console apps; do not call from web apps on each request.
        /// </summary>
        public static void Shutdown()
        {
            lock (_syncRoot)
            {
                try
                {
                    LogManager.Shutdown();
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"Logger. Shutdown. Failed to shut down log4net: {ex.Message}");
                }
                finally
                {
                    _watching = false;
                    Interlocked.Exchange(ref _initialized, 0);
                }
            }
        }

        /// <summary>True if a config-file watcher is active.</summary>
        public static bool IsWatching
        {
            get { return _watching; }
        }

        #endregion
    }
}