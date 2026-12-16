using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using MuseDelphi.Runtime;

namespace MuseDelphi.Indy
{
    /// <summary>Base Indy exception (EIdException in Delphi).</summary>
    public class EIdException : MuseDelphi.Runtime.Exception
    {
        public EIdException() { }
        public EIdException(string message) : base(message) { }
    }

    internal static class IndyUtil
    {
        // No BOM: a BOM would corrupt the first FTP/SMTP/POP3 command.
        internal static readonly Encoding Utf8 = new UTF8Encoding(false);

        internal static TcpClient ConnectTcp(string host, int port,
            int timeoutMs)
        {
            var client = new TcpClient();
            try
            {
                if (timeoutMs > 0)
                {
                    IAsyncResult result = client.BeginConnect(host, port,
                        null, null);
                    if (!result.AsyncWaitHandle.WaitOne(timeoutMs))
                        throw new TimeoutException(
                            "Connect timed out: " + host + ":" + port);
                    client.EndConnect(result);
                }
                else
                {
                    client.Connect(host, port);
                }
                return client;
            }
            catch
            {
                client.Dispose();
                throw;
            }
        }

        // "Name <a@b>" -> "a@b"; a bare address stays as is.
        internal static string ExtractAddress(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            int lt = text.IndexOf('<');
            int gt = text.IndexOf('>');
            if (lt >= 0 && gt > lt)
                return text.Substring(lt + 1, gt - lt - 1).Trim();
            return text.Trim();
        }

        internal static void CopyStream(Stream from, Stream to)
        {
            byte[] buffer = new byte[8192];
            int read;
            while ((read = from.Read(buffer, 0, buffer.Length)) > 0)
                to.Write(buffer, 0, read);
            to.Flush();
        }
    }

    /// <summary>
    /// Indy IOHandler 자리 (subset). The plain handler passes the
    /// socket stream through; the SSL handler below wraps it.
    /// After Connect, ReadLn/WriteLn on the handler talk over the
    /// same connection (Indy 10 style: Connection.IOHandler.ReadLn).
    /// </summary>
    public class TIdIOHandler
    {
        internal StreamReader Reader;
        internal StreamWriter Writer;

        public virtual Stream WrapStream(Stream stream, string host)
        {
            return stream;
        }

        internal void Attach(StreamReader reader, StreamWriter writer)
        {
            Reader = reader;
            Writer = writer;
        }

        public string ReadLn()
        {
            if (Reader == null)
                throw new InvalidOperationException("Not connected");
            string line = Reader.ReadLine();
            if (line == null)
                throw new EIdException("Connection closed");
            return line;
        }

        public void WriteLn(string s)
        {
            if (Writer == null)
                throw new InvalidOperationException("Not connected");
            Writer.WriteLine(s ?? "");
        }

        public void Write(string s)
        {
            if (Writer == null)
                throw new InvalidOperationException("Not connected");
            Writer.Write(s ?? "");
        }
    }

    /// <summary>
    /// TIdSSLIOHandlerSocketOpenSSL 자리: wraps the socket in an
    /// SslStream (implicit TLS, default certificate validation).
    /// TODO: SSLOptions (cert files, verify mode) and explicit TLS
    /// (STARTTLS / utUseExplicitTLS) are not implemented yet.
    /// </summary>
    public class TIdSSLIOHandlerSocketOpenSSL : TIdIOHandler
    {
        // Assigning this handler implies TLS, so default is true
        // (unlike Indy's utNoTLSSupport default).
        public bool UseTLS { get; set; } = true;
        // SNI / certificate host name; empty means the connect host.
        public string Host { get; set; } = "";

        public override Stream WrapStream(Stream stream, string host)
        {
            if (!UseTLS) return stream;
            var ssl = new SslStream(stream, false);
            ssl.AuthenticateAsClient(
                string.IsNullOrEmpty(Host) ? host : Host);
            return ssl;
        }
    }

