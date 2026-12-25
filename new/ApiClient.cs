using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kingdee.CDP.WebApi.SDK.DataEntify;

namespace Kingdee.CDP.WebApi.SDK;

public class ApiClient : IDisposable
{
    private const string X_KDApi_ServerUrl = "X-KDApi-ServerUrl";
    private const string X_KDApi_TimeOut = "X-KDApi-TimeOut";
    private const string AuthServiceName = "Kingdee.BOS.WebApi.ServicesStub.AuthService.";

    /// <summary>通过 IHttpClientFactory 创建传输层时默认使用的命名客户端名称。</summary>
    public const string DefaultHttpClientName = "KingdeeClient.SDK";

    private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

    private static readonly string[] ConfigKeys =
    [
        "X-KDApi-AppID",
        "X-KDApi-AppSec",
        "X-KDApi-UserName",
        "X-KDApi-AcctID",
        "X-KDApi-LCID",
        "X-KDApi-OrgNum",
    ];

    private readonly HttpTransport _transport;
    private readonly FailCallbackHandler? _defaultFailCallback;
    private readonly Encoding _encoder;
    private readonly CookieContainer _cookies;
    private readonly ConcurrentDictionary<(string ServerUrl, string ServiceName, bool Async), Uri> _serviceUris = new();
    private string _serverUrl;
    private int _defaultTimeoutSeconds;
    private bool _disposed;

    /// <summary>默认超时（秒）。</summary>
    protected int DefaultTimeout
    {
        get
        {
            if (_defaultTimeoutSeconds != 0)
            {
                return _defaultTimeoutSeconds;
            }
            string? text = KingdeeConfig.Get(X_KDApi_TimeOut);
            _defaultTimeoutSeconds = !string.IsNullOrWhiteSpace(text)
                ? int.Parse(text!, CultureInfo.InvariantCulture)
                : 300;
            return _defaultTimeoutSeconds;
        }
        private set => _defaultTimeoutSeconds = value;
    }

    protected string GetServerUrl()
    {
        string? text = KingdeeConfig.Get(X_KDApi_ServerUrl);
        if (text is null)
        {
            return "https://api.kingdee.com/galaxyapi/";
        }
        return text.EndsWith('/') ? text : text + "/";
    }

    public ApiClient()
        : this(null, null, null, null)
    {
    }

    public ApiClient(string? serverUrl)
        : this(serverUrl, null, null, null)
    {
    }

    public ApiClient(string? serverUrl, int timeout)
        : this(serverUrl, null, timeout, null)
    {
    }

    public ApiClient(string? serverUrl, FailCallbackHandler? defaultfailcallback)
        : this(serverUrl, defaultfailcallback, null, null)
    {
    }

    public ApiClient(string? serverUrl, FailCallbackHandler? defaultfailcallback, int timeout)
        : this(serverUrl, defaultfailcallback, timeout, null)
    {
    }

    /// <summary>使用自定义 HttpMessageHandler（例如测试、DI 或共享连接池），不读取 JSON 认证配置。</summary>
    public ApiClient(HttpMessageHandler httpMessageHandler, string? serverUrl)
        : this(serverUrl, null, null, httpMessageHandler)
    {
    }

    /// <summary>
    /// 使用 IHttpClientFactory 创建 HttpClient（命名客户端默认 <see cref="DefaultHttpClientName"/>），
    /// 连接池、代理、证书等由工厂注册的处理器配置决定；仍会从 JSON 配置读取认证信息（与默认构造一致）。
    /// </summary>
    public ApiClient(IHttpClientFactory httpClientFactory, string? serverUrl = null, string? httpClientName = null)
        : this(serverUrl, null, null, null, httpClientFactory, httpClientName)
    {
    }

    private ApiClient(string? serverUrl, FailCallbackHandler? defaultfailcallback, int? timeout, HttpMessageHandler? handler,
                      IHttpClientFactory? httpClientFactory = null, string? httpClientName = null)
    {
        _serverUrl = string.IsNullOrWhiteSpace(serverUrl) ? GetServerUrl() : serverUrl!;
        _encoder = Utf8NoBom;
        _defaultFailCallback = defaultfailcallback;
        if (timeout.HasValue)
        {
            _defaultTimeoutSeconds = timeout.Value;
        }
        _cookies = new CookieContainer();
        if (httpClientFactory is not null)
        {
            _transport = new HttpTransport(httpClientFactory, httpClientName);
            LoadConfig(_transport);
        }
        else
        {
            _transport = new HttpTransport(_cookies, handler);
            if (handler is null)
            {
                LoadConfig(_transport);
            }
        }
    }

