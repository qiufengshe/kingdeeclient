using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kingdee.CDP.WebApi.SDK.DataEntify;
using Xunit;
using static Kingdee.CDP.WebApi.SDK.Tests.TestUtil;

namespace Kingdee.CDP.WebApi.SDK.Tests;

public class QueryTests
{
    private const string BillQueryService = "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.ExecuteBillQuery";

    [Fact]
    public async Task ExecuteJson_QueryMode_SyncAndAsync()
    {
        var handler = new FakeHandler((req, body, ct) =>
        {
            if (req.RequestUri!.ToString().Contains("QueryAsyncResult", StringComparison.Ordinal))
            {
                return Task.FromResult(JsonResponse("{\"Status\":2,\"Result\":[[\"A\",1]]}"));
            }
            return Task.FromResult(JsonResponse("{\"Status\":1,\"TaskId\":\"task-1\"}"));
        });
        using var api = new ApiClient(handler, BaseUrl);
        api.InitClient("acct", "app", "sec", "user");

        var res = api.ExecuteJson<List<List<object>>>(BillQueryService,
            new object[] { "{\"FormId\":\"BD_X\"}" }, null, 300, InvokeMode.Query);
        Assert.NotNull(res);
        Assert.Single(res!);
        Assert.Equal(2, res![0].Count);
        Assert.Equal("A", res[0][0]);
        Assert.Equal(1L, res[0][1]);
        Assert.Equal(2, handler.Captures.Count);

        using (var first = JsonDocument.Parse(handler.Captures[0].Body))
        {
            Assert.Equal(JsonValueKind.Array, first.RootElement.GetProperty("parameters").ValueKind);
            Assert.Equal("BeginQueryImpl", first.RootElement.GetProperty("beginmethod").GetString());
            Assert.Equal("QueryAsyncResult", first.RootElement.GetProperty("querymethod").GetString());
        }
        using (var poll = JsonDocument.Parse(handler.Captures[1].Body))
        {
            string ps = poll.RootElement.GetProperty("parameters").GetString()!;
            using var pdoc = JsonDocument.Parse(ps);
            Assert.Equal("task-1", pdoc.RootElement[0].GetProperty("TaskId").GetString());
        }
        var uriPoll = new Uri(handler.Captures[1].Uri);
        Assert.EndsWith("Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.QueryAsyncResult.common.kdsvc", uriPoll.AbsolutePath);

        var asyncRes = await api.ExecuteJsonAsync<List<List<object>>>(BillQueryService,
            new object[] { "{}" }, null, 300, InvokeMode.Query);
        Assert.NotNull(asyncRes);
        Assert.Equal("A", asyncRes![0][0]);
    }

    [Fact]
    public async Task QueryPolling_RetriesUntilComplete()
    {
        int polls = 0;
        var handler = new FakeHandler((req, body, ct) =>
        {
            if (req.RequestUri!.ToString().Contains("QueryAsyncResult", StringComparison.Ordinal))
            {
                int n = Interlocked.Increment(ref polls);
                string json = n < 3 ? "{\"Status\":1,\"TaskId\":\"t\"}" : "{\"Status\":2,\"Result\":[[\"A\",1]]}";
                return Task.FromResult(JsonResponse(json));
            }
            return Task.FromResult(JsonResponse("{\"Status\":1,\"TaskId\":\"t\"}"));
        });
        using var api = new ApiClient(handler, BaseUrl);

        var sw = Stopwatch.StartNew();
        var res = api.ExecuteJson<List<List<object>>>(BillQueryService, new object[] { "{}" }, null, 300, InvokeMode.Query);
        sw.Stop();
        Assert.NotNull(res);
        Assert.Equal("A", res![0][0]);
        Assert.Equal(3, polls);
        Assert.True(sw.ElapsedMilliseconds < 1500, "自适应退避应快于固定 1 秒轮询，实际耗时 " + sw.ElapsedMilliseconds + "ms");

        polls = 0;
        var asyncRes = await api.ExecuteJsonAsync<List<List<object>>>(BillQueryService, new object[] { "{}" }, null, 300, InvokeMode.Query);
        Assert.NotNull(asyncRes);
        Assert.Equal("A", asyncRes![0][0]);
        Assert.Equal(3, polls);
    }

    [Fact]
    public async Task QueryPolling_AsyncHonorsCancellationToken()
    {
        int polls = 0;
        var handler = new FakeHandler((req, body, ct) =>
        {
            if (req.RequestUri!.ToString().Contains("QueryAsyncResult", StringComparison.Ordinal))
            {
                Interlocked.Increment(ref polls);
            }
            return Task.FromResult(JsonResponse("{\"Status\":1,\"TaskId\":\"t\"}"));
        });
        using var api = new ApiClient(handler, BaseUrl);
        using var cts = new CancellationTokenSource();
        cts.CancelAfter(300);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            api.ExecuteJsonAsync<List<List<object>>>(BillQueryService, new object[] { "{}" }, null, 300, InvokeMode.Query, cts.Token));
        Assert.InRange(polls, 1, 3);
    }
}