    // Shared line-oriented connection for the FTP/SMTP/POP3 clients.
    internal class LineConnection
    {
        internal TcpClient Client;
        internal StreamReader Reader;
        internal StreamWriter Writer;

        internal bool Connected
        {
            get { return Client != null && Client.Connected; }
        }

        internal static LineConnection Connect(string host, int port,
            int connectTimeout, int readTimeout, TIdIOHandler ioHandler)
        {
            var conn = new LineConnection();
            conn.Client = IndyUtil.ConnectTcp(host, port, connectTimeout);
            Stream stream = conn.Client.GetStream();
            if (readTimeout > 0) stream.ReadTimeout = readTimeout;
            if (ioHandler != null)
                stream = ioHandler.WrapStream(stream, host);
            conn.Reader = new StreamReader(stream, IndyUtil.Utf8);
            conn.Writer = new StreamWriter(stream, IndyUtil.Utf8);
            conn.Writer.AutoFlush = true;
            if (ioHandler != null) ioHandler.Attach(conn.Reader, conn.Writer);
            return conn;
        }

        internal string ReadLine()
        {
            string line = Reader.ReadLine();
            if (line == null)
                throw new EIdException("Connection closed");
            return line;
        }

        internal void WriteLine(string s)
        {
            Writer.WriteLine(s ?? "");
        }

        internal void Close()
        {
            try { if (Writer != null) Writer.Dispose(); } catch { }
            try { if (Reader != null) Reader.Dispose(); } catch { }
            try { if (Client != null) Client.Dispose(); } catch { }
            Writer = null;
            Reader = null;
            Client = null;
        }
    }

    /// <summary>
    /// Indy TIdTCPClient compatibility (subset). Indy uses a blocking
    /// model, so this facade is synchronous on top of .NET sockets.
    /// ReadLn raises EIdException when the peer closes, like Indy.
    /// </summary>
    public class TIdTCPClient : IDisposable
    {
        private TcpClient _client;
        private StreamReader _reader;
        private StreamWriter _writer;
        private TIdIOHandler _ioHandler = new TIdIOHandler();

        public string Host { get; set; } = "";
        public int Port { get; set; }
        // Milliseconds; 0 means the OS default / no read timeout.
        public int ConnectTimeout { get; set; }
        public int ReadTimeout { get; set; }

        public TIdIOHandler IOHandler
        {
            get { return _ioHandler; }
            set { _ioHandler = value ?? new TIdIOHandler(); }
        }

        public bool Connected
        {
            get { return _client != null && _client.Connected; }
        }

        public void Connect()
        {
            Disconnect();
            _client = IndyUtil.ConnectTcp(Host, Port, ConnectTimeout);
            Stream stream = _client.GetStream();
            if (ReadTimeout > 0) stream.ReadTimeout = ReadTimeout;
            stream = _ioHandler.WrapStream(stream, Host);
            _reader = new StreamReader(stream, IndyUtil.Utf8);
            _writer = new StreamWriter(stream, IndyUtil.Utf8);
            _writer.AutoFlush = true;
            _ioHandler.Attach(_reader, _writer);
        }

        public void Disconnect()
        {
            try { if (_writer != null) _writer.Dispose(); } catch { }
            try { if (_reader != null) _reader.Dispose(); } catch { }
            try { if (_client != null) _client.Dispose(); } catch { }
            _writer = null;
            _reader = null;
            _client = null;
        }

        public void WriteLn(string s)
        {
            if (_writer == null)
                throw new InvalidOperationException("Not connected");
            _writer.WriteLine(s ?? "");
        }

        public void Write(string s)
        {
            if (_writer == null)
                throw new InvalidOperationException("Not connected");
            _writer.Write(s ?? "");
        }

        public string ReadLn()
        {
            if (_reader == null)
                throw new InvalidOperationException("Not connected");
            string line = _reader.ReadLine();
            if (line == null)
                throw new EIdException("Connection closed");
            return line;
        }

