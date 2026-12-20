using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Kingdee.CDP.WebApi.SDK;

/// <summary>
/// 基于 HttpClient / SocketsHttpHandler 的传输层：连接池复用、自动解压、HTTP/2 协商、线程安全。
/// 默认模式使用进程级单例 SocketsHttpHandler 共享连接池，每个 ApiClient 仍拥有独立的 Cookie 与认证状态。
/// 也支持通过 IHttpClientFactory 创建 HttpClient（连接池等由工厂配置管理）。
/// </summary>
internal sealed class HttpTransport : IDisposable
{
    private static readonly Lazy<SocketsHttpHandler> SharedHandler = new(CreateSharedHandler, LazyThreadSafetyMode.ExecutionAndPublication);

    private sealed class AuthState
    {
        public HeaderContainer Headers { get; init; } = null!;
    }

    /// <summary>
    /// 包装共享的 SocketsHttpHandler（UseCookies=false），按 ApiClient 实例隔离 CookieContainer，
    /// 自身从不释放共享处理器。
    /// </summary>
    private sealed class CookieHandler : HttpMessageHandler
    {
        private readonly HttpMessageInvoker _inner;
        private readonly CookieContainer _cookies;

        public CookieHandler(HttpMessageHandler inner, CookieContainer cookies)
        {
            _inner = new HttpMessageInvoker(inner, disposeHandler: false);
            _cookies = cookies;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri? uri = AddCookies(request);
            HttpResponseMessage response = await _inner.SendAsync(request, cancellationToken).ConfigureAwait(false);
            StoreCookies(uri, response);
            return response;
        }

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri? uri = AddCookies(request);
            HttpResponseMessage response = _inner.Send(request, cancellationToken);
            StoreCookies(uri, response);
            return response;
        }

        private Uri? AddCookies(HttpRequestMessage request)
        {
            Uri? uri = request.RequestUri;
            if (uri is null || _cookies.Count == 0)
            {
                return uri;
            }
            string cookieHeader = _cookies.GetCookieHeader(uri);
            if (cookieHeader.Length != 0)
            {
                request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
            }
            return uri;
        }

