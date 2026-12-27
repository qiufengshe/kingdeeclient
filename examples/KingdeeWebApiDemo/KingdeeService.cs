using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kingdee.CDP.WebApi.SDK;
using Kingdee.CDP.WebApi.SDK.DataEntify;

namespace KingdeeWebApiDemo;

/// <summary>
/// 业务服务示例：单例复用同一个 <see cref="KingdeeClient"/>，避免每次请求重复创建客户端。
/// 底层 HttpClient 由 IHttpClientFactory 创建并共享连接池，KingdeeClient 内部请求状态按调用隔离，可并发调用。
/// 单例实例由 DI 容器在应用退出时释放，业务代码中不要对其调用 Dispose/using。
/// </summary>
public sealed class KingdeeService
{
    private const string ExecuteBillQueryService =
        "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.ExecuteBillQuery";

    private readonly KingdeeClient _client;

    public KingdeeService(KingdeeClient client)
    {
        _client = client;
    }

    /// <summary>
    /// 查询单据，返回类型由调用方指定：
    /// T 为 <see cref="List{T}"/>（元素为 <see cref="List{T}"/>）时返回行集合；
    /// T 为 <see cref="string"/> 时返回原始 JSON；
    /// 也可以指定自定义 DTO 或 <see cref="System.Text.Json.JsonElement"/>。
    /// </summary>
    public Task<T?> QueryAsync<T>(QueryParam param, CancellationToken ct)
    {
        return _client.ExecuteAsync<T>(ExecuteBillQueryService, new object[] { param.ToJson() }, ct: ct);
    }

    /// <summary>常用重载：直接返回查询行集合。</summary>
    public Task<List<List<object>>?> QueryAsync(QueryParam param, CancellationToken ct)
    {
        return QueryAsync<List<List<object>>>(param, ct);
    }

    public Task<string?> SaveAsync(string formId, string data, CancellationToken ct)
    {
        return _client.SaveAsync(formId, data, ct);
    }

    public Task<string?> ViewAsync(string formId, string data, CancellationToken ct)
    {
        return _client.ViewAsync(formId, data, ct);
    }
}