        public string ReadString(int count)
        {
            if (_reader == null)
                throw new InvalidOperationException("Not connected");
            var sb = new StringBuilder();
            while (sb.Length < count)
            {
                int c = _reader.Read();
                if (c < 0) break;
                sb.Append((char)c);
            }
            return sb.ToString();
        }

        public char ReadChar()
        {
            if (_reader == null)
                throw new InvalidOperationException("Not connected");
            int c = _reader.Read();
            if (c < 0) throw new EIdException("Connection closed");
            return (char)c;
        }

        public void Dispose()
        {
            Disconnect();
        }
    }

    /// <summary>
    /// One accepted server connection. Both Indy 9 style
    /// (Connection.ReadLn) and Indy 10 style
    /// (Connection.IOHandler.ReadLn) work.
    /// </summary>
    public class TIdTCPConnection
    {
        private readonly TcpClient _client;
        private readonly StreamReader _reader;
        private readonly StreamWriter _writer;
        private readonly TIdIOHandler _ioHandler = new TIdIOHandler();

        internal TIdTCPConnection(TcpClient client)
        {
            _client = client;
            NetworkStream stream = client.GetStream();
            _reader = new StreamReader(stream, IndyUtil.Utf8);
            _writer = new StreamWriter(stream, IndyUtil.Utf8);
            _writer.AutoFlush = true;
            _ioHandler.Attach(_reader, _writer);
        }

        public TIdIOHandler IOHandler
        {
            get { return _ioHandler; }
        }

        public bool Connected
        {
            get { return _client != null && _client.Connected; }
        }

        public string ReadLn()
        {
            return _ioHandler.ReadLn();
        }

        public void WriteLn(string s)
        {
            _ioHandler.WriteLn(s);
        }

        public void Write(string s)
        {
            _ioHandler.Write(s);
        }

        public string ReadString(int count)
        {
            var sb = new StringBuilder();
            while (sb.Length < count)
            {
                int c = _reader.Read();
                if (c < 0) break;
                sb.Append((char)c);
            }
            return sb.ToString();
        }

        public char ReadChar()
        {
            int c = _reader.Read();
            if (c < 0) throw new EIdException("Connection closed");
            return (char)c;
        }

        public void Disconnect()
        {
            try { _writer.Dispose(); } catch { }
            try { _reader.Dispose(); } catch { }
            try { _client.Dispose(); } catch { }
        }
    }

    // Delphi 7 ships Indy 9, where the handler receives a
    // TIdPeerThread; Indy 10 renamed it to TIdContext. The event
    // delegate takes TIdContext, and a handler declared the Indy 9
    // way (AThread: TIdPeerThread) still binds, because delegate
    // parameter types are contravariant and TIdContext derives from
    // TIdPeerThread. Both expose Connection.
    public class TIdPeerThread
    {
        public TIdTCPConnection Connection { get; internal set; }
    }

    public class TIdContext : TIdPeerThread
    {
        internal TIdContext(TIdTCPConnection connection)
        {
            Connection = connection;
        }
    }

    public delegate void TIdServerThreadEvent(TIdContext context);

    /// <summary>
    /// Indy TIdTCPServer compatibility (subset): one thread per
    /// connection, OnExecute called in a loop while connected
    /// (the handler is expected to block on reads, as in Indy).
    /// Setting Active starts/stops the listener.
    /// </summary>
    public class TIdTCPServer : IDisposable
    {
        private TcpListener _listener;
        private Thread _acceptThread;
        private volatile bool _active;
        private readonly List<TcpClient> _clients =
            new List<TcpClient>();

        public int DefaultPort { get; set; }
        public TIdServerThreadEvent OnExecute { get; set; }
        public TIdServerThreadEvent OnConnect { get; set; }
        public TIdServerThreadEvent OnDisconnect { get; set; }

