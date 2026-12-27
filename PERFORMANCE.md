# KingdeeClient.SDK 性能优化报告

- 日期：2026-12-25
- 目标框架：.NET 11 (`net11.0`)
- SDK：11.0.101，Release 构建，`<Features>runtime-async=on</Features>`
- 优化依据：`blazing-fast-dotnet` skill（先建立基线，再逐项修改并验证）

## 1. 测试方法

使用临时控制台微基准（位于系统临时目录，不纳入仓库）对比优化前后的热路径：

- 同步 / 异步请求均通过内联 `NoopHandler` 模拟 HTTP 响应，排除真实网络耗时。
- 每个基准先预热并触发 Tier-1 JIT，再执行多轮计时。
- 记录每操作耗时（最小 / 中位数）与每操作线程分配（`GC.GetAllocatedBytesForCurrentThread`）。
- 说明：当前环境 CPU 计时噪声较大，**分配量是稳定指标**；耗时以最小/中位值及量级作参考。

## 2. 优化前后对比

| 基准 | 优化前 min (中位) | 优化后 min (中位) | 优化前分配 | 优化后分配 | 分配变化 |
| --- | ---: | ---: | ---: | ---: | ---: |
| `ClientCreateRequest`（请求工厂） | 982.9 (1086.7) ns | 363.2 (381.3) ns | 1216 B | 320 B | **-74%** |
| `Request.GetRequestBodyBytes` | 4404.9 (5671.8) ns | 3506.3 (4319.3) ns | 2271 B | 2223 B | -2% |
| `Sync Execute`（Save，含传输） | 8354.0 (13490.6) ns | 8488.9 (10756.9) ns | 16247 B | 2887 B | **-82%** |
| `Async Save`（含传输） | 6603.6 (10268.0) ns | 4935.4 (6495.4) ns | 4031 B | 2887 B | **-28%** |
| `Sync SignedAppId`（X-Api 签名） | 11239.0 (13391.4) ns | 7889.8 (8343.4) ns | 18079 B | 4191 B | **-77%** |
| `Query_EndToEnd`（同步查询） | 9126.3 (18181.0) ns | 7270.8 (13810.3) ns | 4840 B | 3624 B | **-25%** |
| `Async_Query_EndToEnd` | 7242.5 (7556.8) ns | 5302.2 (5564.7) ns | 4840 B | 3624 B | **-25%** |
| `ExecuteBillQuery`（空参数） | 4644.1 (5393.5) ns | 2570.0 (2882.6) ns | 15560 B | 2200 B | **-86%** |
| `EnDecode.HmacSHA256`（Base64） | 1772.2 (2043.6) ns | 1576.8 (1700.9) ns | 112 B | 112 B | 0 |
| `EnDecode.HmacSHA256`（Hex） | 1723.1 (1933.9) ns | 1608.8 (1782.7) ns | 200 B | 200 B | 0 |
| `EnDecode.UrlEncodeWithUpperCode` | 251.7 (292.2) ns | ~247–350 ns（基本持平） | 448 B | 184 B | **-59%** |
| `JsonObject.Deserialize<List<List<object>>>` | 1342.4 (1378.0) ns | 1163.0 (1381.7) ns | 936 B | 936 B | 0 |
| `KingdeeConfig.Get` | 55075.6 (61180.3) ns | 62658.8 (63992.3) ns | 96 B | 96 B | 0 |

> 注：`KingdeeConfig.Get` 的耗时主要来自操作系统文件元数据查询（`FileInfo` 约 55µs/次），本轮只减少了重复的路径解析与文件检查，未改变“配置文件修改后立即生效”的语义。

## 3. 优化明细

### 3.1 请求构造与 `Uri` 缓存

- `new/ApiClient.cs`
  - 新增按 `(ServerUrl, ServiceName, Async)` 缓存的 `ConcurrentDictionary<(string, string, bool), Uri>`。
  - `CreateRequest` / `CreateAsyncRequest` / `CreateQueryRequest` 复用已解析的 `Uri`。
  - 查询轮询请求同样复用缓存 `Uri`。
  - `InitClient` 修改 `serverUrl` 时清理缓存。
- `new/ApiServiceRequest.cs`、`new/ApiQueryServiceRequest.cs`
  - 增加接收已解析 `Uri` 的内部构造重载；公共构造函数保持兼容。
