using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Kingdee.CDP.WebApi.SDK.Tests;

internal static class TestUtil
{
    public const string BaseUrl = "http://localhost/k3cloud/";

    public static HttpResponseMessage JsonResponse(string json, HttpStatusCode status = HttpStatusCode.OK)
        => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    public static string DecryptAppSecretExpected(string appSecret)
    {
        if (appSecret.Length == 32)
        {
            byte[] input = Convert.FromBase64String(appSecret);
            byte[] key = Encoding.UTF8.GetBytes("0054f397c6234378b09ca7d3e5debce7");
            byte[] output = new byte[input.Length];
            for (int i = 0; i < input.Length; i++)
            {
                output[i] = (byte)(input[i] ^ key[i]);
            }
            return Convert.ToBase64String(output);
        }
        var sb = new StringBuilder();
        foreach (char c in appSecret)
        {
            char x = c;
            if (x >= 'a' && x <= 'm') x = (char)(x + 13);
            else if (x >= 'n' && x <= 'z') x = (char)(x - 13);
            else if (x >= 'A' && x <= 'M') x = (char)(x + 13);
            else if (x >= 'N' && x <= 'Z') x = (char)(x - 13);
            sb.Append(x);
        }
        return sb.ToString();
    }

    public static string DesDecrypt(string base64)
    {
        byte[] key = Encoding.ASCII.GetBytes("KingdeeK");
        using var des = DES.Create();
        des.Key = key;
        des.IV = key;
        using var ms = new MemoryStream(Convert.FromBase64String(base64));
        using var cs = new CryptoStream(ms, des.CreateDecryptor(), CryptoStreamMode.Read);
        using var reader = new StreamReader(cs, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}

internal sealed class TempConfigFile : IDisposable
{
    private readonly string _dir;

    public string FilePath { get; }

    public TempConfigFile(string? json = null)
    {
        _dir = Path.Combine(Path.GetTempPath(), "kd-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        FilePath = Path.Combine(_dir, "appsettings.json");
        if (json is not null)
        {
            File.WriteAllText(FilePath, json);
        }
        KingdeeConfig.FilePath = FilePath;
    }

    public void Write(string json)
    {
        File.WriteAllText(FilePath, json);
    }

    public void Dispose()
    {
        KingdeeConfig.FilePath = null;
        try
        {
            Directory.Delete(_dir, true);
        }
        catch
        {
        }
    }
}

internal sealed class Capture
{
    public string Uri { get; set; } = "";

    public string Method { get; set; } = "";

    public string ContentType { get; set; } = "";

    public string Body { get; set; } = "";

    public Dictionary<string, string> Headers { get; } = new(StringComparer.OrdinalIgnoreCase);
}

internal sealed class FakeHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, string, CancellationToken, Task<HttpResponseMessage>> _responder;
    private readonly object _sync = new();
    private readonly List<Capture> _captures = new();

    public FakeHandler(Func<HttpRequestMessage, string, CancellationToken, Task<HttpResponseMessage>> responder)
    {
        _responder = responder;
    }

    public IReadOnlyList<Capture> Captures
    {
        get
        {
            lock (_sync)
            {
                return _captures.ToList();
            }
        }
    }

    private void CaptureRequest(HttpRequestMessage request, string body)
    {
        var c = new Capture
        {
            Uri = request.RequestUri!.ToString(),
            Method = request.Method.Method,
            ContentType = request.Content?.Headers.ContentType?.ToString() ?? "",
            Body = body,
        };
        foreach (var h in request.Headers)
        {
            c.Headers[h.Key] = string.Join(",", h.Value);
        }
        lock (_sync)
        {
            _captures.Add(c);
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        CaptureRequest(request, body);
        return await _responder(request, body, cancellationToken).ConfigureAwait(false);
    }

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string body = request.Content is null ? "" : request.Content.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();
        CaptureRequest(request, body);
        return _responder(request, body, cancellationToken).GetAwaiter().GetResult();
    }
}

internal sealed class StubHttpClientFactory : IHttpClientFactory
{
    private readonly Func<string, HttpClient> _create;

    public StubHttpClientFactory(Func<string, HttpClient> create) => _create = create;

    public List<string> Names { get; } = new();

    public HttpClient CreateClient(string name)
    {
        Names.Add(name);
        return _create(name);
    }
}

internal sealed class ParsedRequest
{
    public string Path { get; set; } = "";

    public Dictionary<string, string> Headers { get; } = new(StringComparer.OrdinalIgnoreCase);
}

internal sealed class MiniHttpServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Func<ParsedRequest, Dictionary<string, string>> _responder;
    private readonly Task _acceptLoop;
    private int _accepted;

    public int Port { get; }

    public int AcceptedConnections => Volatile.Read(ref _accepted);

    public List<ParsedRequest> Requests { get; } = new();

    public MiniHttpServer(Func<ParsedRequest, Dictionary<string, string>> responder)
    {
        _responder = responder;
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _acceptLoop = AcceptLoopAsync();
    }

    private async Task AcceptLoopAsync()
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                TcpClient tcp = await _listener.AcceptTcpClientAsync(_cts.Token);
                Interlocked.Increment(ref _accepted);
                _ = HandleConnectionAsync(tcp);
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (SocketException) { }
    }

