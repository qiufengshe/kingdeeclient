using System.Text.Json;

namespace Kingdee.CDP.WebApi.SDK;

/// <summary>
/// 服务端异步查询（InvokeMode.Query）的轮询状态快照，由
/// <see cref="ApiClient.ExecuteQueryStreamAsync"/> 逐个产出。
/// </summary>
public sealed record QueryStatus
{
    public string? TaskId { get; init; }

    /// <summary>查询状态，2 表示完成。</summary>
    public int Status { get; init; }

    public bool IsCompleted => Status == 2;

    public bool Cancelled { get; init; }

    public bool IsFaulted { get; init; }

    public string? Message { get; init; }

    public ServiceException? FaultedException { get; init; }

    public JsonElement Result { get; init; }
}