- 效果：请求构造从约 `982.9ns / 1216B` 降至 `363.2ns / 320B`。

### 3.2 请求对象与中止控制

- `new/ApiRequest.cs`
  - 静态复用 `MediaTypeHeaderValue("application/json")`，避免每请求分配。
  - `_abortTarget` 由 `Lock` 改为 `Interlocked.Exchange` / `CompareExchange` / `Volatile.Read`，移除每请求的 `Lock` 对象分配和加锁开销。

### 3.3 同步响应读取

- `new/HttpTransport.cs`
  - 同步 `Send` 使用 `response.Content.ReadAsStringAsync(cts.Token)` 替代 `StreamReader`，去掉每次约 8KB 的内部缓冲区分配和额外解码对象。
  - `CaptureSessionId`、`StoreCookies` 使用 `HttpHeaders.NonValidated.TryGetValues`，避免创建类型化头集合。
  - `CookieHandler.AddCookies` 直接调用 `GetCookieHeader`，移除先遍历 `CookieContainer.Count` 的重复操作。
  - `ExtractErrorMessage` 使用 `SearchValues<char>` + `MemoryExtensions.IndexOfAnyExcept`，移除 `ToCharArray()` 分配。
- 效果：`Sync Execute` 分配 `16247B → 2887B`，`ExecuteBillQuery` 分配 `15560B → 2200B`。

### 3.4 `System.Text.Json`

- 新增 `new/KingdeeJsonContext.cs`
  - 源生成上下文包含 `QueryResponseInfo`、`ProgressInfo[]`。
  - 与 `JsonConfig.Options` 保持一致的读取选项：大小写不敏感、数字字符串、尾逗号、注释跳过。
- `new/ApiClient.cs`、`new/ProgressReporter.cs`
  - 查询轮询响应与进度数组改用源生成 `JsonTypeInfo` 反序列化。
- `new/JsonConfig.cs`
  - `ObjectPrimitiveConverter.Write` 增加 `string`、整型、浮点、`decimal`、`bool`、`DateTime`、`DateTimeOffset`、`JsonElement` 快速写入分支，避免常见参数值的反射式递归序列化。

### 3.5 异步运行时

- `new/KingdeeClient.SDK.csproj`
  - 启用 `<Features>runtime-async=on</Features>`。
- 效果：异步端到端分配进一步下降约 216B/次，异步 `Save` 与查询路径耗时下降。

### 3.6 编码、签名与 URL 编码

- `new/EnDecode.cs`
  - `HmacSHA256` 使用 `Encoding.TryGetBytes` 单次编码到栈缓冲区，去掉 `GetByteCount` 预扫描。
  - Hex 输出使用 `Convert.TryToHexStringLower`（SIMD 优化 API）替代手写循环。
  - `UrlEncodeWithUpperCode` ASCII/UTF-8 路径使用 `stackalloc char[512]` 单次构建字符串；超长或非 ASCII 回退到原有 `StringBuilder` 路径。
- 效果：`UrlEncode` 分配 `448B → 184B`，`SignedAppId` 分配随签名路径同步下降。

### 3.7 配置读取

- `new/KingdeeConfig.cs`
  - 去掉独立的 `File.Exists` / 环境变量重复判断，每个读取周期只构造一个 `FileInfo` 并复用它获取 `Exists`、`LastWriteTimeUtc`、`Length`。
  - 显式 `FilePath` 与环境变量路径直接创建 `FileInfo`，减少额外系统调用。

## 4. 兼容性与行为

- 公共 API 签名保持不变；原有同步、异步、旧版回调、进度、查询轮询、登录/登出行为均保留。
- 查询轮询继续使用自适应退避（200ms → 400ms → 800ms → 1000ms）。
- 配置读取仍保证文件变化后下次读取立即生效。
- 同步响应读取改由 `ReadAsStringAsync` 处理，会遵循响应 `Content-Type` 的字符集（默认 UTF-8）。

## 5. 验证结果

- `dotnet build new/KingdeeClient.SDK.csproj -c Release`：0 警告，0 错误
- `dotnet test tests/KingdeeClient.SDK.Tests/KingdeeClient.SDK.Tests.csproj -c Release`：**61 / 61 通过**
- `dotnet build examples/KingdeeQueryDemo/KingdeeQueryDemo.csproj -c Release`：0 警告，0 错误
- 未提交、未推送任何变更。
