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
        => Execute<string>(ServiceName + "Save", new object[] { formid, data });

    public Task<string?> SaveAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Save", new object[] { formid, data }, ct: ct);

    public string? BatchSave(string formid, string data)
        => Execute<string>(ServiceName + "BatchSave", new object[] { formid, data });

    public Task<string?> BatchSaveAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "BatchSave", new object[] { formid, data }, ct: ct);

    // ---------- 审核 / 反审核 / 删除 / 提交 ----------

    public string? Audit(string formid, string data)
        => Execute<string>(ServiceName + "Audit", new object[] { formid, data });

    public Task<string?> AuditAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Audit", new object[] { formid, data }, ct: ct);

    public string? Delete(string formid, string data)
        => Execute<string>(ServiceName + "Delete", new object[] { formid, data });

    public Task<string?> DeleteAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Delete", new object[] { formid, data }, ct: ct);

    public string? UnAudit(string formid, string data)
        => Execute<string>(ServiceName + "UnAudit", new object[] { formid, data });

    public Task<string?> UnAuditAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "UnAudit", new object[] { formid, data }, ct: ct);

    public string? Submit(string formid, string data)
        => Execute<string>(ServiceName + "Submit", new object[] { formid, data });

    public Task<string?> SubmitAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Submit", new object[] { formid, data }, ct: ct);

    // ---------- 查看 / 查询 ----------

    public string? View(string formid, string data)
        => Execute<string>(ServiceName + "View", new object[] { formid, data });

    public Task<string?> ViewAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "View", new object[] { formid, data }, ct: ct);

    public List<List<object>>? ExecuteBillQuery(string data)
        => Execute<List<List<object>>>(ServiceName + "ExecuteBillQuery", new object[] { data });

    public Task<List<List<object>>?> ExecuteBillQueryAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<List<List<object>>>(ServiceName + "ExecuteBillQuery", new object[] { data }, ct: ct);

    public string? BillQuery(string data)
        => Execute<string>(ServiceName + "BillQuery", new object[] { data });

    public Task<string?> BillQueryAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "BillQuery", new object[] { data }, ct: ct);

    // ---------- 暂存 / 分配 / 其他操作 ----------

    public string? Draft(string formid, string data)
        => Execute<string>(ServiceName + "Draft", new object[] { formid, data });

    public Task<string?> DraftAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Draft", new object[] { formid, data }, ct: ct);

    public string? Allocate(string formid, string data)
        => Execute<string>(ServiceName + "Allocate", new object[] { formid, data });

    public Task<string?> AllocateAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Allocate", new object[] { formid, data }, ct: ct);

    public string? ExcuteOperation(string formid, string opNumber, string data)
        => Execute<string>(ServiceName + "ExcuteOperation", new object[] { formid, opNumber, data });

    public Task<string?> ExcuteOperationAsync(string formid, string opNumber, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "ExcuteOperation", new object[] { formid, opNumber, data }, ct: ct);

    public string? FlexSave(string formid, string data)
        => Execute<string>(ServiceName + "FlexSave", new object[] { formid, data });

    public Task<string?> FlexSaveAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "FlexSave", new object[] { formid, data }, ct: ct);

    public string? SendMsg(string data)
        => Execute<string>(ServiceName + "SendMsg", new object[] { data });

    public Task<string?> SendMsgAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "SendMsg", new object[] { data }, ct: ct);

    public string? Push(string formid, string data)
        => Execute<string>(ServiceName + "Push", new object[] { formid, data });

    public Task<string?> PushAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Push", new object[] { formid, data }, ct: ct);

    public string? GroupSave(string formid, string data)
        => Execute<string>(ServiceName + "GroupSave", new object[] { formid, data });

    public Task<string?> GroupSaveAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "GroupSave", new object[] { formid, data }, ct: ct);

    public string? Disassembly(string formid, string data)
        => Execute<string>(ServiceName + "Disassembly", new object[] { formid, data });

    public Task<string?> DisassemblyAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "Disassembly", new object[] { formid, data }, ct: ct);

    public string? QueryBusinessInfo(string data)
        => Execute<string>(ServiceName + "QueryBusinessInfo", new object[] { data });

    public Task<string?> QueryBusinessInfoAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "QueryBusinessInfo", new object[] { data }, ct: ct);

    public string? QueryGroupInfo(string data)
        => Execute<string>(ServiceName + "QueryGroupInfo", new object[] { data });

    public Task<string?> QueryGroupInfoAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "QueryGroupInfo", new object[] { data }, ct: ct);

    public string? WorkflowAudit(string data)
        => Execute<string>(ServiceName + "WorkflowAudit", new object[] { data });

    public Task<string?> WorkflowAuditAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "WorkflowAudit", new object[] { data }, ct: ct);

    public string? GroupDelete(string data)
        => Execute<string>(ServiceName + "GroupDelete", new object[] { data });

    public Task<string?> GroupDeleteAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "GroupDelete", new object[] { data }, ct: ct);

    public string? SwitchOrg(string data)
        => Execute<string>(ServiceName + "SwitchOrg", new object[] { data });

    public Task<string?> SwitchOrgAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "SwitchOrg", new object[] { data }, ct: ct);

    public string? CancelAllocate(string formid, string data)
        => Execute<string>(ServiceName + "CancelAllocate", new object[] { formid, data });

    public Task<string?> CancelAllocateAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "CancelAllocate", new object[] { formid, data }, ct: ct);

    public string? CancelAssign(string formid, string data)
        => Execute<string>(ServiceName + "CancelAssign", new object[] { formid, data });

    public Task<string?> CancelAssignAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "CancelAssign", new object[] { formid, data }, ct: ct);

    public string? GetSysReportData(string formid, string data)
        => Execute<string>(ServiceName + "GetSysReportData", new object[] { formid, data });

    public Task<string?> GetSysReportDataAsync(string formid, string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "GetSysReportData", new object[] { formid, data }, ct: ct);

    public string? AttachmentUpLoad(string data)
        => Execute<string>(ServiceName + "AttachmentUpLoad", new object[] { data });

    public Task<string?> AttachmentUpLoadAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "AttachmentUpLoad", new object[] { data }, ct: ct);

    public string? AttachmentDownLoad(string data)
        => Execute<string>(ServiceName + "AttachmentDownLoad", new object[] { data });

    public Task<string?> AttachmentDownLoadAsync(string data, CancellationToken ct = default)
        => ExecuteAsync<string>(ServiceName + "AttachmentDownLoad", new object[] { data }, ct: ct);
}
