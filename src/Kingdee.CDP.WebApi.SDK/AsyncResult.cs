using System.Collections.Generic;
using System.Linq;

namespace Kingdee.CDP.WebApi.SDK;

public class AsyncResult<T>
{
	public bool Successful { get; internal set; }

	public T ReturnValue { get; set; }

	public ServiceException Exception { get; internal set; }

	internal AsyncResult()
	{
	}

	internal static AsyncResult<T> CreateUnsuccess(ServiceException ex)
	{
		return new AsyncResult<T>
		{
			Successful = false,
			ReturnValue = default(T),
			Exception = ex
		};
	}

	internal static AsyncResult<T> CreateSuccess(T result)
	{
		return new AsyncResult<T>
		{
			Successful = true,
			ReturnValue = result,
			Exception = null
		};
	}

	internal void ThrowEx()
	{
		if (Exception != null && !Exception.Handled)
		{
			throw Exception;
		}
	}

	internal AsyncResult<List<To>> ToList<To>()
	{
		AsyncResult<List<To>> asyncResult = new AsyncResult<List<To>>
		{
			Successful = Successful,
			Exception = Exception
		};
		if (typeof(T) == typeof(string))
		{
			asyncResult.ReturnValue = JsonArray.Parse(ReturnValue.ToString()).ConvertTo<To>().ToList();
		}
		else
		{
			asyncResult.ReturnValue = (List<To>)(object)ReturnValue;
		}
		return asyncResult;
	}

	internal AsyncResult<To> Cast<To>()
	{
		AsyncResult<To> asyncResult = new AsyncResult<To>
		{
			Successful = Successful,
			Exception = Exception
		};
		if (typeof(T) == typeof(string))
		{
			string text = ((ReturnValue == null) ? "" : ReturnValue.ToString());
			if (string.IsNullOrEmpty(text))
			{
				asyncResult.ReturnValue = default(To);
			}
			else
			{
				asyncResult.ReturnValue = JsonObject.Deserialize<To>(text);
			}
		}
		else
		{
			asyncResult.ReturnValue = (To)(object)ReturnValue;
		}
		return asyncResult;
	}
}
