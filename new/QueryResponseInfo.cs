using System.Text.Json;

namespace Kingdee.CDP.WebApi.SDK;

/// <summary>
/// 查询模式内部响应模型：Result 保持为 JsonElement，直接反序列化到目标类型，
/// 避免先构建 List/Dictionary 再序列化一次的额外开销。
/// </summary>
internal sealed class QueryResponseInfo
{
    public string? TaskId { get; set; }

    public int Status { get; set; }

    public bool Cancelled { get; set; }

    public bool IsFaulted { get; set; }

    public ServiceException? FaultedException { get; set; }

    public string? Message { get; set; }

    public JsonElement Result { get; set; }
}
