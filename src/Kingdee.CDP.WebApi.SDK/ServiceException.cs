using System;
using System.Collections;
using System.Runtime.Serialization;
using System.Web;

namespace Kingdee.CDP.WebApi.SDK;

public class ServiceException : HttpException, ISerializable
{
	private static int apiClientErrorCode = -1;

	private int errorCode;

	private string message;

	private string stackTrace;

	private IDictionary data;

	private int _httpCode;

	public string ClassName { get; private set; }

	public string ExceptionMethod { get; private set; }

	public override int ErrorCode => errorCode;

	public override string HelpLink { get; set; }

	public override string Message => message;

	public override string Source { get; set; }

	public override string StackTrace => stackTrace;

	public override IDictionary Data => data;

	public bool Handled { get; set; }

	public ExceptionWrapper InnerExWrapper { get; set; }

	public ServiceException()
	{
	}

	public ServiceException(int code, string message, Exception ex)
		: base(code, message, ex)
	{
		errorCode = code;
		this.message = message;
	}

	public ServiceException(string message)
		: this(apiClientErrorCode, message)
	{
	}

	public ServiceException(int code, string message)
		: this(code, message, null)
	{
	}

	public ServiceException(Exception ex)
		: this(apiClientErrorCode, ex.Message, ex)
	{
	}

	private ServiceException(SerializationInfo info, StreamingContext context)
	{
		InnerExWrapper = info.GetValue("InnerExWrapper", typeof(ExceptionWrapper)) as ExceptionWrapper;
		_httpCode = info.GetInt32("_httpCode");
		errorCode = info.GetInt32("HResult");
		HelpLink = info.GetString("HelpURL");
		ClassName = info.GetString("ClassName");
		ExceptionMethod = info.GetString("ExceptionMethod");
		message = info.GetString("Message");
		Source = info.GetString("Source");
		stackTrace = info.GetString("StackTraceString");
		try
		{
			info.GetValue("Data", typeof(IDictionary));
		}
		catch
		{
		}
	}

	public new int GetHttpCode()
	{
		return _httpCode;
	}

	public ExceptionWrapper GetLastInnerEx()
	{
		if (InnerExWrapper == null)
		{
			return null;
		}
		ExceptionWrapper exceptionWrapper = InnerExWrapper;
		while (exceptionWrapper.InnerException != null && !exceptionWrapper.InnerException.IsEmpty)
		{
			exceptionWrapper = exceptionWrapper.InnerException;
		}
		return exceptionWrapper;
	}
}
