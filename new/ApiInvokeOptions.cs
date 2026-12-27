using System;
using Kingdee.CDP.WebApi.SDK.DataEntify;

namespace Kingdee.CDP.WebApi.SDK;

/// <summary>
/// 现代异步调用选项，用于 <see cref="ApiClient.InvokeAsync{T}"/>。
/// 旧版 API 保持不变。
/// </summary>
public sealed class ApiInvokeOptions
{
    public static ApiInvokeOptions Default { get; } = new();

    /// <summary>调用模式：同步执行或服务端异步查询（InvokeMode.Query）。</summary>
    public InvokeMode Mode { get; init; } = InvokeMode.Syn;

    /// <summary>
    /// 总超时。为 null 时使用配置中的 X-KDApi-TimeOut（默认 300 秒）；
    /// 为 <see cref="Timeout.InfiniteTimeSpan"/> 或小于等于零表示不限制超时。
    /// </summary>
    public TimeSpan? Timeout { get; init; }

    /// <summary>进度轮询间隔，仅在 <see cref="Mode"/> 为 Syn 且传入 progress 时生效；无效值回退为 5 秒。</summary>
    public TimeSpan ProgressReportInterval { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>请求完成后是否再拉取一次最终进度。</summary>
    public bool AutoGetLastProgress { get; init; } = true;

    /// <summary>时间来源，用于查询轮询延迟、超时与进度定时器，默认系统时钟。</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;
}
