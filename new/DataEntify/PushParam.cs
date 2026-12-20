using System.Collections.Generic;

namespace Kingdee.CDP.WebApi.SDK.DataEntify;

public class PushParam : BaseEntify
{
    public string? Ids { get; set; }

    public IList<string>? Numbers { get; set; }

    public string? RuleId { get; set; }

    public string? TargetFormId { get; set; }

    public string? TargetBillTypeId { get; set; }

    public int TargetOrgId { get; set; }

    public bool IsEnableDefaultRule { get; set; }

    public bool IsDraftWhenSaveFail { get; set; }
}
