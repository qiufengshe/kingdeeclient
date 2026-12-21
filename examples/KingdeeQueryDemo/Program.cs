using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kingdee.CDP.WebApi.SDK;
using Kingdee.CDP.WebApi.SDK.DataEntify;

// 支持通过命令行参数指定配置文件：dotnet run --project examples/KingdeeQueryDemo -- path/to/appsettings.json
if (args.Length > 0)
{
    KingdeeConfig.FilePath = args[0];
}
else
{
    string defaultConfig = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
    if (!File.Exists(defaultConfig))
    {
        PrintSetupHint(defaultConfig);
        return 0;
    }
}

string? serverUrl = KingdeeConfig.Get("X-KDApi-ServerUrl");
string? appId = KingdeeConfig.Get("X-KDApi-AppID");
string? appSec = KingdeeConfig.Get("X-KDApi-AppSec");
string? userName = KingdeeConfig.Get("X-KDApi-UserName");
string? dbId = KingdeeConfig.Get("X-KDApi-DBId");
if (string.IsNullOrWhiteSpace(serverUrl) || string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(appSec)
    || serverUrl.Contains("your-k3cloud-host", StringComparison.OrdinalIgnoreCase)
    || appId == "your-app-id" || appSec == "your-app-secret")
{
    PrintSetupHint(KingdeeConfig.FilePath ?? Path.Combine(AppContext.BaseDirectory, "appsettings.json"));
    return 0;
}

int lcid = int.TryParse(KingdeeConfig.Get("X-KDApi-LCID"), out int parsedLcid) ? parsedLcid : 2052;

// 默认构造函数读取 JSON 配置：ServerUrl、超时与认证头（X-Kd-Appkey / X-Kd-Appdata / X-Kd-Signature）
using var api = new KingdeeClient();

using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));

try
{
    // 可选：应用密钥登录，获取会话（KDSERVICE_SESSIONID 会由 SDK 自动保存并在后续请求携带）
    if (!string.IsNullOrWhiteSpace(dbId) && dbId != "your-db-id" && !string.IsNullOrWhiteSpace(userName))
    {
        string? loginResult = await api.LoginByAppSecretAsync(dbId, userName, appId, appSec, lcid, cts.Token);
        bool loggedIn = IsLoginSuccess(loginResult);
        Console.WriteLine(loggedIn ? "登录成功。" : "登录失败（LoginResultType != 1）：" + loginResult);
        if (!loggedIn)
        {
            return 1;
        }
    }
    else
    {
        Console.WriteLine("未配置 X-KDApi-DBId，跳过登录（仅使用应用认证头）。如需会话请先配置账套 ID。");
    }

    // 查询条件：请把 FormId / FieldKeys 改成实际业务单据与字段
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

    // ---------- 示例 1：ExecuteBillQueryAsync 分页查询 ----------
    Console.WriteLine();
    Console.WriteLine("=== 示例 1：ExecuteBillQueryAsync 分页查询 ===");
    int startRow = 0;
    int total = 0;
    try
    {
        while (true)
        {
            param.StartRow = startRow;
            List<List<object>>? page = await api.ExecuteBillQueryAsync(param.ToJson(), cts.Token);
            if (page is null || page.Count == 0)
            {
                break;
            }
            total += page.Count;
            foreach (List<object> row in page)
            {
                Console.WriteLine(string.Join(" | ", row));
            }
            if (page.Count < param.Limit)
            {
                break;
            }
            startRow += page.Count;
        }
        Console.WriteLine($"共查询到 {total} 行。");
    }
    catch (Exception ex)
    {
        PrintError("示例 1", ex);
    }

    // ---------- 示例 2：InvokeMode.Query 服务端异步查询 ----------
    Console.WriteLine();
    Console.WriteLine("=== 示例 2：InvokeMode.Query 服务端异步查询 ===");
    try
    {
        param.StartRow = 0;
        param.Limit = 2000;
        List<List<object>>? rows = await api.ExecuteJsonAsync<List<List<object>>>(
            "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.ExecuteBillQuery",
            new object[] { param.ToJson() },
            failcallback: null,
            timeout: 300,
            type: InvokeMode.Query,
            ct: cts.Token);
        Console.WriteLine(rows is null ? "无返回数据。" : $"Query 模式返回 {rows.Count} 行。");
        if (rows is not null)
        {
            foreach (List<object> row in rows)
            {
                Console.WriteLine(string.Join(" | ", row));
            }
        }
    }
    catch (Exception ex)
    {
        PrintError("示例 2", ex);
    }
}
finally
{
    try
    {
        await api.LogoutAsync(cts.Token);
    }
    catch
    {
        // 示例程序退出时忽略登出异常
    }
}

return 0;

static bool IsLoginSuccess(string? text)
{
    if (string.IsNullOrWhiteSpace(text))
    {
        return false;
    }
    try
    {
        using JsonDocument document = JsonDocument.Parse(text);
        if (document.RootElement.TryGetProperty("LoginResultType", out JsonElement value))
        {
            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number))
            {
                return number == 1;
            }
            if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out int parsed))
            {
                return parsed == 1;
            }
        }
    }
    catch (JsonException)
    {
    }
    return false;
}

static void PrintError(string title, Exception ex)
{
    switch (ex)
    {
        case ServiceException sex:
            Console.WriteLine($"{title} 业务失败：{sex.Message}（ErrorCode={sex.ErrorCode}, HttpCode={sex.GetHttpCode()}）");
            break;
        case TimeoutException:
            Console.WriteLine($"{title} 请求超时：{ex.Message}");
            break;
        case OperationCanceledException:
            Console.WriteLine($"{title} 请求已取消：{ex.Message}");
            break;
        default:
            Console.WriteLine($"{title} 异常：{ex.Message}");
            break;
    }
}

static void PrintSetupHint(string configPath)
{
    Console.WriteLine("未找到有效的配置文件，请先完成配置：");
    Console.WriteLine("1. 复制 examples/KingdeeQueryDemo/appsettings.example.json 为 appsettings.json；");
    Console.WriteLine("2. 填写真实的服务地址、AppID、AppSecret、账套 ID、集成用户等信息；");
    Console.WriteLine("3. 将 appsettings.json 放到程序运行目录，或作为命令行参数传入路径。");
    Console.WriteLine($"当前期望的配置文件路径：{configPath}");
}
