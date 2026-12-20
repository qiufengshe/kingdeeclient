namespace Kingdee.CDP.WebApi.SDK.DataEntify;

public class ApiResultInfo<T> : ApiResultInfo
{
    public T? Result { get; set; }

    public ApiResultInfo()
    {
    }

    public ApiResultInfo(string message, T ret, bool success = true)
        : base(message, success)
    {
        Result = ret;
    }
}

public class ApiResultInfo
{
    public bool Successful { get; set; }

    public string? Message { get; set; }

    public int Progress { get; set; }

    public string? ProgressDesc { get; set; }

    public ApiResultInfo()
    {
    }

    public ApiResultInfo(string message, bool success = true)
    {
        Message = message;
        Successful = success;
    }
}