        public bool Active
        {
            get { return _active; }
            set
            {
                if (value == _active) return;
                if (value) Start();
                else Stop();
            }
        }

        private void Start()
        {
            _listener = new TcpListener(IPAddress.Any, DefaultPort);
            _listener.Start();
            _active = true;
            _acceptThread = new Thread(AcceptLoop);
            _acceptThread.IsBackground = true;
            _acceptThread.Start();
        }

        private void Stop()
        {
            _active = false;
            if (_listener != null)
            {
                try { _listener.Stop(); } catch { }
                _listener = null;
            }
            List<TcpClient> clients;
            lock (_clients)
            {
                clients = new List<TcpClient>(_clients);
                _clients.Clear();
            }
            foreach (TcpClient client in clients)
            {
                try { client.Dispose(); } catch { }
            }
        }

        private void AcceptLoop()
        {
            while (_active)
            {
                TcpClient client;
                try
                {
                    client = _listener.AcceptTcpClient();
                }
                catch
                {
                    break; // listener stopped
                }
                lock (_clients) _clients.Add(client);
                TcpClient accepted = client;
                var thread = new Thread((ThreadStart)delegate
                {
                    HandleClient(accepted);
                });
                thread.IsBackground = true;
                thread.Start();
            }
        }

        private void HandleClient(TcpClient client)
        {
            var connection = new TIdTCPConnection(client);
            var context = new TIdContext(connection);
            try
            {
                if (OnConnect != null) OnConnect(context);
                if (OnExecute != null)
                {
                    while (_active && connection.Connected)
                        OnExecute(context);
                }
            }
            catch
            {
                // Peer disconnect (ReadLn raises) or a handler error
                // ends this session, like an Indy thread terminating.
            }
            finally
            {
                try
                {
                    if (OnDisconnect != null) OnDisconnect(context);
                }
                catch { }
                connection.Disconnect();
                lock (_clients) _clients.Remove(client);
            }
        }

        public void Dispose()
        {
            Active = false;
        }
    }

    /// <summary>TIdHTTP.Request subset.</summary>
    public class TIdHTTPRequest
    {
        public string UserAgent { get; set; } =
            "Mozilla/3.0 (compatible; Indy Library)";
        public string Referer { get; set; } = "";
        public string ContentType { get; set; } = "";
        public string Accept { get; set; } = "";
    }

    /// <summary>
    /// Indy TIdHTTP compatibility (subset: synchronous Get/Post).
    /// Unlike Indy, an HTTP error status does not raise; check
    /// ResponseCode. Redirects follow the HttpClient default.
    /// </summary>
    public class TIdHTTP : IDisposable
    {
        private readonly HttpClient _http = new HttpClient();

        public TIdHTTPRequest Request { get; } = new TIdHTTPRequest();
        public int ResponseCode { get; private set; }
        // Stored only; HttpClient follows redirects by default.
        public bool HandleRedirects { get; set; } = true;

        public string Get(string url)
        {
            return Send(HttpMethod.Get, url, null);
        }

        public string Post(string url, string data)
        {
            string contentType = string.IsNullOrEmpty(Request.ContentType)
                ? "application/x-www-form-urlencoded"
                : Request.ContentType;
            return Send(HttpMethod.Post, url,
                new StringContent(data ?? "", IndyUtil.Utf8, contentType));
        }

        // Indy Post with a TStringList of name=value form fields.
        public string Post(string url, TStringList fields)
        {
            var parts = new List<string>();
            if (fields != null)
                for (int i = 0; i < fields.Count; i++)
                    parts.Add(fields[i]);
            return Post(url, string.Join("&", parts));
        }

