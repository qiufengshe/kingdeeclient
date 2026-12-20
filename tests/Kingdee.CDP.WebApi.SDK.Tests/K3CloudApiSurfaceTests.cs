using System.Linq;
using System.Reflection;
using Xunit;

namespace Kingdee.CDP.WebApi.SDK.Tests;

public class K3CloudApiSurfaceTests
{
    public static TheoryData<string> Methods => new()
    {
        "Save", "BatchSave", "Audit", "Delete", "UnAudit", "Submit", "View", "ExecuteBillQuery", "BillQuery",
        "Draft", "Allocate", "ExcuteOperation", "FlexSave", "SendMsg", "Push", "GroupSave", "Disassembly",
        "QueryBusinessInfo", "QueryGroupInfo", "WorkflowAudit", "GroupDelete", "SwitchOrg", "CancelAllocate",
        "CancelAssign", "GetSysReportData", "AttachmentUpLoad", "AttachmentDownLoad",
    };

    [Theory]
    [MemberData(nameof(Methods))]
    public void K3CloudApi_ExposesSyncAndAsyncMethod(string methodName)
    {
        var names = typeof(K3CloudApi)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Select(m => m.Name)
            .ToHashSet();
        Assert.Contains(methodName, names);
        Assert.Contains(methodName + "Async", names);
    }
}
