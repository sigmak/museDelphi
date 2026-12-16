using System;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;

namespace MuseDelphi.Indy
{
    /// <summary>
    /// Indy TIdTCPClient compatibility (subset). Indy uses a blocking
    /// model, so this facade is synchronous on top of .NET sockets.
    /// </summary>
    public class TIdTCPClient : IDisposable
    {
        private TcpClient _client;
        private StreamReader _reader;
        private StreamWriter _writer;

        public string Host { get; set; } = "";
        public int Port { get; set; }

        public bool Connected
        {
            get { return _client != null && _client.Connected; }
        }

        public void Connect()
        {
            Disconnect();
            _client = new TcpClient();
            _client.Connect(Host, Port);
            NetworkStream stream = _client.GetStream();
            _reader = new StreamReader(stream, Encoding.UTF8);
            _writer = new StreamWriter(stream, Encoding.UTF8);
            _writer.AutoFlush = true;
        }

        public void Disconnect()
        {
            if (_writer != null) { _writer.Dispose(); _writer = null; }
            if (_reader != null) { _reader.Dispose(); _reader = null; }
            if (_client != null) { _client.Dispose(); _client = null; }
        }

        public void WriteLn(string s)
        {
            if (_writer == null) throw new InvalidOperationException("Not connected");
            _writer.WriteLine(s ?? "");
        }

        public string ReadLn()
        {
            if (_reader == null) throw new InvalidOperationException("Not connected");
            return _reader.ReadLine() ?? "";
        }

        public void Dispose()
        {
            Disconnect();
        }
    }

    /// <summary>Indy TIdHTTP compatibility (subset: synchronous Get).</summary>
    public class TIdHTTP : IDisposable
    {
        private readonly HttpClient _http = new HttpClient();

        public string Get(string url)
        {
            return _http.GetStringAsync(url).GetAwaiter().GetResult();
        }

        public void Dispose()
        {
            _http.Dispose();
        }
    }
}