    private async Task HandleConnectionAsync(TcpClient tcp)
    {
        using (tcp)
        using (NetworkStream stream = tcp.GetStream())
        {
            try
            {
                while (!_cts.IsCancellationRequested)
                {
                    ParsedRequest? request = await ReadRequestAsync(stream, _cts.Token);
                    if (request is null) return;
                    lock (Requests)
                    {
                        Requests.Add(request);
                    }
                    Dictionary<string, string> extra = _responder(request);
                    var sb = new StringBuilder();
                    sb.Append("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: 11\r\n");
                    foreach (var kv in extra)
                    {
                        sb.Append(kv.Key).Append(": ").Append(kv.Value).Append("\r\n");
                    }
                    sb.Append("\r\n{\"ok\":true}");
                    byte[] bytes = Encoding.ASCII.GetBytes(sb.ToString());
                    await stream.WriteAsync(bytes, _cts.Token);
                    await stream.FlushAsync(_cts.Token);
                }
            }
            catch (OperationCanceledException) { }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
        }
    }

    private static async Task<ParsedRequest?> ReadRequestAsync(NetworkStream stream, CancellationToken ct)
    {
        var buffer = new byte[8192];
        var ms = new MemoryStream();
        int headerEnd = -1;
        int contentLength = 0;
        while (true)
        {
            if (headerEnd >= 0 && ms.Length - headerEnd >= contentLength) break;
            int n = await stream.ReadAsync(buffer, ct);
            if (n <= 0) return null;
            ms.Write(buffer, 0, n);
            if (headerEnd < 0)
            {
                byte[] arr = ms.GetBuffer();
                int len = (int)ms.Length;
                for (int j = 0; j + 3 < len; j++)
                {
                    if (arr[j] == 13 && arr[j + 1] == 10 && arr[j + 2] == 13 && arr[j + 3] == 10)
                    {
                        headerEnd = j + 4;
                        string headerText = Encoding.ASCII.GetString(arr, 0, headerEnd);
                        foreach (string line in headerText.Split("\r\n"))
                        {
                            if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                            {
                                contentLength = int.Parse(line[15..].Trim());
                            }
                        }
                        break;
                    }
                }
            }
        }
        string allHeaders = Encoding.ASCII.GetString(ms.GetBuffer(), 0, headerEnd);
        string[] lines = allHeaders.Split("\r\n");
        string[] requestLine = lines[0].Split(' ');
        var record = new ParsedRequest { Path = requestLine.Length > 1 ? requestLine[1] : "" };
        foreach (string line in lines.Skip(1))
        {
            int colon = line.IndexOf(':');
            if (colon > 0)
            {
                string name = line[..colon].Trim();
                string value = line[(colon + 1)..].Trim();
                if (record.Headers.TryGetValue(name, out string? existing))
                {
                    record.Headers[name] = existing + "," + value;
                }
                else
                {
                    record.Headers[name] = value;
                }
            }
        }
        return record;
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _listener.Stop();
        try
        {
            await _acceptLoop.ConfigureAwait(false);
        }
        catch
        {
        }
        _cts.Dispose();
    }
}
