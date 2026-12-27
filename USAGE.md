# KingdeeClient.SDK 使用文档

基于 .NET 11、`HttpClient` / `SocketsHttpHandler` 与 `System.Text.Json` 重写的金蝶云 WebApi SDK，兼容官方 SDK 调用方式，并提供现代 `Task` 异步接口。

## 目录

- [环境要求](#环境要求)
- [安装与引用](#安装与引用)
- [配置](#配置)
- [快速开始](#快速开始)
- [登录与认证](#登录与认证)
- [执行请求](#执行请求)
- [现代异步 API](#现代异步-api)
- [查询示例](#查询示例)
- [错误处理与取消](#错误处理与取消)
- [IHttpClientFactory 与自定义 Handler](#ihttpclientfactory-与自定义-handler)
- [性能特性](#性能特性)
- [运行测试与示例](#运行测试与示例)

## 环境要求

- .NET 11（`net11.0`）

## 安装与引用

直接引用项目：

```xml
<ItemGroup>
  <ProjectReference Include="..\..\new\KingdeeClient.SDK.csproj" />
</ItemGroup>
```

或打包后引用 NuGet 包。命名空间：

```csharp
using Kingdee.CDP.WebApi.SDK;
using Kingdee.CDP.WebApi.SDK.DataEntify;
```

## 配置

SDK 使用 JSON 文件替代传统 `App.config`，默认读取应用输出目录下的 `appsettings.json`（不存在时回退当前工作目录）。配置通过 `KingdeeConfig` 读取，支持：

- 扁平键：`"X-KDApi-ServerUrl": "..."`；
- 嵌套节点：`"Kingdee": { "X-KDApi-ServerUrl": "..." }`；
- 键名大小写不敏感，支持注释与尾逗号；
- 文件修改后自动重新加载，也可调用 `KingdeeConfig.Reload()` 手动刷新；
- 自定义路径：`KingdeeConfig.FilePath = "D:/config/k3cloud.json"`，或设置环境变量 `KINGDEE_CONFIG_PATH`。

`new KingdeeClient()` / `new ApiClient()` 无参构造时会自动从 JSON 配置读取服务器地址、默认超时和认证信息：

```json
{
  "X-KDApi-ServerUrl": "https://your-k3cloud-host/k3cloud/",
  "X-KDApi-TimeOut": 300,
  "X-KDApi-AppID": "your-app-id",
  "X-KDApi-AppSec": "your-app-secret",
  "X-KDApi-AcctID": "账套ID",
  "X-KDApi-UserName": "集成用户",
  "X-KDApi-LCID": 2052,
  "X-KDApi-OrgNum": "",
  "ProxyHost": ""
}
```

配置项说明：

| 键 | 说明 | 默认值 |
| --- | --- | --- |
| `X-KDApi-ServerUrl` | 金蝶服务地址，缺少末尾 `/` 会自动补全 | `https://api.kingdee.com/galaxyapi/` |
| `X-KDApi-TimeOut` | 默认请求超时（秒） | `300` |
| `X-KDApi-AppID` | 应用 AppID；包含 `_` 时自动启用 X-Api 签名 | 无 |
| `X-KDApi-AppSec` | 应用 AppSecret | 无 |
| `X-KDApi-AcctID` | 账套 ID | 无 |
| `X-KDApi-UserName` | 集成用户名 | 无 |
| `X-KDApi-LCID` | 语言 ID | `2052` |
| `X-KDApi-OrgNum` | 组织编码（可选） | 无 |
| `ProxyHost` | 代理地址（可选） | 无 |
| `AppSecretPwd` | 解密码（用于 AppID 中加密的 AppSecret，可选） | SDK 内置默认值 |

> 配置中提供 `X-KDApi-AppID` 时，`AppSec`、`UserName`、`AcctID` 必填，缺失会在构造 `ApiClient` 时抛出 `ArgumentException`。

## 快速开始

### 方式一：读取 JSON 配置

```csharp
using var api = new KingdeeClient();
// 自动使用 appsettings.json 中的 ServerUrl 和认证信息
string? result = await api.ViewAsync("BD_Form", """{"CreateOrgId":0,"Number":""}""");
```

### 方式二：代码显式初始化

```csharp
using var api = new KingdeeClient("https://your-k3cloud-host/k3cloud/");
api.InitClient(
    acctID: "账套ID",
    appID: "your-app-id",
    appSec: "your-app-secret",
    userName: "集成用户",
    lcid: 2052,
    orgNum: "");

// 或者仅设置服务地址与超时（秒）
using var api2 = new KingdeeClient("https://your-k3cloud-host/k3cloud/", timeout: 60);
```

## 登录与认证

SDK 提供同步与 `Task` 异步版本（均支持 `CancellationToken`）：

```csharp
// 用户名密码登录（内部使用 DES 加密账号密码）
bool ok = await api.LoginAsync("账套ID", "用户名", "密码", 2052);

// 应用密钥登录
bool ok2 = await api.LoginByAppSecretAsync("账套ID", "用户名", "AppID", "AppSecret", 2052);

// 其他登录方式：LoginBySignAsync / LoginBySimplePassportAsync / LoginByMobileCardAsync / LoginByRSAAuthAsync

// 验证登录 / 登出
string? loginInfo = await api.ValidateLoginAsync("账套ID", "用户名", "密码", 2052);
bool loggedOut = await api.LogoutAsync();
```

## 执行请求

### 1. 强类型业务接口

`KingdeeClient` 提供官方全部 27 个业务方法，同步方法保留原名，异步方法以 `Async` 结尾：

```csharp
string? saveJson = await api.SaveAsync("SAL_SaleOrder", orderJson);
string? auditJson = await api.AuditAsync("SAL_SaleOrder", """{"Ids":"100001"}""");
List<List<object>>? rows = await api.ExecuteBillQueryAsync(queryJson);
```

### 2. 泛型执行

```csharp
// 同步 / 异步
string? raw = api.Execute<string>("Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.ExecuteBillQuery",
    new object[] { queryJson });

List<List<object>>? rows = await api.ExecuteAsync<List<List<object>>>(
    "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.ExecuteBillQuery",
    new object[] { queryJson },
    failcallback: null,
    timeout: 60,
    ct: CancellationToken.None);
```

> 无参数调用时请显式传入 `null`，例如 `api.Execute<string>("Some.Service", null)`，避免与带可选参数的重载产生重载歧义。

### 3. ExecuteJson / Query 模式

```csharp
// 同步模式
var syn = await api.ExecuteJsonAsync<List<List<object>>>(serviceName, parameters, null, 60, InvokeMode.Syn);

// 服务端异步查询模式（内部先 BeginQueryImpl，再轮询 QueryAsyncResult 直到 Status == 2）
var query = await api.ExecuteJsonAsync<List<List<object>>>(serviceName, parameters, null, 120, InvokeMode.Query, ct);
```

> `InvokeMode.Asyn` 与官方 SDK 一致暂不支持；请使用上面的异步查询模式或 `Task` 异步接口。

### 4. 旧版回调式异步 API

```csharp
api.ExecuteAsync<string>(
    "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.Save",
    result => Console.WriteLine(result),
    parameters: new object[] { "SAL_SaleOrder", orderJson },
    progressCallback: progress => Console.WriteLine($"进度 {progress[0].Percentage}%"),
    failcallback: null,
    timeout: 0,
    reportInterval: 5);
```

## 现代异步 API

面向 .NET 11 新增的异步入口，与旧版 API 并存（旧方法签名和行为不变），统一使用 `Task`、`CancellationToken`、`TimeProvider`、`IProgress<T>` 与 `IAsyncEnumerable<T>`。

```csharp
using Kingdee.CDP.WebApi.SDK;
using Kingdee.CDP.WebApi.SDK.DataEntify;

// 1. 泛型调用（默认 Syn）：TimeSpan 超时 + 取消令牌
List<List<object>>? result = await api.InvokeAsync<List<List<object>>>(
    "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.ExecuteBillQuery",
    new object[] { queryJson },
    new ApiInvokeOptions { Timeout = TimeSpan.FromSeconds(30) },
    ct: ct);

// 2. 服务端异步查询（InvokeMode.Query）
List<List<object>>? rows = await api.InvokeAsync<List<List<object>>>(
    "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.ExecuteBillQuery",
    new object[] { queryJson },
    new ApiInvokeOptions { Mode = InvokeMode.Query, Timeout = TimeSpan.FromMinutes(5) },
    ct: ct);

// 3. 进度推送：IProgress<ProgressInfo[]>，请求结束会等待轮询停止
var progress = new Progress<ProgressInfo[]>(items => Console.WriteLine(items[0].Percentage));
string? raw = await api.InvokeAsync<string>(
    "Some.Service",
    new object[] { "p" },
    new ApiInvokeOptions { ProgressReportInterval = TimeSpan.FromSeconds(1) },
    progress,
    ct);

// 4. 查询状态流（IAsyncEnumerable<QueryStatus>）
await foreach (QueryStatus status in api.ExecuteQueryStreamAsync(
    "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.ExecuteBillQuery",
    new object[] { queryJson },
    TimeSpan.FromMilliseconds(500),
    ct))
{
    Console.WriteLine($"Status={status.Status}, Completed={status.IsCompleted}");
    if (status.IsCompleted)
    {
        // status.Result 为 JsonElement
    }
}

// 5. 使用已构造的 ApiRequest 直接异步发送
string raw2 = await api.SendAsync(api.CreateRequest("Some.Service", new object[] { "p" }), ct);
var typed = await api.SendAsync<List<List<object>>>(api.CreateRequest("..."), ct);
```

`ApiInvokeOptions` 说明：

| 属性 | 说明 | 默认值 |
| --- | --- | --- |
| `Mode` | `InvokeMode.Syn` / `InvokeMode.Query` | `Syn` |
| `Timeout` | 总超时；`null` 读取 `X-KDApi-TimeOut`；`Timeout.InfiniteTimeSpan` 或小于等于零表示不限时 | `null` |
| `ProgressReportInterval` | 进度轮询间隔（仅 Syn + `progress`） | 5 秒 |
| `AutoGetLastProgress` | 完成后拉取一次最终进度 | `true` |
| `TimeProvider` | 轮询延迟、超时与进度定时器的时间源 | `TimeProvider.System` |

说明：

- `InvokeMode.Query` 下不支持 `IProgress<ProgressInfo[]>`，传入 `progress` 会抛出 `ArgumentException`；
- 新 API 内部使用 `IProgress<T>` 推送进度并在返回前等待后台轮询停止，不再使用 fire-and-forget 回调；
- 非 async 包装方法直接返回内部 `Task`，配合 `<Features>runtime-async=on</Features>` 走零分配快路径。

## 查询示例

### 1. 使用 QueryParam 构造查询条件

```csharp
using Kingdee.CDP.WebApi.SDK.DataEntify;

var param = new QueryParam
{
    FormId = "SAL_SaleOrder",
    FieldKeys = "FBillNo,FDate,FDocumentStatus",
    FilterString = "FDocumentStatus='C'",
    OrderString = "FDate DESC",
    StartRow = 0,
    Limit = 500,
    TopRowCount = 0,
};

string queryJson = param.ToJson();
List<List<object>>? rows = await api.ExecuteBillQueryAsync(queryJson);
```

`ExecuteBillQueryAsync` 返回行集合，单元格类型按 JSON 值保持为 `string`、`long`、`double`、`bool` 或 `null`（与 Newtonsoft 行为一致）。

### 2. 分页查询全部数据

```csharp
var param = new QueryParam
{
    FormId = "SAL_SaleOrder",
    FieldKeys = "FBillNo,FDate",
    FilterString = "FDocumentStatus='C'",
    OrderString = "FDate DESC",
    Limit = 500,
};

int startRow = 0;
while (true)
{
    param.StartRow = startRow;
    List<List<object>>? page = await api.ExecuteBillQueryAsync(param.ToJson(), ct);
    if (page is null || page.Count == 0)
    {
        break;
    }
    foreach (var row in page)
    {
        Console.WriteLine(string.Join(" | ", row));
    }
    if (page.Count < param.Limit)
    {
        break;
    }
    startRow += page.Count;
}
```

### 3. 服务端异步查询模式（`InvokeMode.Query`）

数据量较大、同步查询超时，可使用服务端异步查询模式。SDK 会自动轮询任务结果（间隔按 200ms → 400ms → 800ms → 1000ms 自适应退避），并支持超时与取消：

```csharp
using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));

var param = new QueryParam
{
    FormId = "SAL_SaleOrder",
    FieldKeys = "FBillNo,FDate,FDocumentStatus",
    FilterString = "FDocumentStatus='C'",
    StartRow = 0,
    Limit = 2000,
};

List<List<object>>? rows = await api.ExecuteJsonAsync<List<List<object>>>(
    "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.ExecuteBillQuery",
    new object[] { param.ToJson() },
    failcallback: null,
    timeout: 300,
    type: InvokeMode.Query,
    ct: cts.Token);
```

同步版本：

```csharp
List<List<object>>? rows = api.ExecuteJson<List<List<object>>>(
    "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.ExecuteBillQuery",
    new object[] { param.ToJson() },
    null,
    300,
    InvokeMode.Query);
```

### 4. 需要原始 JSON 字符串时

```csharp
// BillQuery 返回原始 JSON 字符串
string? rawJson = await api.BillQueryAsync(queryJson);

// 指定返回 string 时不做反序列化
string? raw = await api.ExecuteAsync<string>(
    "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.ExecuteBillQuery",
    new object[] { queryJson });
```

### 5. 使用自定义服务请求

```csharp
ApiServiceRequest request = api.CreateRequest("Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.ExecuteBillQuery",
    new object[] { queryJson });
request.TimeoutMs = 60_000;

string? raw = await api.CallAsync(request, ct: CancellationToken.None);
List<List<object>>? typed = await api.CallAsync<List<List<object>>>(request);
```

## 错误处理与取消

```csharp
try
{
    var rows = await api.ExecuteBillQueryAsync(queryJson, ct);
}
catch (ServiceException ex)
{
    // 业务异常、HTTP 非 2xx、反序列化失败均包装为 ServiceException
    Console.WriteLine($"业务异常: {ex.Message}, ErrorCode={ex.ErrorCode}, HttpCode={ex.GetHttpCode()}");
}
catch (TimeoutException ex)
{
    Console.WriteLine($"请求超时: {ex.Message}");
}
catch (OperationCanceledException)
{
    Console.WriteLine("请求已取消或已调用 Abort()");
}
```

失败回调与 `Handled`：

```csharp
var result = await api.ExecuteAsync<string>("Some.Service", new object[] { "p" },
    failcallback: ex =>
    {
        Console.WriteLine("失败: " + ex.Message);
        ex.Handled = true; // 标记已处理，SDK 不再抛出，返回 default
    });
```

主动终止请求：

```csharp
ApiRequest request = api.CreateRequest("Some.Service", new object[] { "p" });
// 在另一个线程/任务中：
request.Abort(); // 抛出 OperationCanceledException("请求已被终止")
```

## IHttpClientFactory 与自定义 Handler

SDK 默认使用进程级单例 `SocketsHttpHandler` 共享连接池，每个 `ApiClient` 拥有独立的 Cookie 与认证状态。如需接入依赖注入或自定义连接池策略：

```csharp
// Startup / Program
services.AddHttpClient(ApiClient.DefaultHttpClientName, client =>
{
    client.DefaultRequestVersion = HttpVersion.Version20;
});
// 也可为该命名客户端配置主处理器、代理、证书等

// 推荐：在 DI 容器中注册为单例，整个进程只创建一次，避免每次请求重复构建客户端
builder.Services.AddSingleton<KingdeeClient>(sp =>
    new KingdeeClient(sp.GetRequiredService<IHttpClientFactory>())); // 默认命名客户端 "KingdeeClient.SDK"
// 也可以传自定义地址和命名客户端：new KingdeeClient(factory, serverUrl, "my-named-client")

// 使用工厂创建客户端（连接池/处理器由工厂管理）
public class MyService
{
    private readonly KingdeeClient _api;

    public MyService(KingdeeClient api) // 或直接注入 IHttpClientFactory，手动懒创建单例
    {
        _api = api;
    }

    public async Task QueryAsync()
    {
        // 不要 using/Dispose 注入进来的单例，由容器统一释放
        string? raw = await _api.BillQueryAsync("{\"FormId\":\"SAL_SaleOrder\",\"FieldKeys\":\"FBillNo\"}");
    }
}
```

单例复用说明：`KingdeeClient` 内部的请求对象、超时、取消令牌均按每次调用创建，`HttpClient`、CookieContainer、服务地址缓存与认证头可安全并发共享；配置/认证信息在单例首次创建时读取，修改 JSON 配置后需重启进程或重建实例。如存在按用户登录的会话状态（`LoginByAppSecretAsync` 等），不要放在全局单例上混用，应按会话隔离实例。

工厂模式下 SDK 会设置 `Timeout = InfiniteTimeSpan` 并使用自身超时控制，仍会从 JSON 配置读取认证信息。

自定义 `HttpMessageHandler`（测试或特殊场景，不读取 JSON 认证配置）：

```csharp
using var api = new ApiClient(myHandler, "https://your-k3cloud-host/k3cloud/");
```

## 性能特性

- 默认单例 `SocketsHttpHandler`：多客户端共享连接池，连接复用、自动 GZip/Deflate 解压、HTTP/2 协商、连接生命周期管理；Cookie 按 `ApiClient` 实例隔离。
- 请求体使用 `Utf8JsonWriter` 直接生成 UTF-8 字节，`parameters` 序列化无 UTF-16 中转。
- 静态请求头（`X-Kd-Appdata`、`X-Kd-Signature`）在 `InitClient` 时预计算；URL 编码、HMAC 使用查表/栈上缓冲减少分配。
- 查询模式轮询采用自适应间隔，等待期间不阻塞线程（异步），同步接口内部复用统一异步轮询实现。
- `KingdeeConfig` 按文件元数据缓存配置，修改后自动重载；`JsonObject` 惰性初始化，减少无谓对象分配。

## 运行测试与示例

```powershell
# 运行全部测试
dotnet test tests/KingdeeClient.SDK.Tests

# 运行查询示例
dotnet run --project examples/KingdeeQueryDemo
```

示例项目位于 `examples/KingdeeQueryDemo/`：

1. 复制 `appsettings.example.json` 为 `appsettings.json` 并填写真实地址与认证信息；
2. 修改示例中的单据标识 `FormId` 和字段 `FieldKeys`；
3. 运行项目即可看到分页查询与 `InvokeMode.Query` 异步查询结果。

ASP.NET Core 示例位于 `examples/KingdeeWebApiDemo/`，演示 `IHttpClientFactory` 注入、`AddScoped` 注册与 Minimal API 端点：

```powershell
# 复制配置并填写真实信息后运行（默认监听 http://localhost:5080）
dotnet run --project examples/KingdeeWebApiDemo
```
