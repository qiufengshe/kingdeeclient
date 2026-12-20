using System;

namespace Kingdee.CDP.WebApi.SDK;

public class ApiException : ApplicationException
{
    public int HttpCode { get; set; }

    public ApiException(Exception ex)
        : base(ex.Message, ex)
    {
    }

    public ApiException(string description)
        : base(description)
    {
    }

    public ApiException(int httpcode, string description)
        : this(description)
    {
        HttpCode = httpcode;
    }
}