        private string Send(HttpMethod method, string url,
            HttpContent content)
        {
            using (var message = new HttpRequestMessage(method, url))
            {
                if (!string.IsNullOrEmpty(Request.UserAgent))
                    message.Headers.UserAgent.TryParseAdd(
                        Request.UserAgent);
                Uri referer;
                if (!string.IsNullOrEmpty(Request.Referer) &&
                    Uri.TryCreate(Request.Referer, UriKind.Absolute,
                        out referer))
                    message.Headers.Referrer = referer;
                if (!string.IsNullOrEmpty(Request.Accept))
                    message.Headers.Accept.TryParseAdd(Request.Accept);
                message.Content = content;
                using (HttpResponseMessage response =
                    _http.SendAsync(message).GetAwaiter().GetResult())
                {
                    ResponseCode = (int)response.StatusCode;
                    return response.Content.ReadAsStringAsync()
                        .GetAwaiter().GetResult();
                }
            }
        }

        public void Dispose()
        {
            _http.Dispose();
        }
    }

    /// <summary>
    /// Indy TIdFTP compatibility (subset), implemented directly on
    /// TcpClient in passive mode: USER/PASS/PASV/LIST/RETR/STOR/
    /// CWD/MKD/DELE/QUIT. (System.Net.FtpWebRequest is obsolete.)
    /// </summary>
    public class TIdFTP : IDisposable
    {
        private LineConnection _conn;

        public string Host { get; set; } = "";
        public int Port { get; set; } = 21;
        public string Username { get; set; } = "anonymous";
        public string Password { get; set; } = "";
        public int ConnectTimeout { get; set; }
        public int ReadTimeout { get; set; }
        public TIdIOHandler IOHandler { get; set; }
        public string LastReply { get; private set; } = "";

        public bool Connected
        {
            get { return _conn != null && _conn.Connected; }
        }

        public void Connect()
        {
            Disconnect();
            _conn = LineConnection.Connect(Host, Port, ConnectTimeout,
                ReadTimeout, IOHandler);
            ExpectReply(220);
            SendCommand("USER " + Username);
            int code = ReadReply();
            if (code == 331)
            {
                SendCommand("PASS " + Password);
                ExpectReply(230);
            }
            else if (code != 230)
            {
                throw new EIdException("FTP login failed: " + LastReply);
            }
        }

        public void Disconnect()
        {
            if (_conn != null)
            {
                try
                {
                    _conn.WriteLine("QUIT");
                    ReadReply();
                }
                catch { }
                _conn.Close();
                _conn = null;
            }
        }

        public void ChangeDir(string dir)
        {
            SendCommand("CWD " + dir);
            ExpectReply(250);
        }

        public void MakeDir(string dir)
        {
            SendCommand("MKD " + dir);
            ExpectReply(257, 250);
        }

        public void Delete(string fileName)
        {
            SendCommand("DELE " + fileName);
            ExpectReply(250);
        }

        public void List(TStringList files)
        {
            if (files == null) throw new ArgumentNullException("files");
            files.Clear();
            using (TcpClient data = OpenDataConnection())
            {
                SendCommand("LIST");
                ExpectReply(150, 125);
                using (var reader = new StreamReader(data.GetStream(),
                    IndyUtil.Utf8))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                        files.Add(line);
                }
            }
            ExpectReply(226, 250);
        }

        public void Get(string remoteFile, string localFile)
        {
            SetBinary();
            using (TcpClient data = OpenDataConnection())
            {
                SendCommand("RETR " + remoteFile);
                ExpectReply(150, 125);
                using (var file = new FileStream(localFile,
                    FileMode.Create, FileAccess.Write))
                {
                    IndyUtil.CopyStream(data.GetStream(), file);
                }
            }
            ExpectReply(226, 250);
        }

        public void Put(string localFile, string remoteFile)
        {
            SetBinary();
            using (TcpClient data = OpenDataConnection())
            {
                SendCommand("STOR " + remoteFile);
                ExpectReply(150, 125);
                using (var file = new FileStream(localFile,
                    FileMode.Open, FileAccess.Read))
                {
                    IndyUtil.CopyStream(file, data.GetStream());
                }
            }
            ExpectReply(226, 250);
        }

