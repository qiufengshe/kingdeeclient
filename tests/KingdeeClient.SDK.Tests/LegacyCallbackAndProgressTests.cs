using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using static Kingdee.CDP.WebApi.SDK.Tests.TestUtil;

namespace Kingdee.CDP.WebApi.SDK.Tests;

public class LegacyCallbackAndProgressTests
{
    [Fact]
    public async Task LegacyExecuteAsync_InvokesSuccessCallback_AndUsesAsyncUri()
    {
        var handler = new FakeHandler((req, body, ct) => Task.FromResult(JsonResponse("{\"LoginResultType\":1}")));
        using var api = new KingdeeClient(handler, BaseUrl);
        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        api.ExecuteAsync<string>("Test.Svc", s => tcs.TrySetResult(s), ["p"], null, null, 0, 5);

        var completed = await Task.WhenAny(tcs.Task, Task.Delay(3000));
        Assert.Same(tcs.Task, completed);
        Assert.Equal("{\"LoginResultType\":1}", await tcs.Task);

        var c = Assert.Single(handler.Captures);
        string expectedAsyncUri = new Uri(new Uri(BaseUrl), "a\\Test.Svc.common.kdsvc").ToString();
        Assert.Equal(expectedAsyncUri, c.Uri);
    }

    [Fact]
    public async Task LegacyCallAsync_GenericSuccessAndFailureCallbacks()
    {
        var handler = new FakeHandler((req, body, ct) => Task.FromResult(JsonResponse("{\"LoginResultType\":1}")));
        using var api = new KingdeeClient(handler, BaseUrl);
        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var req = api.CreateRequest("Test.Svc");
        api.CallAsync<string>(req, r =>
        {
            if (r.Successful) tcs.TrySetResult(r.ReturnValue);
            else tcs.TrySetException(r.Exception!);
        });
        var done = await Task.WhenAny(tcs.Task, Task.Delay(3000));
        Assert.Same(tcs.Task, done);
        Assert.Equal("{\"LoginResultType\":1}", await tcs.Task);

        var failHandler = new FakeHandler((r, b, ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("bad") }));
        using var api2 = new ApiClient(failHandler, BaseUrl);
        var failed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var req2 = api2.CreateRequest("Test.Svc");
        api2.CallAsync<string>(req2, new Action<AsyncResult<string>>(r => failed.TrySetResult(!r.Successful)));
        var failDone = await Task.WhenAny(failed.Task, Task.Delay(3000));
        Assert.Same(failed.Task, failDone);
        Assert.True(await failed.Task);
    }

    [Fact]
    public async Task ProgressReporter_PollsProgressAndCompletes()
    {
        var progressEvents = new List<ProgressInfo[]>();
        int progressCalls = 0;
        var handler = new FakeHandler(async (req, body, ct) =>
        {
            if (req.RequestUri!.AbsolutePath.Contains("_pr_.kdsvc"))
            {
                Interlocked.Increment(ref progressCalls);
                return JsonResponse("[{\"Percentage\":50,\"Message\":\"half\"}]");
            }
            await Task.Delay(1200, ct).ConfigureAwait(false);
            return JsonResponse("\"done\"");
        });
        using var api = new ApiClient(handler, BaseUrl);
        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        api.ExecuteAsync<string>("Test.Slow", s => tcs.TrySetResult(s), null,
            progress =>
            {
                lock (progressEvents)
                {
                    progressEvents.Add(progress);
                }
            }, null, 0, 1);

        var done = await Task.WhenAny(tcs.Task, Task.Delay(6000));
        Assert.Same(tcs.Task, done);
        Assert.Equal("\"done\"", await tcs.Task);
        await Task.Delay(800);
        lock (progressEvents)
        {
            Assert.NotEmpty(progressEvents);
            Assert.Equal(50, progressEvents[0][0].Percentage);
        }
        Assert.True(progressCalls >= 1);
    }
}
