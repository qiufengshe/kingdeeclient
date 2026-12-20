using System.Collections.Generic;

namespace Kingdee.CDP.WebApi.SDK.DataEntify;

public class QueryResultInfo : ApiResultInfo
{
    public string? TaskId { get; set; }

    public int Status { get; set; }

    public object? Result { get; set; }

    public bool Cancelled { get; set; }

    public bool IsFaulted { get; set; }

    public ServiceException? FaultedException { get; set; }

    public List<ProgressInfo>? ProgressInfos { get; set; }
}
