using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Xml;
using System.Xml.Serialization;

using BP.SDK.Common;
using BP.SDK.Interfaces.Common;
using BP.SDK.Interfaces.Serialize;
using BP.SDK.Log;

namespace BP.SDK.Serialize
{
    /// <summary>
    /// Implements IO File Manager functionality
    /// 
    /// 2017/08/03 - Created, VTyagunov
    /// 2026/12/01 - Modified, VTyagunov
    /// </summary>
    public class FileManager : IFileManager
    {
        #region Variables

        private bool _disposed;
        private readonly IPropertyUtils _objectProperties;
        private readonly IEncipher _encipher;

        #endregion

        #region Constructors

        /// <summary>
        /// Constructor without encryption key. Enciphered I/O methods are unavailable.
        /// </summary>
        public FileManager()
        {
            _objectProperties = new PropertyUtils();
            _encipher = null;
        }

        /// <summary>
        /// Constructor
        /// </summary>
        /// <param name="keyBytes">Encryption key material.</param>
        public FileManager(byte[] keyBytes)
        {
            if (keyBytes == null)
                throw new ArgumentNullException(nameof(keyBytes));

            _objectProperties = new PropertyUtils();
            _encipher = new Encipher(keyBytes);
        }

        #endregion

        #region Methods

        #region IDisposable implementation

        /// <summary>
        /// Implements IDisposable interface
        /// </summary>
        public void Dispose()
        {
            Logger.Log.Debug("FileManager. Dispose");

            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Implements IDisposable interface
        /// </summary>
        /// <param name="disposing">Flag shows is need dispose or not need</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_disposed)
                return;

            if (disposing)
            {
                // No disposable state currently. Kept for future-proofing
            }

            _disposed = true;
        }

        #endregion

        #region Write/Read File Data

        /// <summary>
        /// Use for Write Data to file (UTF8 JSON, atomic).
        /// </summary>
        /// <typeparam name="T">Data type</typeparam>
        /// <param name="t">Data object</param>
        /// <param name="filePath">File path with file name for save</param>
        public void WriteData<T>(T t, string filePath)
        {
            if (t == null)
                throw new ArgumentNullException(nameof(t));

            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path is empty.", nameof(filePath));

            ThrowIfDisposed();

            try
            {
                var bytes = JsonSerializer.SerializeToUtf8Bytes(t);
                WriteAllBytesAtomic(filePath, bytes);
            }
            catch (NotSupportedException ex)
            {
                Logger.Log.Error("FileManager. WriteData. Type is not supported by JSON serializer.", ex);
                throw;
            }
            catch (JsonException ex)
            {
                Logger.Log.Error("FileManager. WriteData. JSON serialization failed.", ex);
                throw;
            }
            catch (IOException ex)
            {
                Logger.Log.Error($"FileManager. WriteData. I/O error for '{filePath}'.", ex);
                throw;
            }
            catch (UnauthorizedAccessException ex)
            {
                Logger.Log.Error($"FileManager. WriteData. Access denied for '{filePath}'.", ex);
                throw;
            }
        }

        /// <summary>
        /// Use for Read Data from file (UTF8 JSON).
        /// </summary>
        /// <typeparam name="T">Data type</typeparam>
        /// <param name="filePath">File path with file name</param>
        /// <returns>Deserialized object, or <c>default(T)</c> if file is missing or invalid.</returns>
        public T ReadData<T>(string filePath) where T : new()
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path is empty.", nameof(filePath));

            ThrowIfDisposed();

            try
            {
                using (var fs = File.OpenRead(filePath))
                {
                    var reader = new Utf8JsonReader(new ReadOnlySpan<byte>(ReadAllBytes(fs)));
                    return JsonSerializer.Deserialize<T>(ref reader);
                }
            }
            catch (FileNotFoundException)
            {
                Logger.Log.Warn($"FileManager. ReadData. File not found: {filePath}");
                return default(T);
            }
            catch (DirectoryNotFoundException)
            {
                Logger.Log.Warn($"FileManager. ReadData. Directory not found: {filePath}");
                return default(T);
            }
            catch (JsonException ex)
            {
                Logger.Log.Error($"FileManager. ReadData. JSON deserialization failed: {filePath}", ex);
                return default(T);
            }
            catch (NotSupportedException ex)
            {
                Logger.Log.Error("FileManager. ReadData. Type is not supported by JSON serializer.", ex);
                return default(T);
            }
            catch (IOException ex)
            {
                Logger.Log.Error($"FileManager. ReadData. I/O error for '{filePath}'.", ex);
                return default(T);
            }
        }

