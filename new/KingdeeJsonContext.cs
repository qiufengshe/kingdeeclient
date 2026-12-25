using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kingdee.CDP.WebApi.SDK;

/// <summary>
/// 热路径 JSON 模型（查询轮询响应、进度数组）的源生成元数据，避免反射元数据发现开销。
/// 选项与 JsonConfig.Options 中与读取相关的配置保持一致。
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    NumberHandling = JsonNumberHandling.AllowReadingFromString,
    AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip)]
[JsonSerializable(typeof(QueryResponseInfo))]
[JsonSerializable(typeof(ProgressInfo[]))]
internal sealed partial class KingdeeJsonContext : JsonSerializerContext
{
}
