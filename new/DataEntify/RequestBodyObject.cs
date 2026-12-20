namespace Kingdee.CDP.WebApi.SDK.DataEntify;

public class RequestBodyObject : BaseEntify
{
    public object[]? parameters { get; set; }

    public string beginmethod { get; set; }

    public string querymethod { get; set; }

    public RequestBodyObject()
    {
        beginmethod = "BeginQueryImpl";
        querymethod = "QueryAsyncResult";
    }

    public RequestBodyObject(object[] parameters)
        : this()
    {
        this.parameters = parameters;
    }
}