        /// <summary>
        /// Use for Write encoded Data to file.
        /// Stores a JSON dictionary { propertyName: encodedValue }.
        /// </summary>
        /// <typeparam name="T">Data type</typeparam>
        /// <param name="t">Data object</param>
        /// <param name="filePath">File path for save</param>
        public void WriteDataEncipher<T>(T t, string filePath)
        {
            if (t == null)
                throw new ArgumentNullException(nameof(t));

            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path is empty.", nameof(filePath));

            ThrowIfDisposed();
            ThrowIfEncipherUnavailable("WriteDataEncipher");

            try
            {
                var encodedData = new Dictionary<string, string>(StringComparer.Ordinal);
                var orderedTypeProperties = _objectProperties.GetOrderedProperties(t);

                foreach (PropertyInfo property in orderedTypeProperties)
                {
                    var propertyValue = _objectProperties.GetPropertyValue(t, property.Name);
                    var encoded = _encipher.Encode(propertyValue);
                    if (encoded == null)
                    {
                        Logger.Log.Warn($"FileManager. WriteDataEncipher. Property '{property.Name}' failed to encode; stored as empty.");
                        encoded = string.Empty;
                    }

                    encodedData[property.Name] = encoded;
                }

                var bytes = JsonSerializer.SerializeToUtf8Bytes(encodedData);
                WriteAllBytesAtomic(filePath, bytes);
            }
            catch (IOException ex)
            {
                Logger.Log.Error($"FileManager. WriteDataEncipher. I/O error for '{filePath}'.", ex);
                throw;
            }
            catch (UnauthorizedAccessException ex)
            {
                Logger.Log.Error($"FileManager. WriteDataEncipher. Access denied for '{filePath}'.", ex);
                throw;
            }
            catch (Exception ex)
            {
                Logger.Log.Error("FileManager. WriteDataEncipher. Unexpected error.", ex);
                throw;
            }
        }

        /// <summary>
        /// Use for Read encoded Data from file.
        /// Expects a JSON dictionary { propertyName: encodedValue }.
        /// </summary>
        /// <typeparam name="T">Data type</typeparam>
        /// <param name="filePath">File path</param>
        /// <returns>Deserialized object, or <c>default(T)</c> if file is missing or invalid.</returns>
        public T ReadDataEncipher<T>(string filePath) where T : new()
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path is empty.", nameof(filePath));

            ThrowIfDisposed();
            ThrowIfEncipherUnavailable("ReadDataEncipher");