        private void StoreCookies(Uri? uri, HttpResponseMessage response)
        {
            if (uri is null || !response.Headers.TryGetValues("Set-Cookie", out var setCookies))
            {
                return;
            }
            foreach (string setCookie in setCookies)
            {
                try
                {
                    _cookies.SetCookies(uri, setCookie);
                }
                catch (CookieException)
                {
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            // 共享底层处理器由进程持有，不随单个 ApiClient 释放。
            if (disposing)
            {
                _inner.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    private readonly HttpClient _httpClient;
    private AuthState? _auth;
    private bool _disposed;

    /// <summary>默认单例模式：所有默认构造的 ApiClient 共享同一个 SocketsHttpHandler 连接池。</summary>
    public HttpTransport(CookieContainer cookies, HttpMessageHandler? handler = null)
    {
        if (handler is not null)
        {
            _httpClient = CreateHttpClient(handler, disposeHandler: true);
        }
        else
        {
            var cookieHandler = new CookieHandler(SharedHandler.Value, cookies);
            _httpClient = CreateHttpClient(cookieHandler, disposeHandler: true);
        }
    }

    /// <summary>IHttpClientFactory 模式：使用工厂创建的命名客户端，处理器由工厂管理。</summary>
    public HttpTransport(IHttpClientFactory httpClientFactory, string? httpClientName = null)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        _httpClient = httpClientFactory.CreateClient(httpClientName ?? ApiClient.DefaultHttpClientName);
        try
        {
            _httpClient.Timeout = Timeout.InfiniteTimeSpan;
            _httpClient.DefaultRequestVersion = HttpVersion.Version20;
            _httpClient.DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower;
        }
        catch (InvalidOperationException)
        {
            // 工厂返回的客户端可能已被使用，忽略无法修改的属性。
        }
    }

    private static HttpClient CreateHttpClient(HttpMessageHandler handler, bool disposeHandler)
    {
        return new HttpClient(handler, disposeHandler)
        {
            Timeout = Timeout.InfiniteTimeSpan,
            DefaultRequestVersion = HttpVersion.Version20,
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
        };
    }

    private static SocketsHttpHandler CreateSharedHandler()
    {
        var handler = new SocketsHttpHandler
        {
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
            EnableMultipleHttp2Connections = true,
        };

        // 兼容官方 SDK 行为：信任自签名证书
        handler.SslOptions.RemoteCertificateValidationCallback = static (_, _, _, _) => true;

        string? proxyHost = KingdeeConfig.Get("ProxyHost");
        if (!string.IsNullOrEmpty(proxyHost) && Uri.TryCreate(proxyHost, UriKind.RelativeOrAbsolute, out Uri? proxyUri))
        {
            handler.Proxy = new WebProxy(proxyUri);
            handler.UseProxy = true;
        }

        AddClientCertificates(handler);
        return handler;
    }

    private static void AddClientCertificates(SocketsHttpHandler handler)
    {
        try
        {
            using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
            store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
            X509Certificate2Collection certificates = store.Certificates;
            if (certificates is null || certificates.Count == 0)
            {
                return;
            }

            var collection = new X509CertificateCollection();
            if (certificates.Count == 1)
            {
                collection.Add(certificates[0]);
            }
            else
            {
                X509Certificate2Collection found = certificates.Find(
                    X509FindType.FindBySubjectName, Environment.MachineName, validOnly: true);
                if (found.Count > 0)
                {
                    collection.Add(found[0]);
                }
                collection.Add(certificates[0]);
            }
            handler.SslOptions.ClientCertificates = collection;
        }
        catch
        {
            // 证书读取失败不影响普通 HTTP 调用
        }
    }

    internal void InitAuthInfo(string acctID, string appID, string appSec,
                               string userName, int lcid = 2052, string? orgNum = null)
    {
        string xApiClientID = string.Empty;
        string xApiSec = string.Empty;
        int underscore = appID.IndexOf('_');
        if (underscore > -1)
        {
            xApiClientID = appID[..underscore];
            xApiSec = EnDecode.DecryptAppSecret(appID[(underscore + 1)..]);
        }

        var headers = new HeaderContainer
        {
            XApiClientID = xApiClientID,
            XApiSec = xApiSec,
            XKDAppKey = appID,
            XKDAppSec = appSec,
            XKDAcctID = acctID,
            XKDLCID = lcid.ToString(CultureInfo.InvariantCulture),
            XKDUserName = userName,
            XKDOrgNum = orgNum,
        };
        headers.PrepareStaticHeaders();

        Volatile.Write(ref _auth, new AuthState { Headers = headers });
    }

    private void ApplyAuth(ApiRequest request)
    {
        AuthState? auth = Volatile.Read(ref _auth);
        request.AuthInfor = auth?.Headers;
    }

    private void CaptureSessionId(HttpResponseMessage response)
    {
        if (response.StatusCode != HttpStatusCode.OK && response.StatusCode != HttpStatusCode.PartialContent)
        {
            return;
        }
        if (!response.Headers.TryGetValues(ConstDefine.KDSERVICE_SESSIONID, out var values))
        {
            return;
        }
        AuthState? auth = Volatile.Read(ref _auth);
        if (auth is null)
        {
            return;
        }
        foreach (string value in values)
        {
            auth.Headers.SID = value;
            break;
        }
    }

    public async Task<string> SendAsync(ApiRequest request, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        ApplyAuth(request);
        using HttpRequestMessage message = request.CreateRequestMessage();
        using CancellationTokenSource cts = cancellationToken.CanBeCanceled
            ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
            : new CancellationTokenSource();
        if (request.TimeoutMs > 0)
        {
            cts.CancelAfter(request.TimeoutMs);
        }

        request.AttachAbortTarget(cts);
        if (request.AbortRequested)
        {
            cts.Cancel();
        }
        try
        {
            HttpResponseMessage response;
            try
            {
                response = await _httpClient
                    .SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cts.Token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException ex)
            {
                throw TranslateCancellation(request, cancellationToken, ex);
            }
            catch (HttpRequestException ex)
            {
                throw new ServiceException(ex);
            }

            using (response)
            {
                CaptureSessionId(response);

                string text;
                try
                {
                    text = await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException ex)
                {
                    throw TranslateCancellation(request, cancellationToken, ex);
                }
                catch (HttpRequestException ex)
                {
                    throw new ServiceException(ex);
                }
                catch (IOException ex)
                {
                    throw new ServiceException(ex);
                }

                return ProcessResponse(response, text);
            }
        }
        finally
        {
            request.DetachAbortTarget(cts);
        }
    }

    public string Send(ApiRequest request, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        ApplyAuth(request);
        using HttpRequestMessage message = request.CreateRequestMessage();
        using CancellationTokenSource cts = cancellationToken.CanBeCanceled
            ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
            : new CancellationTokenSource();
        if (request.TimeoutMs > 0)
        {
            cts.CancelAfter(request.TimeoutMs);
        }

        request.AttachAbortTarget(cts);
        if (request.AbortRequested)
        {
            cts.Cancel();
        }
        try
        {
            HttpResponseMessage response;
            try
            {
                response = _httpClient.Send(message, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            }
            catch (OperationCanceledException ex)
            {
                throw TranslateCancellation(request, cancellationToken, ex);
            }
            catch (HttpRequestException ex)
            {
                throw new ServiceException(ex);
            }

            using (response)
            {
                CaptureSessionId(response);

                string text;
                try
                {
                    using Stream stream = response.Content.ReadAsStream(cts.Token);
                    using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 4096);
                    text = reader.ReadToEnd();
                }
                catch (OperationCanceledException ex)
                {
                    throw TranslateCancellation(request, cancellationToken, ex);
                }
                catch (HttpRequestException ex)
                {
                    throw new ServiceException(ex);
                }
                catch (IOException ex)
                {
                    throw new ServiceException(ex);
                }

                return ProcessResponse(response, text);
            }
        }
        finally
        {
            request.DetachAbortTarget(cts);
        }
    }

    private static Exception TranslateCancellation(ApiRequest request,
                                                   CancellationToken externalToken,
                                                   OperationCanceledException ex)
    {
        if (externalToken.IsCancellationRequested)
        {
            return new OperationCanceledException("请求已取消", ex, externalToken);
        }
        if (request.AbortRequested)
        {
            return new OperationCanceledException("请求已被终止", ex);
        }
        return new TimeoutException($"请求超时 {request.TimeoutMs} 毫秒，请求被终止", ex);
    }

    private static string ProcessResponse(HttpResponseMessage response, string text)
    {
        int statusCode = (int)response.StatusCode;
        bool success = response.IsSuccessStatusCode;

        if (text.StartsWith("response_error:", StringComparison.Ordinal))
        {
            string errorMessage = ExtractErrorMessage(text);
            if (!success)
            {
                throw new ServiceException(statusCode, errorMessage, null, statusCode);
            }
            throw new ServiceException(errorMessage);
        }

        if (!success)
        {
            string? reason = response.ReasonPhrase;
            string message = string.IsNullOrEmpty(reason) ? text : reason!;
            throw new ServiceException(statusCode, message, null, statusCode);
        }
        return text;
    }

    private static string ExtractErrorMessage(string responseText)
    {
        // 与官方 SDK 保持一致：TrimStart 字符集合包含前缀中的所有字符
        string text = responseText.TrimStart("response_error:".ToCharArray());
        if (string.IsNullOrEmpty(text))
        {
            throw new ServiceException("返回的异常信息为空");
        }
        return text.Replace("\"", string.Empty);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _httpClient.Dispose();
    }
}
