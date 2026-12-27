using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kingdee.CDP.WebApi.SDK.DataEntify;

namespace Kingdee.CDP.WebApi.SDK;

/// <summary>
/// .NET 11 风格的现代异步 API：标准 Task、CancellationToken、TimeProvider、IProgress&lt;T&gt; 与 IAsyncEnumerable&lt;T&gt;。
/// 与旧版 API 并存，旧版方法签名与行为保持不变。
/// </summary>
public partial class ApiClient
{
    /// <summary>
    /// 现代泛型调用入口：统一同步执行与服务端异步查询（<see cref="InvokeMode.Query"/>）。
    /// </summary>
    /// <param name="serviceName">金蝶服务名，例如 Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.Save。</param>
    /// <param name="parameters">服务参数。</param>
    /// <param name="options">超时、模式、进度间隔与时间来源；为 null 时使用默认选项。</param>
    /// <param name="progress">
    /// 进度回调（仅 Syn 模式支持）；使用 <see cref="IProgress{T}"/> 替代旧版回调，
    /// 请求结束时会等待进度轮询停止并可选择拉取一次最终进度。
    /// </param>
    /// <param name="ct">取消令牌。</param>
    public Task<T?> InvokeAsync<T>(
        string serviceName,
        object[]? parameters = null,
        ApiInvokeOptions? options = null,
        IProgress<ProgressInfo[]>? progress = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        ApiInvokeOptions effective = options ?? ApiInvokeOptions.Default;

        if (effective.Mode == InvokeMode.Syn)
        {
            if (progress is not null)
            {
                return InvokeWithProgressAsync<T>(serviceName, parameters, progress, effective, ct);
            }
            return InvokeSynAsync<T>(CreateRequest(serviceName, parameters), effective, ct);
        }

        if (effective.Mode == InvokeMode.Query)
        {
            if (progress is not null)
            {
                throw new ArgumentException(
                    "InvokeMode.Query 不支持 IProgress<ProgressInfo[]>；需要观察查询状态请使用 ExecuteQueryStreamAsync。",
                    nameof(progress));
            }
            return InvokeQueryAsync<T>(serviceName, parameters, effective, ct);
        }

        throw new NotSupportedException($"No support yet, for InvokeMode:{effective.Mode}");
    }

    /// <summary>使用已构造的 <see cref="ApiRequest"/> 发送请求并返回原始响应文本。</summary>
    public Task<string> SendAsync(ApiRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _transport.SendAsync(request, ct);
    }

    /// <summary>使用已构造的 <see cref="ApiRequest"/> 发送请求并反序列化为 <typeparamref name="T"/>。</summary>
    public Task<T?> SendAsync<T>(ApiRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return SendAndParseAsync<T>(request, ct);
    }

    /// <summary>
    /// 服务端异步查询状态流：先发起 BeginQueryImpl，随后按间隔轮询 QueryAsyncResult，
    /// 逐个产出 <see cref="QueryStatus"/>，直到 Status == 2 或消费方取消。
    /// </summary>
    /// <param name="serviceName">金蝶服务名。</param>
    /// <param name="parameters">服务参数。</param>
    /// <param name="pollInterval">轮询间隔，默认 200ms；必须大于零。</param>
    /// <param name="ct">取消令牌。</param>
    public async IAsyncEnumerable<QueryStatus> ExecuteQueryStreamAsync(
        string serviceName,
        object[]? parameters = null,
        TimeSpan? pollInterval = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        TimeSpan interval = pollInterval ?? TimeSpan.FromMilliseconds(QueryPollInitialDelayMs);
        if (interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(pollInterval), "轮询间隔必须大于零");
        }

        ApiQueryServiceRequest request = CreateQueryRequest(serviceName, parameters);
        QueryResponseInfo response = await SendQueryResponseAsync(request, ct).ConfigureAwait(false);
        yield return ToQueryStatus(response);
        if (response.Status == 2)
        {
            yield break;
        }

