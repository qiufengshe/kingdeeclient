using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Kingdee.CDP.WebApi.SDK.DataEntify;
using Xunit;
using static Kingdee.CDP.WebApi.SDK.Tests.TestUtil;

namespace Kingdee.CDP.WebApi.SDK.Tests;

public class ModernAsyncApiTests
{
    private const string BillQueryService = "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.ExecuteBillQuery";

    private sealed class InlineProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }

    [Fact]
    public async Task InvokeAsync_Syn_ReturnsTypedResult_And_SendAsyncWorks()
    {
        var handler = new FakeHandler((req, body, ct) => Task.FromResult(JsonResponse("{\"ok\":true}")));
        using var api = new ApiClient(handler, BaseUrl);

        var result = await api.InvokeAsync<Dictionary<string, bool>>("Test.Svc", new object[] { "p" });
        Assert.NotNull(result);
        Assert.True(result!["ok"]);

        string raw = await api.SendAsync(api.CreateRequest("Test.Svc2", new object[] { "x" }));
        Assert.Equal("{\"ok\":true}", raw);

        var typed = await api.SendAsync<Dictionary<string, bool>>(api.CreateRequest("Test.Svc3"));
        Assert.True(typed!["ok"]);
        Assert.Equal(3, handler.Captures.Count);
    }

    [Fact]
    public async Task InvokeAsync_Timeout_SubSecond_ThrowsTimeoutException()
    {
        var handler = new FakeHandler(async (req, body, ct) =>
        {
            await Task.Delay(3000, ct).ConfigureAwait(false);
            return JsonResponse("\"late\"");
        });
        using var api = new ApiClient(handler, BaseUrl);

        await Assert.ThrowsAsync<TimeoutException>(() =>
            api.InvokeAsync<string>("Test.Slow", null, new ApiInvokeOptions
            {
                Timeout = TimeSpan.FromMilliseconds(100),
            }));
    }

    [Fact]
    public async Task InvokeAsync_QueryMode_ReturnsTypedResult_And_ThrowsOnFault()
    {
        int polls = 0;
        bool faulted = false;
        var handler = new FakeHandler((req, body, ct) =>
        {
            if (req.RequestUri!.ToString().Contains("QueryAsyncResult", StringComparison.Ordinal))
            {
                int n = Interlocked.Increment(ref polls);
                if (faulted)
                {
                    return Task.FromResult(JsonResponse("{\"Status\":2,\"TaskId\":\"t\",\"IsFaulted\":true,\"Message\":\"bad\"}"));
                }
                string json = n < 2
                    ? "{\"Status\":1,\"TaskId\":\"t\"}"
                    : "{\"Status\":2,\"TaskId\":\"t\",\"Result\":[[\"A\",1]]}";
                return Task.FromResult(JsonResponse(json));
            }
            return Task.FromResult(JsonResponse("{\"Status\":1,\"TaskId\":\"t\"}"));
        });
        using var api = new ApiClient(handler, BaseUrl);

        var options = new ApiInvokeOptions { Mode = InvokeMode.Query, Timeout = TimeSpan.FromSeconds(5) };
        var result = await api.InvokeAsync<List<List<object>>>(BillQueryService, new object[] { "{}" }, options);
        Assert.NotNull(result);
        Assert.Equal("A", result![0][0]);
        Assert.Equal(2, polls);

        faulted = true;
        polls = 0;
        var ex = await Assert.ThrowsAsync<ServiceException>(() =>
            api.InvokeAsync<string>(BillQueryService, new object[] { "{}" }, options));
        Assert.Equal("bad", ex.Message);
    }

    [Fact]
    public async Task InvokeAsync_QueryMode_OverallTimeout_ThrowsTimeoutException()
    {
        var handler = new FakeHandler((req, body, ct) =>
            Task.FromResult(JsonResponse("{\"Status\":1,\"TaskId\":\"t\"}")));
        using var api = new ApiClient(handler, BaseUrl);

        var options = new ApiInvokeOptions
        {
            Mode = InvokeMode.Query,
            Timeout = TimeSpan.FromMilliseconds(300),
        };
        await Assert.ThrowsAsync<TimeoutException>(() =>
            api.InvokeAsync<List<List<object>>>(BillQueryService, new object[] { "{}" }, options));
    }

    [Fact]
    public void InvokeAsync_QueryMode_WithProgress_ThrowsArgumentException()
    {
        var handler = new FakeHandler((req, body, ct) => Task.FromResult(JsonResponse("{}")));
        using var api = new ApiClient(handler, BaseUrl);

        Assert.Throws<ArgumentException>(() =>
        {
            _ = api.InvokeAsync<string>(
                "Test.Svc",
                null,
                new ApiInvokeOptions { Mode = InvokeMode.Query },
                new InlineProgress<ProgressInfo[]>(_ => { }));
        });
    }

    [Fact]
    public async Task InvokeAsync_Progress_ReportsAndStopsAfterCompletion()
    {
        int progressPolls = 0;
        var handler = new FakeHandler(async (req, body, ct) =>
        {
            if (req.RequestUri!.AbsolutePath.Contains("_pr_.kdsvc", StringComparison.Ordinal))
            {
                int n = Interlocked.Increment(ref progressPolls);
                int percentage = Math.Min(n * 10, 90);
                return JsonResponse($"[{{\"Percentage\":{percentage},\"Message\":\"step\"}}]");
            }
            await Task.Delay(250, ct).ConfigureAwait(false);
            return JsonResponse("\"done\"");
        });
        using var api = new ApiClient(handler, BaseUrl);

        var reports = new List<ProgressInfo[]>();
        var progress = new InlineProgress<ProgressInfo[]>(items =>
        {
            lock (reports)
            {
                reports.Add(items);
            }
        });

        string? result = await api.InvokeAsync<string>(
            "Test.Slow",
            null,
            new ApiInvokeOptions
            {
                ProgressReportInterval = TimeSpan.FromMilliseconds(50),
                AutoGetLastProgress = true,
            },
            progress);
        Assert.Equal("\"done\"", result);

        int reportCount;
        lock (reports)
        {
            Assert.NotEmpty(reports);
            Assert.True(reports[0][0].Percentage > 0);
            reportCount = reports.Count;
        }

        int pollsAfterReturn = Volatile.Read(ref progressPolls);
        await Task.Delay(200);
        lock (reports)
        {
            Assert.Equal(reportCount, reports.Count);
        }
        Assert.Equal(pollsAfterReturn, Volatile.Read(ref progressPolls));
    }

    [Fact]
    public async Task ExecuteQueryStreamAsync_YieldsStatusesUntilCompleted()
    {
        int polls = 0;
        var handler = new FakeHandler((req, body, ct) =>
        {
            if (req.RequestUri!.ToString().Contains("QueryAsyncResult", StringComparison.Ordinal))
            {
                int n = Interlocked.Increment(ref polls);
                string json = n < 2
                    ? "{\"Status\":1,\"TaskId\":\"t\"}"
                    : "{\"Status\":2,\"TaskId\":\"t\",\"Result\":[[\"A\",1]]}";
                return Task.FromResult(JsonResponse(json));
            }
            return Task.FromResult(JsonResponse("{\"Status\":1,\"TaskId\":\"t\"}"));
        });
        using var api = new ApiClient(handler, BaseUrl);

        var statuses = new List<QueryStatus>();
        await foreach (QueryStatus status in api.ExecuteQueryStreamAsync(
            BillQueryService,
            new object[] { "{}" },
            TimeSpan.FromMilliseconds(20)))
        {
            statuses.Add(status);
        }

        Assert.Equal(3, statuses.Count);
        Assert.False(statuses[0].IsCompleted);
        Assert.False(statuses[1].IsCompleted);
        Assert.True(statuses[2].IsCompleted);
        Assert.Equal("A", statuses[2].Result[0][0].GetString());
        Assert.Equal(2, polls);
    }

    [Fact]
    public async Task ExecuteQueryStreamAsync_HonorsCancellation()
    {
        var handler = new FakeHandler((req, body, ct) =>
            Task.FromResult(JsonResponse("{\"Status\":1,\"TaskId\":\"t\"}")));
        using var api = new ApiClient(handler, BaseUrl);
        using var cts = new CancellationTokenSource(120);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (QueryStatus _ in api.ExecuteQueryStreamAsync(
                BillQueryService,
                new object[] { "{}" },
                TimeSpan.FromMilliseconds(20),
                cts.Token))
            {
            }
        });
    }
}
