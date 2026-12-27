using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Kingdee.CDP.WebApi.SDK;
using Kingdee.CDP.WebApi.SDK.DataEntify;
using KingdeeWebApiDemo;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

// SDK 使用自己的 JSON 配置读取器（KingdeeConfig）；这里与 ASP.NET Core 共用内容根下的 appsettings.json。
string configPath = Path.Combine(builder.Environment.ContentRootPath, "appsettings.json");
if (File.Exists(configPath))
{
    KingdeeConfig.FilePath = configPath;
}

// 注册命名客户端，通过 IHttpClientFactory 创建（连接池、代理、证书等由这里配置）。
builder.Services.AddHttpClient(ApiClient.DefaultHttpClientName, client =>
{
    client.DefaultRequestVersion = HttpVersion.Version20;
    // 超时由 KingdeeClient 自己通过 CancellationToken 控制。
    client.Timeout = Timeout.InfiniteTimeSpan;
})
.ConfigurePrimaryHttpMessageHandler(() =>
{
    var handler = new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
        EnableMultipleHttp2Connections = true,
    };
    // 与 SDK 默认处理器保持一致：信任自签名证书。生产环境建议替换为受控的证书校验。
    handler.SslOptions.RemoteCertificateValidationCallback = static (_, _, _, _) => true;
    return handler;
});

// 单例 KingdeeClient：整个进程只创建一次，复用同一个命名 HttpClient、连接池、Cookie 与预计算认证头，
// 避免每次请求 new KingdeeClient / CreateClient。容器负责在应用退出时释放，业务代码不要 using/Dispose。
builder.Services.AddSingleton(sp => new KingdeeClient(sp.GetRequiredService<IHttpClientFactory>()));

// 业务服务同样注册为单例，直接注入上面的 KingdeeClient。
builder.Services.AddSingleton<KingdeeService>();

var app = builder.Build();

// 将 SDK 异常转换为统一的 JSON 错误响应。
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (ServiceException ex)
    {
        int httpCode = ex.GetHttpCode();
        context.Response.StatusCode = httpCode is >= 400 and <= 599
            ? httpCode
            : StatusCodes.Status502BadGateway;
        await context.Response.WriteAsJsonAsync(
            new { error = ex.Message, errorCode = ex.ErrorCode }, context.RequestAborted);
    }
    catch (TimeoutException ex)
    {
        context.Response.StatusCode = StatusCodes.Status504GatewayTimeout;
        await context.Response.WriteAsJsonAsync(new { error = ex.Message }, context.RequestAborted);
    }
});

app.MapGet("/", () => Results.Text(
    """
    Kingdee WebApi Demo (ASP.NET Core)

    GET  /api/kingdee/ping
    POST /api/kingdee/query
         body: {"formId":"SAL_SaleOrder","fieldKeys":"FBillNo,FDate,FDocumentStatus","filterString":"","orderString":"","startRow":0,"limit":100}
    POST /api/kingdee/save/{formId}
         body: 金蝶 Save 请求的 data JSON
    POST /api/kingdee/view/{formId}
         body: 金蝶 View 请求的 data JSON（直接注入 KingdeeClient 示例）
    """,
    "text/plain; charset=utf-8"));

app.MapGet("/api/kingdee/ping", () => Results.Ok(new { status = "ok", time = DateTimeOffset.Now }));

// 示例 1：注入单例业务服务（复用同一个 KingdeeClient）。
app.MapPost("/api/kingdee/query", async (QueryParam param, KingdeeService service, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(param.FormId) || string.IsNullOrWhiteSpace(param.FieldKeys))
    {
        return Results.BadRequest(new { error = "formId 和 fieldKeys 不能为空" });
    }
    if (param.Limit <= 0)
    {
        param.Limit = 100;
    }

    // 泛型调用：T 决定反序列化后的返回类型（默认行集合 List<List<object>>）
    var rows = await service.QueryAsync<List<List<object>>>(param, ct);
    return Results.Ok(rows ?? []);
});

// 示例 2：单例业务服务执行保存。
app.MapPost("/api/kingdee/save/{formId}", async (string formId, HttpRequest request, KingdeeService service, CancellationToken ct) =>
{
    string data = await ReadBodyAsync(request, ct);
    string? result = await service.SaveAsync(formId, data, ct);
    return Results.Content(result ?? string.Empty, "application/json; charset=utf-8");
});

// 示例 3：直接注入单例 KingdeeClient（由 DI 容器负责释放，不要写 using）。
app.MapPost("/api/kingdee/view/{formId}", async (string formId, HttpRequest request, KingdeeClient client, CancellationToken ct) =>
{
    string data = await ReadBodyAsync(request, ct);
    string? result = await client.ViewAsync(formId, data, ct);
    return Results.Content(result ?? string.Empty, "application/json; charset=utf-8");
});

app.Run();

static async Task<string> ReadBodyAsync(HttpRequest request, CancellationToken ct)
{
    using var reader = new StreamReader(request.Body, Encoding.UTF8);
    return await reader.ReadToEndAsync(ct);
}