            try
            {
                Dictionary<string, string> encodedData;

                using (var fs = File.OpenRead(filePath))
                {
                    var bytes = ReadAllBytes(fs);
                    var reader = new Utf8JsonReader(new ReadOnlySpan<byte>(bytes));
                    encodedData = JsonSerializer.Deserialize<Dictionary<string, string>>(ref reader);
                }

                if (encodedData == null)
                {
                    Logger.Log.Warn($"FileManager. ReadDataEncipher. Empty payload in '{filePath}'.");
                    return default(T);
                }

                var t = new T();
                var orderedTypeProperties = _objectProperties.GetOrderedProperties(t);
                foreach (PropertyInfo property in orderedTypeProperties)
                {
                    string encoded;
                    if (!encodedData.TryGetValue(property.Name, out encoded))
                    {
                        Logger.Log.Warn($"FileManager. ReadDataEncipher. No stored value for property '{property.Name}'.");
                        continue;
                    }

                    var decoded = _encipher.Decode(encoded);
                    _objectProperties.SetPropertyValue(t, property.Name, decoded);
                }

                return t;
            }
            catch (FileNotFoundException)
            {
                Logger.Log.Warn($"FileManager. ReadDataEncipher. File not found: {filePath}");
                return default(T);
            }
            catch (DirectoryNotFoundException)
            {
                Logger.Log.Warn($"FileManager. ReadDataEncipher. Directory not found: {filePath}");
                return default(T);
            }
            catch (JsonException ex)
            {
                Logger.Log.Error($"FileManager. ReadDataEncipher. JSON deserialization failed: {filePath}", ex);
                return default(T);
            }
            catch (IOException ex)
            {
                Logger.Log.Error($"FileManager. ReadDataEncipher. I/O error for '{filePath}'.", ex);
                return default(T);
            }
            catch (Exception ex)
            {
                Logger.Log.Error("FileManager. ReadDataEncipher. Unexpected error.", ex);
                return default(T);
            }
        }

        #endregion

        #region Write/Read Xml

        /// <summary>
        /// Use for Write Xml to file (atomic).
        /// </summary>
        /// <typeparam name="T">Object type</typeparam>
        /// <param name="t">Object</param>
        /// <param name="filePath">File path</param>
        public void WriteToXmlFile<T>(T t, string filePath)
        {
            if (t == null)
                throw new ArgumentNullException(nameof(t));

            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path is empty.", nameof(filePath));

            ThrowIfDisposed();

            try
            {
                var formatter = new XmlSerializer(typeof(T));
                using (var ms = new MemoryStream())
                {
                    formatter.Serialize(ms, t);
                    WriteAllBytesAtomic(filePath, ms.ToArray());
                }
            }
            catch (InvalidOperationException ex)
            {
                Logger.Log.Error($"FileManager. WriteToXmlFile. XML serialization failed for '{filePath}'.", ex);
                throw;
            }
            catch (IOException ex)
            {
                Logger.Log.Error($"FileManager. WriteToXmlFile. I/O error for '{filePath}'.", ex);
                throw;
            }
            catch (UnauthorizedAccessException ex)
            {
                Logger.Log.Error($"FileManager. WriteToXmlFile. Access denied for '{filePath}'.", ex);
                throw;
            }
        }

        /// <summary>
        /// Use for Read data from Xml file.
        /// </summary>
        /// <typeparam name="T">Object type.</typeparam>
        /// <param name="filePath">File path.</param>
        /// <returns>Deserialized object, or <c>default(T)</c> if file is missing or invalid.</returns>
        public T ReadFromXmlFile<T>(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path is empty.", nameof(filePath));

            ThrowIfDisposed();

            try
            {
                using (var fs = File.OpenRead(filePath))
                {
                    var formatter = new XmlSerializer(typeof(T));
                    return (T)formatter.Deserialize(fs);
                }
            }
            catch (FileNotFoundException)
            {
                Logger.Log.Warn($"FileManager. ReadFromXmlFile. File not found: {filePath}");
                return default(T);
            }
            catch (DirectoryNotFoundException)
            {
                Logger.Log.Warn($"FileManager. ReadFromXmlFile. Directory not found: {filePath}");
                return default(T);
            }
            catch (InvalidOperationException ex)
            {
                Logger.Log.Error($"FileManager. ReadFromXmlFile. XML deserialization failed for '{filePath}'.", ex);
                return default(T);
            }
            catch (IOException ex)
            {
                Logger.Log.Error($"FileManager. ReadFromXmlFile. I/O error for '{filePath}'.", ex);
                return default(T);
            }
        }

        /// <summary>
        /// Use for read Xml file to XmlDocument object (safe: DTD is prohibited).
        /// </summary>
        /// <param name="filePath">File Path</param>
        /// <returns>XmlDocument or <c>null</c> on failure.</returns>
        public XmlDocument ReadXmlDocument(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path is empty.", nameof(filePath));

            ThrowIfDisposed();

            try
            {
                if (!File.Exists(filePath))
                {
                    Logger.Log.Warn($"FileManager. ReadXmlDocument. File not found: {filePath}");
                    return null;
                }

                var settings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null
                };

                using (var fs = File.OpenRead(filePath))
                using (var reader = XmlReader.Create(fs, settings))
                {
                    var xmlDocument = new XmlDocument { XmlResolver = null };
                    xmlDocument.Load(reader);
                    return xmlDocument;
                }
            }
            catch (XmlException ex)
            {
                Logger.Log.Error($"FileManager. ReadXmlDocument. Malformed XML in '{filePath}'.", ex);
                return null;
            }
            catch (IOException ex)
            {
                Logger.Log.Error($"FileManager. ReadXmlDocument. I/O error for '{filePath}'.", ex);
                return null;
            }
        }

        #endregion

        #region Helpers

        private static byte[] ReadAllBytes(FileStream fs)
        {
            long length = fs.Length;
            if (length > int.MaxValue)
                throw new IOException($"File is too large: {length} bytes.");

            var buffer = new byte[length];
            int offset = 0;
            while (offset < buffer.Length)
            {
                int read = fs.Read(buffer, offset, buffer.Length - offset);
                if (read == 0)
                    break;
                offset += read;
            }

            if (offset != buffer.Length)
            {
                var actual = new byte[offset];
                Buffer.BlockCopy(buffer, 0, actual, 0, offset);
                return actual;
            }

            return buffer;
        }

        private static void WriteAllBytesAtomic(string filePath, byte[] bytes)
        {
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            var tempPath = Path.Combine(directory ?? ".", Path.GetRandomFileName());

            try
            {
                using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }

                if (File.Exists(filePath))
                {
                    try
                    {
                        File.Replace(tempPath, filePath, null);
                    }
                    catch (PlatformNotSupportedException)
                    {
                        File.Delete(filePath);
                        File.Move(tempPath, filePath);
                    }
                    catch (IOException)
                    {
                        File.Delete(filePath);
                        File.Move(tempPath, filePath);
                    }
                }
                else
                {
                    File.Move(tempPath, filePath);
                }
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); }
                    catch (Exception ex)
                    {
                        Logger.Log.Warn($"FileManager. WriteAllBytesAtomic. Failed to delete temp file: {ex.Message}");
                    }
                }
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(FileManager));
        }

        private void ThrowIfEncipherUnavailable(string operation)
        {
            if (_encipher == null)
                throw new InvalidOperationException($"FileManager. {operation}. Encryption is not configured: construct FileManager with a key to use enciphered I/O.");
        }

        #endregion

        #endregion
    }
}