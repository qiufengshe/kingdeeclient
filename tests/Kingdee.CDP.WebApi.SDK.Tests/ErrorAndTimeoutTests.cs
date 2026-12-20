using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using static Kingdee.CDP.WebApi.SDK.Tests.TestUtil;

namespace Kingdee.CDP.WebApi.SDK.Tests;

public class ErrorAndTimeoutTests
{
    [Fact]
    public async Task ResponseError_Http500_FailCallback_AndDeserializeFailure()
    {
        int mode = 0;
        var handler = new FakeHandler((req, body, ct) =>
        {
            if (mode == 0) return Task.FromResult(JsonResponse("response_error:\"业务异常\""));
            if (mode == 1) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("boom") });
            return Task.FromResult(JsonResponse("{\"x\":1}"));
        });
        using var api = new ApiClient(handler, BaseUrl);

        mode = 0;
        var errorEx = Assert.Throws<ServiceException>(() => api.Execute<string>("Svc", null));
        Assert.Equal("业务异常", errorEx.Message);

        mode = 1;
        var httpEx = Assert.Throws<ServiceException>(() => api.Execute<string>("Svc", null));
        Assert.Equal(500, httpEx.ErrorCode);
        Assert.Equal(500, httpEx.GetHttpCode());

        mode = 1;
        bool callbackCalled = false;
        var handled = api.Execute<string>("Svc", null, ex =>
        {
            callbackCalled = true;
            ex.Handled = true;
        });
        Assert.True(callbackCalled);
        Assert.Null(handled);

        mode = 2;
        await Assert.ThrowsAsync<ServiceException>(() => api.CallAsync<List<int>>(api.CreateRequest("Svc")));
    }

    [Fact]
    public async Task Timeout_SyncAsyncAndExternalCancellation()
    {
        var handler = new FakeHandler(async (req, body, ct) =>
        {
            await Task.Delay(3000, ct).ConfigureAwait(false);
            return JsonResponse("\"late\"");
        });
        using var api = new ApiClient(handler, BaseUrl);

        await Assert.ThrowsAsync<TimeoutException>(() => api.ExecuteAsync<string>("Svc", null, null, timeout: 1, ct: default));
        Assert.Throws<TimeoutException>(() => api.Execute<string>("Svc", null, null, 1));

        using var cts = new CancellationTokenSource(200);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            api.ExecuteAsync<string>("Svc", null, null, timeout: 10, ct: cts.Token));
    }
}