        string queryServiceName = ResolveQueryServiceName(serviceName);
        Uri pollUri = GetServiceUri(_serverUrl, queryServiceName, async: false);
        while (true)
        {
            await Task.Delay(interval, ct).ConfigureAwait(false);
            var pollRequest = new ApiServiceRequest(
                _serverUrl,
                async: false,
                _encoder,
                _cookies,
                queryServiceName,
                [new QueryInfo { TaskId = response.TaskId }],
                pollUri);
            response = await SendQueryResponseAsync(pollRequest, ct).ConfigureAwait(false);
            yield return ToQueryStatus(response);
            if (response.Status == 2)
            {
                yield break;
            }
        }
    }

    private Task<T?> InvokeSynAsync<T>(ApiRequest request, ApiInvokeOptions options, CancellationToken ct)
    {
        request.TimeoutMs = ResolveTimeoutMilliseconds(options);
        return SendAndParseAsync<T>(request, ct);
    }

    private async Task<T?> SendAndParseAsync<T>(ApiRequest request, CancellationToken ct)
    {
        string text = await _transport.SendAsync(request, ct).ConfigureAwait(false);
        return ParseResult<T>(text);
    }

    private async Task<T?> InvokeWithProgressAsync<T>(
        string serviceName,
        object[]? parameters,
        IProgress<ProgressInfo[]> progress,
        ApiInvokeOptions options,
        CancellationToken ct)
    {
        // 进度轮询依赖异步服务路径与 requestId，与旧版回调式进度 API 行为一致。
        ApiRequest request = CreateAsyncRequest(serviceName, parameters);
        request.TimeoutMs = ResolveTimeoutMilliseconds(options);
        request.AutoGetLastProgress = options.AutoGetLastProgress;

        TimeSpan interval = NormalizeProgressInterval(options.ProgressReportInterval);
        using var timer = new PeriodicTimer(interval, options.TimeProvider);
        using CancellationTokenSource progressCts = ct.CanBeCanceled
            ? CancellationTokenSource.CreateLinkedTokenSource(ct)
            : new CancellationTokenSource();
        Task pollTask = PollProgressAsync(request.RequestId, progress, timer, progressCts.Token);
        bool completed = false;
        try
        {
            string text = await _transport.SendAsync(request, ct).ConfigureAwait(false);
            T? result = ParseResult<T>(text);
            completed = true;
            return result;
        }
        finally
        {
            progressCts.Cancel();
            // 通过 Dispose 唤醒等待中的 WaitForNextTickAsync 返回 false，
            // 避免正常完成路径靠取消令牌抛 OperationCanceledException 带来的异常分配。
            timer.Dispose();
            await IgnoreCancellationAsync(pollTask).ConfigureAwait(false);
            if (completed && options.AutoGetLastProgress)
            {
                await TryReportProgressOnceAsync(request.RequestId, progress, ct).ConfigureAwait(false);
            }
        }
    }

    private async Task PollProgressAsync(
        string requestId,
        IProgress<ProgressInfo[]> progress,
        PeriodicTimer timer,
        CancellationToken ct)
    {
        try
        {
            while (await timer.WaitForNextTickAsync().ConfigureAwait(false))
            {
                try
                {
                    await ReportProgressOnceAsync(requestId, progress, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception)
                {
                    // 进度属于尽力推送，单次轮询或回调异常不影响主请求。
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
    }

    private async Task ReportProgressOnceAsync(
        string requestId,
        IProgress<ProgressInfo[]> progress,
        CancellationToken ct)
    {
        ApiRequest request = CreateProgressQuery(requestId);
        string text = await _transport.SendAsync(request, ct).ConfigureAwait(false);
        if (text.Length == 0)
        {
            return;
        }
        ProgressInfo[]? items = JsonSerializer.Deserialize(text, KingdeeJsonContext.Default.ProgressInfoArray);
        if (items is { Length: > 0 })
        {
            progress.Report(items);
        }
    }

    private async Task TryReportProgressOnceAsync(
        string requestId,
        IProgress<ProgressInfo[]> progress,
        CancellationToken ct)
    {
        try
        {
            await ReportProgressOnceAsync(requestId, progress, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception)
        {
            // 最终进度拉取失败不影响已成功的主请求结果。
        }
    }

    private async Task<T?> InvokeQueryAsync<T>(
        string serviceName,
        object[]? parameters,
        ApiInvokeOptions options,
        CancellationToken ct)
    {
        TimeSpan? overallTimeout = ResolveTimeout(options);
        CancellationTokenSource? timeoutCts = null;
        CancellationTokenRegistration externalRegistration = default;
        CancellationToken token = ct;
        if (overallTimeout is { } timeout)
        {
            timeoutCts = new CancellationTokenSource(timeout, options.TimeProvider);
            if (ct.CanBeCanceled)
            {
                // 单个 CTS 同时承载超时与外部取消，避免额外分配 LinkedCancellationTokenSource。
                externalRegistration = ct.Register(static state => CancelQuietly((CancellationTokenSource)state!), timeoutCts);
            }
            token = timeoutCts.Token;
        }

        try
        {
            int timeoutMs = ResolveTimeoutMilliseconds(options);
            ApiQueryServiceRequest request = CreateQueryRequest(serviceName, parameters);
            request.TimeoutMs = timeoutMs;
            QueryResponseInfo response = await SendQueryResponseAsync(request, token).ConfigureAwait(false);

            string queryServiceName = ResolveQueryServiceName(serviceName);
            Uri pollUri = GetServiceUri(_serverUrl, queryServiceName, async: false);
            int delayMs = QueryPollInitialDelayMs;
            while (response.Status != 2)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(delayMs), options.TimeProvider, token).ConfigureAwait(false);
                if (delayMs < QueryPollMaxDelayMs)
                {
                    delayMs = Math.Min(delayMs * 2, QueryPollMaxDelayMs);
                }

                var pollRequest = new ApiServiceRequest(
                    _serverUrl,
                    async: false,
                    _encoder,
                    _cookies,
                    queryServiceName,
                    [new QueryInfo { TaskId = response.TaskId }],
                    pollUri);
                pollRequest.TimeoutMs = timeoutMs;
                response = await SendQueryResponseAsync(pollRequest, token).ConfigureAwait(false);
            }

            if (response.IsFaulted)
            {
                if (response.FaultedException is not null)
                {
                    throw response.FaultedException;
                }
                throw new ServiceException(response.Message ?? "查询失败");
            }
            if (response.Cancelled)
            {
                throw new OperationCanceledException("服务端查询已取消");
            }
            return TryReadQueryResult<T>(response.Result);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested && timeoutCts?.IsCancellationRequested == true)
        {
            throw new TimeoutException(
                $"查询超时 {overallTimeout!.Value.TotalMilliseconds:0} 毫秒，查询被终止", ex);
        }
        finally
        {
            externalRegistration.Dispose();
            timeoutCts?.Dispose();
        }
    }

    private static void CancelQuietly(CancellationTokenSource source)
    {
        try
        {
            source.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task<QueryResponseInfo> SendQueryResponseAsync(ApiRequest request, CancellationToken ct)
    {
        string text = await _transport.SendAsync(request, ct).ConfigureAwait(false);
        return JsonSerializer.Deserialize(text, KingdeeJsonContext.Default.QueryResponseInfo)
            ?? throw new ServiceException("查询响应为空");
    }

    private static QueryStatus ToQueryStatus(QueryResponseInfo response)
    {
        return new QueryStatus
        {
            TaskId = response.TaskId,
            Status = response.Status,
            Cancelled = response.Cancelled,
            IsFaulted = response.IsFaulted,
            Message = response.Message,
            FaultedException = response.FaultedException,
            Result = response.Result,
        };
    }

    private static async Task IgnoreCancellationAsync(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static TimeSpan NormalizeProgressInterval(TimeSpan interval)
    {
        if (interval <= TimeSpan.Zero || interval > TimeSpan.FromSeconds(30))
        {
            return TimeSpan.FromSeconds(5);
        }
        return interval;
    }

    private TimeSpan? ResolveTimeout(ApiInvokeOptions options)
    {
        TimeSpan timeout = options.Timeout ?? TimeSpan.FromSeconds(DefaultTimeout);
        if (timeout <= TimeSpan.Zero)
        {
            // Timeout.InfiniteTimeSpan（-1ms）或非正数都表示不限制超时。
            return null;
        }
        return timeout;
    }

    private int ResolveTimeoutMilliseconds(ApiInvokeOptions options)
    {
        TimeSpan? timeout = ResolveTimeout(options);
        if (timeout is null)
        {
            return 0;
        }
        double milliseconds = timeout.Value.TotalMilliseconds;
        return milliseconds >= int.MaxValue ? int.MaxValue : (int)Math.Ceiling(milliseconds);
    }
}
