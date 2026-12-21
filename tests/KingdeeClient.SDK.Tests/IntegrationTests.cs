using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using static Kingdee.CDP.WebApi.SDK.Tests.TestUtil;

namespace Kingdee.CDP.WebApi.SDK.Tests;

public class IntegrationTests
{
    [Fact]
    public async Task DefaultSocketsHttpHandler_SyncAndAsyncRoundtrip()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var serverTask = Task.Run(async () =>
        {
            for (int i = 0; i < 2; i++)
            {
                using var tcp = await listener.AcceptTcpClientAsync();
                using var stream = tcp.GetStream();
                var buffer = new byte[8192];
                var ms = new MemoryStream();
                int headerEnd = -1;
                int contentLength = 0;
                while (true)
                {
                    int n = await stream.ReadAsync(buffer);
                    if (n <= 0) break;
                    ms.Write(buffer, 0, n);
                    byte[] arr = ms.GetBuffer();
                    int len = (int)ms.Length;
                    if (headerEnd < 0)
                    {
                        for (int j = 0; j + 3 < len; j++)
                        {
                            if (arr[j] == (byte)'\r' &&
                                arr[j + 1] == (byte)'\n' &&
                                arr[j + 2] == (byte)'\r' &&
                                arr[j + 3] == (byte)'\n')
                            {
                                headerEnd = j + 4;
                                break;
                            }
                        }
                        if (headerEnd >= 0)
                        {
                            string headers = Encoding.ASCII.GetString(arr, 0, headerEnd);
                            foreach (string line in headers.Split("\r\n"))
                            {
                                if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                                {
                                    contentLength = int.Parse(line.Split(':')[1].Trim());
                                }
                            }
                        }
                    }
                    if (headerEnd >= 0 && len - headerEnd >= contentLength) break;
                }
                byte[] body = Encoding.UTF8.GetBytes("{\"ok\":true}");
                string response = "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n";
                byte[] head = Encoding.ASCII.GetBytes(response);
                await stream.WriteAsync(head);
                await stream.WriteAsync(body);
                await stream.FlushAsync();
            }
        });

