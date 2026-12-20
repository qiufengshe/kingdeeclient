using System.Collections.Generic;

namespace Kingdee.CDP.WebApi.SDK.DataEntify;

public class OperateParam : BaseEntify
{
    public string? Ids { get; set; }

    public string? CreateOrgId { get; set; }

    public IList<string>? Numbers { get; set; }

    public string? Id { get; set; }

    public string? Number { get; set; }
}
