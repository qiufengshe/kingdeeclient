namespace Kingdee.CDP.WebApi.SDK.DataEntify;

public class QueryTaskParam
{
    public string? TaskId { get; set; }

    public bool IsCancelled { get; set; }

    public QueryTaskParam(string taskId, bool isCancelled)
    {
        TaskId = taskId;
        IsCancelled = isCancelled;
    }
}
