using System;

namespace Kingdee.CDP.WebApi.SDK;

public class ServiceException : Exception
{
    private const int ApiClientErrorCode = -1;
    private readonly int _errorCode;
    private readonly int _httpCode;

    public string? ClassName { get; private set; }

    public string? ExceptionMethod { get; private set; }

    public int ErrorCode => _errorCode;

    public bool Handled { get; set; }

    public ExceptionWrapper? InnerExWrapper { get; set; }

    public ServiceException()
        : this(ApiClientErrorCode, string.Empty)
    {
    }

    public ServiceException(int code, string message, Exception? ex)
        : base(message, ex)
    {
        _errorCode = code;
        _httpCode = 0;
    }

    internal ServiceException(int code, string message, Exception? ex, int httpCode)
        : base(message, ex)
    {
        _errorCode = code;
        _httpCode = httpCode;
    }

    public ServiceException(string message)
        : this(ApiClientErrorCode, message)
    {
    }

    public ServiceException(int code, string message)
        : this(code, message, null)
    {
    }

    public ServiceException(Exception ex)
        : this(ApiClientErrorCode, ex.Message, ex)
    {
    }

    public int GetHttpCode()
    {
        return _httpCode;
    }

    public ExceptionWrapper? GetLastInnerEx()
    {
        if (InnerExWrapper is null)
        {
            return null;
        }
        ExceptionWrapper wrapper = InnerExWrapper;
        while (wrapper.InnerException is not null && !wrapper.InnerException.IsEmpty)
        {
            wrapper = wrapper.InnerException;
        }
        return wrapper;
    }
}
