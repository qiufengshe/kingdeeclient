using System.Linq;
using System.Reflection;
using Xunit;

namespace Kingdee.CDP.WebApi.SDK.Tests;

public class KingdeeClientSurfaceTests
{
    public static TheoryData<string> Methods =>
    [
        "Save", "BatchSave", "Audit", "Delete", "UnAudit", "Submit", "View", "ExecuteBillQuery", "BillQuery",
        "Draft", "Allocate", "ExcuteOperation", "FlexSave", "SendMsg", "Push", "GroupSave", "Disassembly",
        "QueryBusinessInfo", "QueryGroupInfo", "WorkflowAudit", "GroupDelete", "SwitchOrg", "CancelAllocate",
        "CancelAssign", "GetSysReportData", "AttachmentUpLoad", "AttachmentDownLoad",
    ];

    [Theory]
    [MemberData(nameof(Methods))]
    public void KingdeeClient_ExposesSyncAndAsyncMethod(string methodName)
    {
        var names = typeof(KingdeeClient)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Select(m => m.Name)
            .ToHashSet();
        Assert.Contains(methodName, names);
        Assert.Contains(methodName + "Async", names);
    }
}
