using System.Collections.Generic;
using System.Text.Json;

namespace Kingdee.CDP.WebApi.SDK;

public class AsyncResult<T>
{
    public bool Successful { get; internal set; }

    public T? ReturnValue { get; set; }

    public ServiceException? Exception { get; internal set; }

    internal AsyncResult()
    {
    }

    internal static AsyncResult<T> CreateUnsuccess(ServiceException ex)
    {
        return new AsyncResult<T>
        {
            Successful = false,
            ReturnValue = default,
            Exception = ex,
        };
    }

    internal static AsyncResult<T> CreateSuccess(T result)
    {
        return new AsyncResult<T>
        {
            Successful = true,
            ReturnValue = result,
            Exception = null,
        };
    }

    internal void ThrowEx()
    {
        if (Exception is not null && !Exception.Handled)
        {
            throw Exception;
        }
    }

    internal AsyncResult<List<To>> ToList<To>()
    {
        var result = new AsyncResult<List<To>>
        {
            Successful = Successful,
            Exception = Exception,
        };
        if (Successful)
        {
            if (typeof(T) == typeof(string))
            {
                string text = ReturnValue?.ToString() ?? "[]";
                result.ReturnValue = JsonSerializer.Deserialize<List<To>>(text, JsonConfig.Options) ?? new List<To>();
            }
            else
            {
                result.ReturnValue = (List<To>)(object)ReturnValue!;
            }
        }
        return result;
    }

    internal AsyncResult<To> Cast<To>()
    {
        var result = new AsyncResult<To>
        {
            Successful = Successful,
            Exception = Exception,
        };
        if (!Successful)
        {
            return result;
        }
        if (typeof(T) == typeof(string))
        {
            string text = ReturnValue?.ToString() ?? string.Empty;
            if (string.IsNullOrEmpty(text))
            {
                result.ReturnValue = default;
            }
            else
            {
                result.ReturnValue = JsonObject.Deserialize<To>(text);
            }
        }
        else
        {
            result.ReturnValue = ReturnValue is null ? default : (To)(object)ReturnValue;
        }
        return result;
    }
}
