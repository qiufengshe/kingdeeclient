using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;

namespace Kingdee.CDP.WebApi.SDK;

public class ApiRequest : JsonObject
{
    private readonly Lock _abortLock = new();
    private CancellationTokenSource? _abortTarget;
    private int _abortRequested;

    public bool IsAsync { get; private set; }

    internal HeaderContainer? AuthInfor { get; set; }

    public CookieContainer CookiesContainer { get; private set; }

    public Encoding Encoder { get; private set; }

    public string ServerUrl { get; private set; }

    public virtual Uri ServiceUri => throw new NotImplementedException();

    public string RequestId { get; protected set; }

    public bool AutoGetLastProgress { get; set; }

    public string Version { get; set; }

    /// <summary>请求超时（毫秒）。小于等于 0 表示不限制超时。</summary>
    public int TimeoutMs { get; set; } = 300_000;

    public ApiRequest(string serverUrl, bool async, Encoding encoder, CookieContainer cookies)
    {
        ServerUrl = serverUrl;
        Encoder = encoder;
        CookiesContainer = cookies;
        RequestId = Guid.NewGuid().ToString("N");
        AutoGetLastProgress = true;
        IsAsync = async;
        Version = "1.0";
    }

    public virtual string ToJsonString()
    {
        SetValue("format", 1);
        SetValue("useragent", "ApiClient");
        SetValue("timestamp", DateTime.Now);
        SetValue("v", Version);
        return ToString();
    }

    internal virtual byte[] GetRequestBodyBytes()
    {
        return Encoder.GetBytes(ToJsonString());
    }

    internal HttpRequestMessage CreateRequestMessage()
    {
        Uri uri = ServiceUri;
        var message = new HttpRequestMessage(HttpMethod.Post, uri);
        var content = new ByteArrayContent(GetRequestBodyBytes());
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        message.Content = content;
        message.Headers.TryAddWithoutValidation("Accept-Charset", Encoder.HeaderName);

        if (AuthInfor is not null)
        {
            AuthInfor.ApplyHeaders(message, uri);
        }
        return message;
    }

    internal void AttachAbortTarget(CancellationTokenSource target)
    {
        lock (_abortLock)
        {
            _abortTarget = target;
        }
    }

    internal void DetachAbortTarget(CancellationTokenSource target)
    {
        lock (_abortLock)
        {
            if (ReferenceEquals(_abortTarget, target))
            {
                _abortTarget = null;
            }
        }
    }

    internal bool AbortRequested => Volatile.Read(ref _abortRequested) != 0;

    public void Abort()
    {
        Interlocked.Exchange(ref _abortRequested, 1);
        CancellationTokenSource? target;
        lock (_abortLock)
        {
            target = _abortTarget;
        }
        if (target is null)
        {
            return;
        }
        try
        {
            target.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }
}