    private static void LoadConfig(HttpTransport transport)
    {
        string?[] values = KingdeeConfig.GetMany(ConfigKeys);
        string? appID = values[0];
        if (string.IsNullOrWhiteSpace(appID))
        {
            return;
        }

        string? appSec = values[1];
        string? userName = values[2];
        string? acctId = values[3];
        string? lcid = values[4];
        string? orgNum = values[5];

        var errors = new StringBuilder();
        if (string.IsNullOrWhiteSpace(appSec))
        {
            errors.AppendLine("X-KDApi-AppSec is required for ApiClient!");
        }
        if (string.IsNullOrWhiteSpace(userName))
        {
            errors.AppendLine("X-KDApi-UserName is required for ApiClient!");
        }
        if (string.IsNullOrWhiteSpace(acctId))
        {
            errors.AppendLine("X-KDApi-AcctID is required for ApiClient!");
        }
        if (errors.Length != 0)
        {
            throw new ArgumentException(errors.ToString());
        }
        if (string.IsNullOrWhiteSpace(lcid))
        {
            lcid = "2052";
        }
        transport.InitAuthInfo(acctId!, appID!, appSec!, userName!, int.Parse(lcid, CultureInfo.InvariantCulture), orgNum);
    }

    public void InitClient(string acctID, string appID, string appSec, string userName,
                           int lcid = 2052, string? orgNum = null, string? serverUrl = null)
    {
        if (!string.IsNullOrWhiteSpace(serverUrl) && !string.Equals(serverUrl, _serverUrl, StringComparison.Ordinal))
        {
            _serverUrl = serverUrl!;
            _serviceUris.Clear();
        }
        _transport.InitAuthInfo(acctID, appID, appSec, userName, lcid, orgNum);
    }

    private Uri GetServiceUri(string serverUrl, string servicename, bool async)
    {
        var key = (serverUrl, servicename, async);
        if (_serviceUris.TryGetValue(key, out Uri? uri))
        {
            return uri;
        }
        return _serviceUris.GetOrAdd(key, static (k, baseServerUrl) =>
        {
            string relative = k.Async
                ? "a\\" + k.ServiceName + ".common.kdsvc"
                : k.ServiceName + ".common.kdsvc";
            return new Uri(new Uri(baseServerUrl), relative);
        }, serverUrl);
    }

    // ---------- 请求工厂 ----------

    public ApiRequest CreateAsyncRequest(string servicename, object[]? parameters = null)
    {
        Uri serviceUri = GetServiceUri(_serverUrl, servicename, async: true);
        return new ApiServiceRequest(_serverUrl, async: true, _encoder, _cookies, servicename, parameters, serviceUri);
    }

    public ApiRequest CreateRequest(string servicename, object[]? parameters = null)
    {
        Uri serviceUri = GetServiceUri(_serverUrl, servicename, async: false);
        return new ApiServiceRequest(_serverUrl, async: false, _encoder, _cookies, servicename, parameters, serviceUri);
    }

    public ApiQueryServiceRequest CreateQueryRequest(string servicename, object[]? parameters = null)
    {
        Uri serviceUri = GetServiceUri(_serverUrl, servicename, async: false);
        return new ApiQueryServiceRequest(_serverUrl, async: false, _encoder, _cookies, servicename, parameters, serviceUri);
    }

    public ApiRequest CreateProgressQuery(string reqId)
    {
        return new ApiProgressRequest(_serverUrl, async: false, _encoder, _cookies, reqId);
    }

    // ---------- 登录 / 登出 ----------

    public bool Logout()
    {
        return Execute<bool>($"{AuthServiceName}Logout", null);
    }

    public Task<bool> LogoutAsync(CancellationToken ct = default)
    {
        return ExecuteAsync<bool>($"{AuthServiceName}Logout", null, ct: ct);
    }

    public bool Login(string dbId, string userName, string password, int lcid)
    {
        string? text = ValidateLogin(dbId, userName, password, lcid);
        return IsLoginSuccess(text);
    }

    public async Task<bool> LoginAsync(string dbId, string userName, string password, int lcid, CancellationToken ct = default)
    {
        string? text = await ValidateLoginAsync(dbId, userName, password, lcid, ct).ConfigureAwait(false);
        return IsLoginSuccess(text);
    }