        try
        {
            using var api = new ApiClient($"http://127.0.0.1:{port}/");
            api.InitClient("acct", "app", "sec", "user");
            string? syncRes = api.Execute<string>("Real.Test", null);
            string? asyncRes = await api.ExecuteAsync<string>("Real.Test");
            await serverTask;
            Assert.Equal("{\"ok\":true}", syncRes);
            Assert.Equal("{\"ok\":true}", asyncRes);
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public void DefaultClient_CanBeConstructed()
    {
        using var api = new KingdeeClient("http://localhost:1/");
        Assert.NotNull(api);
    }

    [Fact]
    public async Task DefaultClients_ShareConnectionPool_ButIsolateCookies()
    {
        await using var server = new MiniHttpServer(req =>
        {
            var extra = new Dictionary<string, string>();
            if (req.Path.Contains("Login", StringComparison.Ordinal))
            {
                extra["Set-Cookie"] = "srv=abc; Path=/";
            }
            return extra;
        });
        string url = $"http://127.0.0.1:{server.Port}/k3cloud/";
        using var a = new ApiClient(url);
        a.InitClient("acct", "app", "sec", "user");
        using var b = new ApiClient(url);
        b.InitClient("acct", "app", "sec", "user");

        string? r1 = a.Execute<string>("LoginStep", null);
        string? r2 = await a.ExecuteAsync<string>("AfterLogin");
        string? r3 = b.Execute<string>("Other", null);
        Assert.Equal("{\"ok\":true}", r1);
        Assert.Equal("{\"ok\":true}", r2);
        Assert.Equal("{\"ok\":true}", r3);

        List<ParsedRequest> reqs;
        lock (server.Requests)
        {
            reqs = server.Requests.ToList();
        }
        Assert.Equal(3, reqs.Count);
        Assert.False(reqs[0].Headers.ContainsKey("Cookie"));
        Assert.True(reqs[1].Headers.TryGetValue("Cookie", out string? c1) && c1.Contains("srv=abc"));
        Assert.False(reqs[2].Headers.ContainsKey("Cookie"));
        Assert.Equal(1, server.AcceptedConnections);
    }

    [Fact]
    public void IHttpClientFactory_DefaultAndCustomNamedClient()
    {
        using var _ = new TempConfigFile(null);
        var handler = new FakeHandler((req, body, ct) => Task.FromResult(JsonResponse("{\"ok\":true}")));
        var factory = new StubHttpClientFactory(name => new HttpClient(handler, disposeHandler: false));

        using var api = new KingdeeClient(factory);
        Assert.Single(factory.Names);
        Assert.Equal(ApiClient.DefaultHttpClientName, factory.Names[0]);
        Assert.Equal("{\"ok\":true}", api.Save("BD_X", "{}"));
        var first = handler.Captures[0];
        Assert.Equal("https://api.kingdee.com/galaxyapi/Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.Save.common.kdsvc", first.Uri);
        Assert.False(first.Headers.ContainsKey("X-Kd-Appkey"));

        using var api2 = new ApiClient(factory, BaseUrl, "my-client");
        api2.Execute<string>("Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.Save", new object[] { "BD_X", "{}" });
        Assert.Equal(2, factory.Names.Count);
        Assert.Equal("my-client", factory.Names[1]);
        Assert.Equal(BaseUrl + "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.Save.common.kdsvc", handler.Captures[1].Uri);
    }

    [Fact]
    public async Task DefaultClient_LoadsJsonConfig()
    {
        await using var server = new MiniHttpServer(_ => new Dictionary<string, string>());
        string json = $$"""
        {
          "X-KDApi-ServerUrl": "http://127.0.0.1:{{server.Port}}/k3cloud",
          "X-KDApi-TimeOut": 30,
          "Kingdee": {
            "X-KDApi-AppID": "cfgapp",
            "X-KDApi-AppSec": "cfgsec",
            "X-KDApi-AcctID": "cfgacct",
            "X-KDApi-UserName": "cfguser",
            "X-KDApi-LCID": 2052,
            "X-KDApi-OrgNum": "200"
          }
        }
        """;
        using var _ = new TempConfigFile(json);

        using (var api = new KingdeeClient())
        {
            Assert.Equal("{\"ok\":true}", api.Execute<string>("Cfg.Svc", null));
        }

        ParsedRequest request;
        lock (server.Requests)
        {
            request = server.Requests.Last();
        }
        Assert.Equal("/k3cloud/Cfg.Svc.common.kdsvc", request.Path);
        Assert.Equal("cfgapp", request.Headers["X-Kd-Appkey"]);
        string expectedAppData = Convert.ToBase64String(Encoding.UTF8.GetBytes("cfgacct,cfguser,2052,200"));
        Assert.Equal(expectedAppData, request.Headers["X-Kd-Appdata"]);
        string expectedSig = EnDecode.HmacSHA256("cfgappcfgacct,cfguser,2052,200", "cfgsec", Encoding.UTF8, isHex: true);
        Assert.Equal(expectedSig, request.Headers["X-Kd-Signature"]);
    }

    [Fact]
    public void KingdeeConfig_ReadsJsonReloadsAndRejectsInvalid()
    {
        using var config = new TempConfigFile("""
        {
          // 注释
          "X-KDApi-ServerUrl": "http://flat/",
          "X-KDApi-TimeOut": 123,
          "ExtraBool": true,
          "Kingdee": {
            "ProxyHost": "http://proxy:8080/",
            "X-KDApi-AppID": "nested-app"
          }
        }
        """);

        Assert.Equal("http://flat/", KingdeeConfig.Get("X-KDApi-ServerUrl"));
        Assert.Equal("123", KingdeeConfig.Get("x-kdapi-timeout"));
        Assert.Equal("true", KingdeeConfig.Get("ExtraBool"));
        Assert.Equal("http://proxy:8080/", KingdeeConfig.Get("ProxyHost"));
        Assert.Equal("nested-app", KingdeeConfig.Get("X-KDApi-AppID"));
        Assert.Null(KingdeeConfig.Get("MissingKey"));

        config.Write("{\"X-KDApi-ServerUrl\":\"http://changed-2/\",\"X-KDApi-AppID\":\"top\"}");
        Assert.Equal("http://changed-2/", KingdeeConfig.Get("X-KDApi-ServerUrl"));
        Assert.Null(KingdeeConfig.Get("ProxyHost"));

        config.Write("{invalid");
        Assert.Throws<InvalidOperationException>(() => KingdeeConfig.Get("X-KDApi-ServerUrl"));
    }
}