        private void SetBinary()
        {
            SendCommand("TYPE I");
            ExpectReply(200);
        }

        private TcpClient OpenDataConnection()
        {
            SendCommand("PASV");
            ExpectReply(227);
            int open = LastReply.IndexOf('(');
            int close = LastReply.IndexOf(')');
            if (open < 0 || close <= open)
                throw new EIdException("Bad PASV reply: " + LastReply);
            string[] parts = LastReply
                .Substring(open + 1, close - open - 1).Split(',');
            if (parts.Length != 6)
                throw new EIdException("Bad PASV reply: " + LastReply);
            string ip = parts[0].Trim() + "." + parts[1].Trim() + "." +
                parts[2].Trim() + "." + parts[3].Trim();
            int port = int.Parse(parts[4].Trim()) * 256 +
                int.Parse(parts[5].Trim());
            return IndyUtil.ConnectTcp(ip, port, ConnectTimeout);
        }

        private void SendCommand(string command)
        {
            if (_conn == null)
                throw new InvalidOperationException("Not connected");
            _conn.WriteLine(command);
        }

        // Reads a (possibly multi-line) reply; returns its code.
        private int ReadReply()
        {
            string line = _conn.ReadLine();
            LastReply = line;
            int code = ParseCode(line);
            if (code > 0 && line.Length > 3 && line[3] == '-')
            {
                string end = code.ToString() + " ";
                while (true)
                {
                    line = _conn.ReadLine();
                    LastReply = line;
                    if (line.StartsWith(end) || line == code.ToString())
                        break;
                }
            }
            return code;
        }

        private static int ParseCode(string line)
        {
            if (line == null || line.Length < 3) return 0;
            int code;
            return int.TryParse(line.Substring(0, 3), out code)
                ? code : 0;
        }

        private void ExpectReply(params int[] codes)
        {
            int code = ReadReply();
            foreach (int expected in codes)
                if (code == expected) return;
            throw new EIdException("FTP error: " + LastReply);
        }