    private static bool IsLoginSuccess(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }
        using JsonDocument document = JsonDocument.Parse(text!);
        if (document.RootElement.TryGetProperty("LoginResultType", out JsonElement value))
        {
            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number))
            {
                return number == 1;
            }
            if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out int parsed))
            {
                return parsed == 1;
            }
        }
        return false;
    }

    public string? ValidateLogin(string dbId, string userName, string password, int lcid)
    {
        object[] parameters = { dbId, EnDecode.Encode(userName), EnDecode.Encode(password), lcid };
        return Execute<string>($"{AuthServiceName}ValidateUserEnDeCode", parameters);
    }

    public Task<string?> ValidateLoginAsync(string dbId, string userName, string password, int lcid, CancellationToken ct = default)
    {
        object[] parameters = { dbId, EnDecode.Encode(userName), EnDecode.Encode(password), lcid };
        return ExecuteAsync<string>($"{AuthServiceName}ValidateUserEnDeCode", parameters, ct: ct);
    }

    public string? LoginByAppSecret(string dbId, string userName, string appId, string appSecret, int lcid)
    {
        object[] parameters = { dbId, userName, appId, appSecret, lcid };
        return Execute<string>($"{AuthServiceName}LoginByAppSecret", parameters);
    }

    public Task<string?> LoginByAppSecretAsync(string dbId, string userName, string appId, string appSecret, int lcid, CancellationToken ct = default)
    {
        object[] parameters = { dbId, userName, appId, appSecret, lcid };
        return ExecuteAsync<string>($"{AuthServiceName}LoginByAppSecret", parameters, ct: ct);
    }

    public string? LoginBySign(string dbId, string userName, string appId, long timestamp, string sign, int lcid)
    {
        object[] parameters = { dbId, userName, appId, timestamp, sign, lcid };
        return Execute<string>($"{AuthServiceName}LoginBySign", parameters);
    }

    public Task<string?> LoginBySignAsync(string dbId, string userName, string appId, long timestamp, string sign, int lcid, CancellationToken ct = default)
    {
        object[] parameters = { dbId, userName, appId, timestamp, sign, lcid };
        return ExecuteAsync<string>($"{AuthServiceName}LoginBySign", parameters, ct: ct);
    }

    public string? LoginBySimplePassport(string passportForBase64, int lcid = 2052)
    {
        object[] parameters = { passportForBase64, lcid };
        return Execute<string>($"{AuthServiceName}LoginBySimplePassport", parameters);
    }

    public Task<string?> LoginBySimplePassportAsync(string passportForBase64, int lcid = 2052, CancellationToken ct = default)
    {
        object[] parameters = { passportForBase64, lcid };
        return ExecuteAsync<string>($"{AuthServiceName}LoginBySimplePassport", parameters, ct: ct);
    }

    public string? LoginByMobileCard(string passportForBase64, string customizationParameter, int lcid = 2052)
    {
        object[] parameters = { passportForBase64, customizationParameter, lcid };
        return Execute<string>($"{AuthServiceName}LoginByMobileCard", parameters);
    }

    public Task<string?> LoginByMobileCardAsync(string passportForBase64, string customizationParameter, int lcid = 2052, CancellationToken ct = default)
    {
        object[] parameters = { passportForBase64, customizationParameter, lcid };
        return ExecuteAsync<string>($"{AuthServiceName}LoginByMobileCard", parameters, ct: ct);
    }

    public string? LoginByRSAAuth(string json)
    {
        object[] parameters = { json };
        return Execute<string>($"{AuthServiceName}LoginByRSAAuth", parameters);
    }

    public Task<string?> LoginByRSAAuthAsync(string json, CancellationToken ct = default)
    {
        object[] parameters = { json };
        return ExecuteAsync<string>($"{AuthServiceName}LoginByRSAAuth", parameters, ct: ct);
    }

    // ---------- 同步执行 ----------

    public T? Execute<T>(string servicename, object[]? parameters = null)
    {
        return Execute<T>(servicename, parameters, null, DefaultTimeout);
    }

    public T? Execute<T>(string servicename, object[]? parameters = null, FailCallbackHandler? failcallback = null, int timeout = 300)
    {
        ApiRequest request = CreateRequest(servicename, parameters);
        request.TimeoutMs = timeout * 1000;
        return Call<T>(request, failcallback);
    }

    public T? ExecuteJson<T>(string serviceName, object[]? parameters = null, InvokeMode type = InvokeMode.Syn)
    {
        return ExecuteJson<T>(serviceName, parameters, null, DefaultTimeout, type);
    }

    public T? ExecuteJson<T>(string serviceName, object[]? parameters = null, FailCallbackHandler? failcallback = null, int timeout = 300, InvokeMode type = InvokeMode.Syn)
    {
        switch (type)
        {
            case InvokeMode.Query:
                return ExecuteByQuery<T>(CreateQueryRequest(serviceName, parameters), failcallback);
            case InvokeMode.Syn:
                ApiRequest request = CreateRequest(serviceName, parameters);
                request.TimeoutMs = timeout * 1000;
                return Call<T>(request, failcallback);
            default:
                throw new Exception("No support yet,for InvokeMode:" + type);
        }
    }

    /// <summary>同步发送请求并返回原始响应字符串。</summary>
    public string Call(ApiRequest request, FailCallbackHandler? failcallback = null)
    {
        try
        {
            return _transport.Send(request);
        }
        catch (ServiceException ex)
        {
            if (!HandleFailure(ex, failcallback))
            {
                throw;
            }
            return default!;
        }
    }

    public T? Call<T>(ApiRequest request, FailCallbackHandler? failcallback = null)
    {
        try
        {
            return ParseResult<T>(_transport.Send(request));
        }
        catch (ServiceException ex)
        {
            if (!HandleFailure(ex, failcallback))
            {
                throw;
            }
            return default;
        }
    }

    // ---------- 异步执行（Task） ----------

    public async Task<T?> ExecuteAsync<T>(string servicename, object[]? parameters = null,
                                          FailCallbackHandler? failcallback = null,
                                          int timeout = 300,
                                          CancellationToken ct = default)
    {
        ApiRequest request = CreateRequest(servicename, parameters);
        request.TimeoutMs = timeout * 1000;
        try
        {
            string text = await _transport.SendAsync(request, ct).ConfigureAwait(false);
            return ParseResult<T>(text);
        }
        catch (ServiceException ex)
        {
            if (!HandleFailure(ex, failcallback))
            {
                throw;
            }
            return default;
        }
    }

    public Task<T?> ExecuteJsonAsync<T>(string serviceName, object[]? parameters = null,
                                        FailCallbackHandler? failcallback = null,
                                        int timeout = 300, InvokeMode type = InvokeMode.Syn,
                                        CancellationToken ct = default)
    {
        switch (type)
        {
            case InvokeMode.Query:
                return ExecuteByQueryAsync<T>(CreateQueryRequest(serviceName, parameters), failcallback, ct);

            case InvokeMode.Syn:
                return ExecuteAsync<T>(serviceName, parameters, failcallback, timeout, ct);

            default:
                throw new Exception("No support yet,for InvokeMode:" + type);
        }
    }

    public async Task<string?> CallAsync(ApiRequest request, FailCallbackHandler? failcallback = null, CancellationToken ct = default)
    {
        try
        {
            return await _transport.SendAsync(request, ct).ConfigureAwait(false);
        }
        catch (ServiceException ex)
        {
            if (!HandleFailure(ex, failcallback))
            {
                throw;
            }
            return default;
        }
    }

    public async Task<T?> CallAsync<T>(ApiRequest request, CancellationToken ct = default)
    {
        string text = await _transport.SendAsync(request, ct).ConfigureAwait(false);
        return ParseResult<T>(text);
    }

    // ---------- 异步查询（InvokeMode.Query） ----------

    // 查询任务未完成时的轮询间隔：首次快速轮询，随后指数退避到 1 秒，
    // 既比固定等待 1 秒更快拿到结果，也避免长时间查询时高频请求服务端。
    private const int QueryPollInitialDelayMs = 200;
    private const int QueryPollMaxDelayMs = 1000;

    private static string ResolveQueryServiceName(string serviceName)
    {
        int index = serviceName.LastIndexOf('.');
        return index != -1
            ? serviceName[..index] + "." + ConstDefine.QUERYMETHOD_Method
            : ConstDefine.QUERYMETHOD_Method;
    }

    private T? ExecuteByQuery<T>(ApiQueryServiceRequest request, FailCallbackHandler? queryCallback = null)
    {
        // 同步公开 API 必须阻塞等待，但复用统一异步实现（ConfigureAwait(false) 避免死锁），
        // 轮询等待使用 Task.Delay 而非 Thread.Sleep。
        return ExecuteByQueryAsync<T>(request, queryCallback, CancellationToken.None).GetAwaiter().GetResult();
    }

    private async Task<QueryResponseInfo> InternalExecuteByQueryAsync(ApiServiceRequest request, CancellationToken ct)
    {
        int delayMs = QueryPollInitialDelayMs;
        while (true)
        {
            string text = await _transport.SendAsync(request, ct).ConfigureAwait(false);
            QueryResponseInfo info = JsonSerializer.Deserialize(text, KingdeeJsonContext.Default.QueryResponseInfo)!;
            if (info.Status == 2)
            {
                return info;
            }
            await Task.Delay(delayMs, ct).ConfigureAwait(false);
            if (delayMs < QueryPollMaxDelayMs)
            {
                delayMs = Math.Min(delayMs * 2, QueryPollMaxDelayMs);
            }
        }
    }

    private async Task<T?> ExecuteByQueryAsync<T>(ApiQueryServiceRequest request,
                                                  FailCallbackHandler? queryCallback,
                                                  CancellationToken ct)
    {
        string queryServiceName = ResolveQueryServiceName(request.ServiceName);
        try
        {
            string text = await _transport.SendAsync(request, ct).ConfigureAwait(false);
            QueryResponseInfo response = JsonSerializer.Deserialize(text, KingdeeJsonContext.Default.QueryResponseInfo)!;
            if (response.Status != 2)
            {
                var pollRequest = new ApiServiceRequest(
                    request.ServerUrl,
                    async: false,
                    request.Encoder,
                    request.CookiesContainer,
                    queryServiceName,
                    [new QueryInfo { TaskId = response.TaskId }],
                    GetServiceUri(request.ServerUrl, queryServiceName, async: false));
                response = await InternalExecuteByQueryAsync(pollRequest, ct).ConfigureAwait(false);
            }

            if (!response.IsFaulted)
            {
                return TryReadQueryResult<T>(response.Result);
            }

            if (response.FaultedException is not null)
            {
                queryCallback?.Invoke(response.FaultedException);
            }
            return default;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            var serviceException = ex as ServiceException ?? new ServiceException(0, ex.Message, ex);
            queryCallback?.Invoke(serviceException);
            return default;
        }
    }

    private static T? TryReadQueryResult<T>(JsonElement result)
    {
        if (result.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            return default;
        }
        return result.Deserialize<T>(JsonConfig.Options);
    }

    // ---------- 旧版回调式异步 API（保持向后兼容） ----------

    public ApiRequest ExecuteAsync<T>(string servicename, Action<T> successCallback, object[]? parameters = null,
                                      ProgressChangedHandler? progressCallback = null,
                                      FailCallbackHandler? failcallback = null,
                                      int timeout = 0, int reportInterval = 5)
    {
        ArgumentNullException.ThrowIfNull(successCallback);

        ApiRequest request = CreateAsyncRequest(servicename, parameters);
        request.TimeoutMs = timeout * 1000;
        CallAsync(request, (AsyncResult<T> ret) =>
        {
            if (ret.Successful)
            {
                successCallback(ret.ReturnValue!);
            }
            else
            {
                FailCallbackHandler? reallyFailCallback = GetReallyFailCallback(failcallback);
                if (reallyFailCallback is not null)
                {
                    reallyFailCallback(ret.Exception!);
                }
                else
                {
                    ret.ThrowEx();
                }
            }
        }, progressCallback, 0, reportInterval);
        return request;
    }

    public void CallAsync<T>(ApiRequest request, Action<AsyncResult<T>> callback,
                             ProgressChangedHandler? progressCallback = null,
                             int timeout = 0, int reportInterval = 5)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(callback);

        if (timeout > 0)
        {
            request.TimeoutMs = timeout * 1000;
        }
        if (progressCallback is not null)
        {
            ProgressReporter.Create(this, request, progressCallback, reportInterval);
        }

        _ = SendAndInvokeCallbackAsync();

        async Task SendAndInvokeCallbackAsync()
        {
            AsyncResult<T> result;
            try
            {
                string text = await _transport.SendAsync(request).ConfigureAwait(false);
                result = AsyncResult<string>.CreateSuccess(text).Cast<T>();
            }
            catch (ServiceException ex)
            {
                result = AsyncResult<T>.CreateUnsuccess(ex);
            }
            catch (Exception ex)
            {
                result = AsyncResult<T>.CreateUnsuccess(new ServiceException(ex));
            }

            ProgressReporter.Finish(request.RequestId);
            callback(result);
        }
    }

    // ---------- 内部工具 ----------

    private static T? ParseResult<T>(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return default;
        }
        try
        {
            return JsonObject.Deserialize<T>(text);
        }
        catch (Exception innerException) when (innerException is not ServiceException)
        {
            throw new ServiceException(-1, text, innerException);
        }
    }

    private FailCallbackHandler? GetReallyFailCallback(FailCallbackHandler? failcallback)
    {
        return failcallback ?? _defaultFailCallback;
    }

    private bool HandleFailure(ServiceException ex, FailCallbackHandler? failcallback)
    {
        FailCallbackHandler? callback = GetReallyFailCallback(failcallback);
        if (callback is null)
        {
            return false;
        }
        callback(ex);
        return ex.Handled;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _transport.Dispose();
        GC.SuppressFinalize(this);
    }
}
