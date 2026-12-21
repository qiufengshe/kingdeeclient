using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;
using static Kingdee.CDP.WebApi.SDK.Tests.TestUtil;

namespace Kingdee.CDP.WebApi.SDK.Tests;

public class RequestTests
{
    [Fact]
    public void Save_SendsExpectedFormatHeadersSignatureAndSessionId()
    {
        var handler = new FakeHandler((req, body, ct) =>
        {
            var resp = JsonResponse("{\"ok\":true}");
            resp.Headers.TryAddWithoutValidation("kdservice-sessionid", "SID-001");
            return Task.FromResult(resp);
        });
        using var api = new KingdeeClient(handler, BaseUrl);
        api.InitClient("acct1", "appkey", "appsec", "user1", 2052, "100");

        string? result = api.Save("BD_X", "{\"a\":1}");
        Assert.Equal("{\"ok\":true}", result);
        var c = Assert.Single(handler.Captures);
        Assert.Equal("POST", c.Method);
        Assert.Equal(BaseUrl + "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.Save.common.kdsvc", c.Uri);
        Assert.Equal("application/json", c.ContentType);
        Assert.Equal("utf-8", c.Headers["Accept-Charset"]);

        using (var doc = JsonDocument.Parse(c.Body))
        {
            var root = doc.RootElement;
            Assert.Equal(1, root.GetProperty("format").GetInt32());
            Assert.Equal("ApiClient", root.GetProperty("useragent").GetString());
            Assert.Equal("1.0", root.GetProperty("v").GetString());
            Assert.False(string.IsNullOrEmpty(root.GetProperty("rid").GetString()));
            Assert.True(root.TryGetProperty("timestamp", out _));
            string parametersString = root.GetProperty("parameters").GetString()!;
            using var pdoc = JsonDocument.Parse(parametersString);
            Assert.Equal(JsonValueKind.Array, pdoc.RootElement.ValueKind);
            Assert.Equal(2, pdoc.RootElement.GetArrayLength());
            Assert.Equal("BD_X", pdoc.RootElement[0].GetString());
            Assert.Equal("{\"a\":1}", pdoc.RootElement[1].GetString());
        }

        Assert.Equal("appkey", c.Headers["X-Kd-Appkey"]);
        string appData = Convert.ToBase64String(Encoding.UTF8.GetBytes("acct1,user1,2052,100"));
        Assert.Equal(appData, c.Headers["X-Kd-Appdata"]);
        string expectedSig = EnDecode.HmacSHA256("appkeyacct1,user1,2052,100", "appsec", Encoding.UTF8, isHex: true);
        Assert.Equal(expectedSig, c.Headers["X-Kd-Signature"]);
        Assert.False(c.Headers.ContainsKey("kdservice-sessionid"));

        // 第二次请求应携带上一次响应返回的 SID
        api.Save("BD_X", "{}");
        var c2 = handler.Captures[1];
        Assert.Equal("SID-001", c2.Headers["kdservice-sessionid"]);
    }

    [Fact]
    public async Task SaveAsync_ReturnsResultAndUsesSyncEndpoint()
    {
        var handler = new FakeHandler((req, body, ct) => Task.FromResult(JsonResponse("{\"ok\":true}")));
        using var api = new KingdeeClient(handler, BaseUrl);

        string? result = await api.SaveAsync("BD_X", "{}");
        Assert.Equal("{\"ok\":true}", result);
        var c = Assert.Single(handler.Captures);
        Assert.Equal(BaseUrl + "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.Save.common.kdsvc", c.Uri);
    }

    [Fact]
    public void XApiSignature_AppIdWithUnderscore_IsApplied()
    {
        string clientId = "client123";
        string secretPart = "0123456789abcdef0123456789abcdef";
        string appId = clientId + "_" + secretPart;
        var handler = new FakeHandler((req, body, ct) => Task.FromResult(JsonResponse("\"ok\"")));
        using var api = new ApiClient(handler, BaseUrl);
        api.InitClient("acct", appId, "sec", "u", 1033, null);
        api.Execute<string>("Some.Service", null);

        var c = Assert.Single(handler.Captures);
        Assert.Equal(clientId, c.Headers["X-Api-ClientID"]);
        Assert.Equal("2.0", c.Headers["X-Api-Auth-Version"]);
        Assert.Equal("x-api-timestamp,x-api-nonce", c.Headers["x-api-signheaders"]);

        string xApiSec = DecryptAppSecretExpected(secretPart);
        string nonce = c.Headers["x-api-nonce"];
        string timestamp = c.Headers["x-api-timestamp"];
        var uri = new Uri(c.Uri);
        string message = string.Format("{0}\n{1}\n\n{2}\n{3}\n", "POST",
            EnDecode.UrlEncodeWithUpperCode(uri.PathAndQuery, Encoding.ASCII),
            "x-api-nonce:" + nonce, "x-api-timestamp:" + timestamp);
        string expected = EnDecode.HmacSHA256(message, xApiSec, Encoding.ASCII, isHex: true);
        Assert.Equal(expected, c.Headers["X-Api-Signature"]);
        Assert.Equal(appId, c.Headers["X-Kd-Appkey"]);
    }

    [Fact]
    public void Parameters_Utf8Roundtrip_WithEscapesAndNonAscii()
    {
        var handler = new FakeHandler((req, body, ct) => Task.FromResult(JsonResponse("{\"ok\":true}")));
        using var api = new ApiClient(handler, BaseUrl);
        string data = """{"name":"中文名称\"引号\\反斜杠\n😀"}""";
        api.Execute<string>("BD_X.Save", new object[] { "BD_X", data });

        var c = Assert.Single(handler.Captures);
        using var doc = JsonDocument.Parse(c.Body);
        string parametersText = doc.RootElement.GetProperty("parameters").GetString()!;
        using var pdoc = JsonDocument.Parse(parametersText);
        Assert.Equal(2, pdoc.RootElement.GetArrayLength());
        Assert.Equal("BD_X", pdoc.RootElement[0].GetString());
        Assert.Equal(data, pdoc.RootElement[1].GetString());
    }

    [Fact]
    public void Abort_BeforeSend_CancelsWithoutNetworkRequest()
    {
        var handler = new FakeHandler((req, body, ct) => Task.FromResult(JsonResponse("\"ok\"")));
        using var api = new ApiClient(handler, BaseUrl);
        var req = api.CreateRequest("Test.Svc", null);
        req.Abort();

        var ex = Assert.Throws<OperationCanceledException>(() => api.Call<string>(req));
        Assert.Equal("请求已被终止", ex.Message);
        Assert.Empty(handler.Captures);
    }
}