        public void Dispose()
        {
            Disconnect();
        }
    }

    /// <summary>One mail address (TIdEmailAddressItem subset).</summary>
    public class TIdEmailAddressItem
    {
        public string Name { get; set; } = "";
        public string Address { get; set; } = "";

        public string Text
        {
            get
            {
                if (string.IsNullOrEmpty(Name)) return Address;
                return Name + " <" + Address + ">";
            }
            set
            {
                string text = value ?? "";
                Address = IndyUtil.ExtractAddress(text);
                int lt = text.IndexOf('<');
                Name = lt > 0 ? text.Substring(0, lt).Trim() : "";
            }
        }

        // Allows Delphi-style Msg.From := 'a@b' after transpiling.
        public static implicit operator TIdEmailAddressItem(string text)
        {
            var item = new TIdEmailAddressItem();
            item.Text = text;
            return item;
        }
    }

    /// <summary>Recipient list with Indy's EMailAddresses property.</summary>
    public class TIdEmailAddressList : TStringList
    {
        public string EMailAddresses
        {
            get
            {
                var parts = new List<string>();
                for (int i = 0; i < Count; i++) parts.Add(this[i]);
                return string.Join("; ", parts);
            }
            set
            {
                Clear();
                if (string.IsNullOrEmpty(value)) return;
                foreach (string part in value.Split(';', ','))
                {
                    string address = part.Trim();
                    if (address.Length > 0) Add(address);
                }
            }
        }
    }

    /// <summary>Indy TIdMessage compatibility (subset).</summary>
    public class TIdMessage
    {
        public TIdEmailAddressItem From { get; set; } =
            new TIdEmailAddressItem();
        public TIdEmailAddressList Recipients { get; } =
            new TIdEmailAddressList();
        public TIdEmailAddressList CCList { get; } =
            new TIdEmailAddressList();
        public TIdEmailAddressList BCCList { get; } =
            new TIdEmailAddressList();
        public string Subject { get; set; } = "";
        public TStringList Body { get; } = new TStringList();
        public string ContentType { get; set; } =
            "text/plain; charset=utf-8";

        public void Clear()
        {
            From = new TIdEmailAddressItem();
            Recipients.Clear();
            CCList.Clear();
            BCCList.Clear();
            Subject = "";
            Body.Clear();
        }
    }

    /// <summary>
    /// Indy TIdSMTP compatibility (subset): EHLO/HELO, optional
    /// AUTH LOGIN when Username is set, MAIL FROM/RCPT TO/DATA.
    /// No AuthType/SSL negotiation beyond the IOHandler wrap.
    /// </summary>
    public class TIdSMTP : IDisposable
    {
        private LineConnection _conn;

        public string Host { get; set; } = "";
        public int Port { get; set; } = 25;
        public string Username { get; set; } = "";
        public string Password { get; set; } = "";
        public int ConnectTimeout { get; set; }
        public int ReadTimeout { get; set; }
        public TIdIOHandler IOHandler { get; set; }
        public string LastReply { get; private set; } = "";

        public bool Connected
        {
            get { return _conn != null && _conn.Connected; }
        }

        public void Connect()
        {
            Disconnect();
            _conn = LineConnection.Connect(Host, Port, ConnectTimeout,
                ReadTimeout, IOHandler);
            ExpectReply(220);
            SendCommand("EHLO museDelphi");
            if (ReadReply() != 250)
            {
                SendCommand("HELO museDelphi");
                ExpectReply(250);
            }
            if (!string.IsNullOrEmpty(Username))
            {
                SendCommand("AUTH LOGIN");
                ExpectReply(334);
                SendCommand(Convert.ToBase64String(
                    IndyUtil.Utf8.GetBytes(Username)));
                ExpectReply(334);
                SendCommand(Convert.ToBase64String(
                    IndyUtil.Utf8.GetBytes(Password ?? "")));
                ExpectReply(235);
            }
        }

        public void Disconnect()
        {
            if (_conn != null)
            {
                try
                {
                    _conn.WriteLine("QUIT");
                    ReadReply();
                }
                catch { }
                _conn.Close();
                _conn = null;
            }
        }

        public void Send(TIdMessage message)
        {
            if (message == null)
                throw new ArgumentNullException("message");
            SendCommand("MAIL FROM:<" +
                IndyUtil.ExtractAddress(message.From.Text) + ">");
            ExpectReply(250);
            SendRecipients(message.Recipients);
            SendRecipients(message.CCList);
            SendRecipients(message.BCCList);
            SendCommand("DATA");
            ExpectReply(354);
            _conn.WriteLine("From: " + message.From.Text);
            _conn.WriteLine("To: " + message.Recipients.EMailAddresses);
            if (message.CCList.Count > 0)
                _conn.WriteLine("Cc: " + message.CCList.EMailAddresses);
            _conn.WriteLine("Subject: " + message.Subject);
            _conn.WriteLine("MIME-Version: 1.0");
            _conn.WriteLine("Content-Type: " + message.ContentType);
            _conn.WriteLine("");
            for (int i = 0; i < message.Body.Count; i++)
            {
                string line = message.Body[i];
                if (line.StartsWith(".")) line = "." + line;
                _conn.WriteLine(line);
            }
            _conn.WriteLine(".");
            ExpectReply(250);
        }

        private void SendRecipients(TIdEmailAddressList list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                SendCommand("RCPT TO:<" +
                    IndyUtil.ExtractAddress(list[i]) + ">");
                ExpectReply(250, 251);
            }
        }

        private void SendCommand(string command)
        {
            if (_conn == null)
                throw new InvalidOperationException("Not connected");
            _conn.WriteLine(command);
        }

        private int ReadReply()
        {
            string line = _conn.ReadLine();
            LastReply = line;
            int code = 0;
            if (line.Length >= 3)
                int.TryParse(line.Substring(0, 3), out code);
            if (code > 0 && line.Length > 3 && line[3] == '-')
            {
                string end = code.ToString() + " ";
                while (true)
                {
                    line = _conn.ReadLine();
                    LastReply = line;
                    if (line.StartsWith(end) || line == code.ToString())
                        break;
                }
            }
            return code;
        }

        private void ExpectReply(params int[] codes)
        {
            int code = ReadReply();
            foreach (int expected in codes)
                if (code == expected) return;
            throw new EIdException("SMTP error: " + LastReply);
        }

        public void Dispose()
        {
            Disconnect();
        }
    }

    /// <summary>
    /// Indy TIdPOP3 compatibility (subset): USER/PASS/STAT/RETR/
    /// DELE/QUIT. Retrieve fills Subject/From/To/Body only;
    /// MIME parts and attachments are not parsed.
    /// </summary>
    public class TIdPOP3 : IDisposable
    {
        private LineConnection _conn;

        public string Host { get; set; } = "";
        public int Port { get; set; } = 110;
        public string Username { get; set; } = "";
        public string Password { get; set; } = "";
        public int ConnectTimeout { get; set; }
        public int ReadTimeout { get; set; }
        public TIdIOHandler IOHandler { get; set; }

        public bool Connected
        {
            get { return _conn != null && _conn.Connected; }
        }

        public void Connect()
        {
            Disconnect();
            _conn = LineConnection.Connect(Host, Port, ConnectTimeout,
                ReadTimeout, IOHandler);
            ExpectOk();
            SendCommand("USER " + Username);
            ExpectOk();
            SendCommand("PASS " + Password);
            ExpectOk();
        }

        public void Disconnect()
        {
            if (_conn != null)
            {
                try
                {
                    _conn.WriteLine("QUIT");
                    _conn.ReadLine();
                }
                catch { }
                _conn.Close();
                _conn = null;
            }
        }

        public int CheckMessages()
        {
            SendCommand("STAT");
            string reply = ExpectOk();
            string[] parts = reply.Split(
                new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int count;
            if (parts.Length >= 2 && int.TryParse(parts[1], out count))
                return count;
            return 0;
        }

        public void Retrieve(int index, TIdMessage message)
        {
            if (message == null)
                throw new ArgumentNullException("message");
            SendCommand("RETR " + index);
            ExpectOk();
            message.Clear();
            bool inBody = false;
            while (true)
            {
                string line = _conn.ReadLine();
                if (line == ".") break;
                if (line.StartsWith("..")) line = line.Substring(1);
                if (!inBody)
                {
                    if (line.Length == 0)
                    {
                        inBody = true;
                        continue;
                    }
                    int colon = line.IndexOf(':');
                    if (colon > 0)
                    {
                        string name = line.Substring(0, colon).Trim();
                        string value = line.Substring(colon + 1).Trim();
                        if (string.Equals(name, "Subject",
                                StringComparison.OrdinalIgnoreCase))
                            message.Subject = value;
                        else if (string.Equals(name, "From",
                                StringComparison.OrdinalIgnoreCase))
                            message.From.Text = value;
                        else if (string.Equals(name, "To",
                                StringComparison.OrdinalIgnoreCase))
                            message.Recipients.EMailAddresses = value;
                    }
                }
                else
                {
                    message.Body.Add(line);
                }
            }
        }

        public void Delete(int index)
        {
            SendCommand("DELE " + index);
            ExpectOk();
        }

        private void SendCommand(string command)
        {
            if (_conn == null)
                throw new InvalidOperationException("Not connected");
            _conn.WriteLine(command);
        }

        private string ExpectOk()
        {
            string line = _conn.ReadLine();
            if (!line.StartsWith("+OK", StringComparison.OrdinalIgnoreCase))
                throw new EIdException("POP3 error: " + line);
            return line;
        }

        public void Dispose()
        {
            Disconnect();
        }
    }
}
