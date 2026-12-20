using System.Collections.Generic;

namespace Kingdee.CDP.WebApi.SDK.DataEntify;

public class SaveParamBase : BaseEntify
{
    public virtual int Creator { get; set; }

    public IList<string>? NeedReturnFields { get; set; }

    public IList<string>? NeedUpdateFields { get; set; }

    public bool IsAutoSubmitAndAudit { get; set; }

    public SaveParamBase()
    {
        NeedReturnFields = new List<string>();
        NeedUpdateFields = new List<string>();
        IsAutoSubmitAndAudit = false;
    }
}
