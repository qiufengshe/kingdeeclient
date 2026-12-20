using System;
using System.Collections;

namespace Kingdee.CDP.WebApi.SDK;

public class ExceptionWrapper
{
	public bool IsEmpty
	{
		get
		{
			if (string.IsNullOrEmpty(HelpLink) && string.IsNullOrEmpty(Message) && string.IsNullOrEmpty(Message) && string.IsNullOrEmpty(Source) && string.IsNullOrEmpty(StackTrace) && string.IsNullOrEmpty(ExceptionType))
			{
				if (InnerException != null)
				{
					return InnerException.IsEmpty;
				}
				return true;
			}
			return false;
		}
	}

	public IDictionary Data { get; private set; }

	public string HelpLink { get; set; }

	public string Message { get; set; }

	public string Source { get; set; }

	public string StackTrace { get; set; }

	public string TargetSite { get; set; }

	public string ExceptionType { get; set; }

	public ExceptionWrapper InnerException { get; set; }

	public static ExceptionWrapper WrapEx(Exception ex)
	{
		return Wrap(ex);
	}

	private static ExceptionWrapper Wrap(Exception ex)
	{
		ExceptionWrapper exceptionWrapper = new ExceptionWrapper();
		exceptionWrapper.Data = ex.Data;
		exceptionWrapper.Message = ex.Message;
		exceptionWrapper.StackTrace = ex.StackTrace;
		exceptionWrapper.ExceptionType = ex.GetType().AssemblyQualifiedName;
		if (ex.InnerException != null)
		{
			exceptionWrapper.InnerException = Wrap(ex.InnerException);
		}
		return exceptionWrapper;
	}
}
