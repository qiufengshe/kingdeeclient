# KingdeeClient

金蝶云 WebApi SDK（`KingdeeClient.SDK`），基于 .NET 11、`HttpClient` / `SocketsHttpHandler` 与 `System.Text.Json` 实现，支持异步接口、`IHttpClientFactory` 与 JSON 配置。

- 客户端类：`KingdeeClient`（继承 `ApiClient`）
- 使用文档：[USAGE.md](USAGE.md)
- 示例项目：`examples/KingdeeQueryDemo`（控制台）、`examples/KingdeeWebApiDemo`（ASP.NET Core）
- 测试项目：`tests/KingdeeClient.SDK.Tests`

```csharp
using Kingdee.CDP.WebApi.SDK;

using var api = new KingdeeClient();
List<List<object>>? rows = await api.ExecuteBillQueryAsync(queryJson);
```
