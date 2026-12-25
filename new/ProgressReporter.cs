using System;
using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Kingdee.CDP.WebApi.SDK;

internal sealed class ProgressReporter
{
    private static readonly ConcurrentDictionary<string, ProgressReporter> Reporters = new(StringComparer.Ordinal);

    private readonly ProgressChangedHandler _progressCallback;
    private readonly ApiClient _client;
    private readonly string _requestId;
    private readonly int _intervalSeconds;
    private readonly bool _getLastAuto;
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Task? _loop;

    internal static ProgressReporter Create(ApiClient client, ApiRequest request,
                                            ProgressChangedHandler progressCallback, int interval)
    {
        if (interval <= 0 || interval > 30)
        {
            interval = 5;
        }

        var reporter = new ProgressReporter(client, request, progressCallback, interval);
        Reporters[request.RequestId] = reporter;
        reporter.Start();
        return reporter;
    }

    private ProgressReporter(ApiClient client, ApiRequest request,
                             ProgressChangedHandler progressCallback, int interval)
    {
        _requestId = request.RequestId;
        _progressCallback = progressCallback;
        _client = client;
        _intervalSeconds = interval;
        _getLastAuto = request.AutoGetLastProgress;
    }

    private void Start()
    {
        _loop = LoopAsync();
    }

    private async Task LoopAsync()
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_intervalSeconds));
            while (await timer.WaitForNextTickAsync(_cts.Token).ConfigureAwait(false))
            {
                await PollAsync(_cts.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Console.Write(ex.Message);
        }
    }

    internal static void Finish(string rid)
    {
        if (Reporters.TryRemove(rid, out var reporter))
        {
            _ = reporter.FinishAsync();
        }
    }

    private async Task FinishAsync()
    {
        try
        {
            _cts.Cancel();
            if (_loop is not null)
            {
                try
                {
                    await _loop.ConfigureAwait(false);
                }
                catch
                {
                }
            }
            if (_getLastAuto)
            {
                await PollAsync().ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            Console.Write(ex.Message);
        }
        finally
        {
            _cts.Dispose();
            _gate.Dispose();
        }
    }

    private async Task PollAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var request = _client.CreateProgressQuery(_requestId);
            string? text = await _client.CallAsync(request, null, ct).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(text))
            {
                ProgressInfo[]? progress = JsonSerializer.Deserialize(text, KingdeeJsonContext.Default.ProgressInfoArray);
                if (progress is { Length: > 0 })
                {
                    _progressCallback(progress);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            Console.Write(ex.Message);
        }
        finally
        {
            _gate.Release();
        }
    }
}

