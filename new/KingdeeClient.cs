using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Kingdee.CDP.WebApi.SDK;

public class KingdeeClient : ApiClient
{
    private const string ServiceName = "Kingdee.BOS.WebApi.ServicesStub.DynamicFormService.";

    public KingdeeClient()
    {
    }

    public KingdeeClient(string serverUrl)
        : base(serverUrl)
    {
    }

    public KingdeeClient(string serverUrl, int timeout)
        : base(serverUrl, timeout)
    {
    }

    public KingdeeClient(HttpMessageHandler httpMessageHandler, string? serverUrl)
        : base(httpMessageHandler, serverUrl)
    {
    }

    public KingdeeClient(IHttpClientFactory httpClientFactory, string? serverUrl = null, string? httpClientName = null)
        : base(httpClientFactory, serverUrl, httpClientName)
    {
    }

    // ---------- 保存 / 批保存 ----------

    public string? Save(string formid, string data)
        => Execute<string>(ServiceName + "Save", [formid, data]);

    public Task<string?> SaveAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Save", [formid, data], ct: ct);

    public string? BatchSave(string formid, string data)
        => Execute<string>(ServiceName + "BatchSave", [formid, data]);

    public Task<string?> BatchSaveAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "BatchSave", [formid, data], ct: ct);

    // ---------- 审核 / 反审核 / 删除 / 提交 ----------

    public string? Audit(string formid, string data)
        => Execute<string>(ServiceName + "Audit", [formid, data]);

    public Task<string?> AuditAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Audit", [formid, data], ct: ct);

    public string? Delete(string formid, string data)
        => Execute<string>(ServiceName + "Delete", [formid, data]);

    public Task<string?> DeleteAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Delete", [formid, data], ct: ct);

    public string? UnAudit(string formid, string data)
        => Execute<string>(ServiceName + "UnAudit", [formid, data]);

    public Task<string?> UnAuditAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "UnAudit", [formid, data], ct: ct);

    public string? Submit(string formid, string data)
        => Execute<string>(ServiceName + "Submit", [formid, data]);

    public Task<string?> SubmitAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Submit", [formid, data], ct: ct);

    // ---------- 查看 / 查询 ----------

    public string? View(string formid, string data)
        => Execute<string>(ServiceName + "View", [formid, data]);

    public Task<string?> ViewAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "View", [formid, data], ct: ct);

    public List<List<object>>? ExecuteBillQuery(string data)
        => Execute<List<List<object>>>(ServiceName + "ExecuteBillQuery", [data]);

    public Task<List<List<object>>?> ExecuteBillQueryAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<List<List<object>>>(ServiceName + "ExecuteBillQuery", [data], ct: ct);

    public string? BillQuery(string data)
        => Execute<string>(ServiceName + "BillQuery", [data]);

    public Task<string?> BillQueryAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "BillQuery", [data], ct: ct);

    // ---------- 暂存 / 分配 / 其他操作 ----------

    public string? Draft(string formid, string data)
        => Execute<string>(ServiceName + "Draft", [formid, data]);

    public Task<string?> DraftAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Draft", [formid, data], ct: ct);

    public string? Allocate(string formid, string data)
        => Execute<string>(ServiceName + "Allocate", [formid, data]);

    public Task<string?> AllocateAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Allocate", [formid, data], ct: ct);

    public string? ExcuteOperation(string formid, string opNumber, string data)
        => Execute<string>(ServiceName + "ExcuteOperation", [formid, opNumber, data]);

    public Task<string?> ExcuteOperationAsync(string formid, string opNumber, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "ExcuteOperation", [formid, opNumber, data], ct: ct);

    public string? FlexSave(string formid, string data)
        => Execute<string>(ServiceName + "FlexSave", [formid, data]);

    public Task<string?> FlexSaveAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "FlexSave", [formid, data], ct: ct);

    public string? SendMsg(string data)
        => Execute<string>(ServiceName + "SendMsg", [data]);

    public Task<string?> SendMsgAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "SendMsg", [data], ct: ct);

    public string? Push(string formid, string data)
        => Execute<string>(ServiceName + "Push", [formid, data]);

    public Task<string?> PushAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Push", [formid, data], ct: ct);

    public string? GroupSave(string formid, string data)
        => Execute<string>(ServiceName + "GroupSave", [formid, data]);

    public Task<string?> GroupSaveAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "GroupSave", [formid, data], ct: ct);

    public string? Disassembly(string formid, string data)
        => Execute<string>(ServiceName + "Disassembly", [formid, data]);

    public Task<string?> DisassemblyAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Disassembly", [formid, data], ct: ct);

    public string? QueryBusinessInfo(string data)
        => Execute<string>(ServiceName + "QueryBusinessInfo", [data]);

    public Task<string?> QueryBusinessInfoAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "QueryBusinessInfo", [data], ct: ct);

    public string? QueryGroupInfo(string data)
        => Execute<string>(ServiceName + "QueryGroupInfo", [data]);

    public Task<string?> QueryGroupInfoAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "QueryGroupInfo", [data], ct: ct);

    public string? WorkflowAudit(string data)
        => Execute<string>(ServiceName + "WorkflowAudit", [data]);

    public Task<string?> WorkflowAuditAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "WorkflowAudit", [data], ct: ct);

    public string? GroupDelete(string data)
        => Execute<string>(ServiceName + "GroupDelete", [data]);

    public Task<string?> GroupDeleteAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "GroupDelete", [data], ct: ct);

    public string? SwitchOrg(string data)
        => Execute<string>(ServiceName + "SwitchOrg", [data]);

    public Task<string?> SwitchOrgAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "SwitchOrg", [data], ct: ct);

    public string? CancelAllocate(string formid, string data)
        => Execute<string>(ServiceName + "CancelAllocate", [formid, data]);

    public Task<string?> CancelAllocateAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "CancelAllocate", [formid, data], ct: ct);

    public string? CancelAssign(string formid, string data)
        => Execute<string>(ServiceName + "CancelAssign", [formid, data]);

    public Task<string?> CancelAssignAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "CancelAssign", [formid, data], ct: ct);

    public string? GetSysReportData(string formid, string data)
        => Execute<string>(ServiceName + "GetSysReportData", [formid, data]);

    public Task<string?> GetSysReportDataAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "GetSysReportData", [formid, data], ct: ct);

    public string? AttachmentUpLoad(string data)
        => Execute<string>(ServiceName + "AttachmentUpLoad", [data]);

    public Task<string?> AttachmentUpLoadAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "AttachmentUpLoad", [data], ct: ct);

    public string? AttachmentDownLoad(string data)
        => Execute<string>(ServiceName + "AttachmentDownLoad", [data]);

    public Task<string?> AttachmentDownLoadAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "AttachmentDownLoad", [data], ct: ct);
}
