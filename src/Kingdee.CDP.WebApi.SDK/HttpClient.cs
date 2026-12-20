using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace Kingdee.CDP.WebApi.SDK;

internal class HttpClient
{
	internal class CAuther
	{
		internal string AcctID { get; set; }

		internal string AppID { get; set; }

		internal string AppSec { get; set; }

		internal string UserName { get; set; }

		internal int Lcid { get; set; }

		internal string OrgNum { get; set; }

		internal string SID { get; set; }
	}

	private class RequestState
	{
		public Action SentCallback { get; private set; }

		public ApiRequest Request { get; private set; }

		public Action<AsyncResult<string>> Callback { get; private set; }

		public RequestState(ApiRequest request, Action<AsyncResult<string>> callback, Action aftersent)
		{
			Request = request;
			Callback = callback;
			SentCallback = aftersent;
		}

		internal void EndSendRequest(IAsyncResult ar)
		{
			using Stream stream = Request.HttpRequest.EndGetRequestStream(ar);
			byte[] bytes = Request.Encoder.GetBytes(Request.ToJsonString());
			stream.Write(bytes, 0, bytes.Length);
			stream.Flush();
		}
	}

	private CAuther Auther;

	internal void InitAuthInfo(string acctID, string appID, string appSec, string userName, int lcid = 2052, string orgNum = null)
	{
		Auther = new CAuther
		{
			AcctID = acctID,
			AppID = appID,
			AppSec = appSec,
			UserName = userName,
			Lcid = lcid,
			OrgNum = orgNum
		};
	}

	private void SetAuth(ApiRequest request)
	{
		if (Auther != null)
		{
			string xApiClientID = "";
			string xApiSec = "";
			int num = Auther.AppID.IndexOf("_");
			if (num > -1)
			{
				xApiClientID = Auther.AppID.Substring(0, num);
				xApiSec = EnDecode.DecryptAppSecret(Auther.AppID.Substring(num + 1));
			}
			request.AuthInfor = new HeaderContainer
			{
				XApiClientID = xApiClientID,
				XApiSec = xApiSec,
				XKDAppKey = Auther.AppID,
				XKDAppSec = Auther.AppSec,
				XKDAcctID = Auther.AcctID,
				XKDLCID = Auther.Lcid.ToString(),
				XKDUserName = Auther.UserName,
				XKDOrgNum = Auther.OrgNum,
				SID = Auther.SID
			};
		}
	}

	private void FillCookieOrHeader(HttpWebResponse repo)
	{
		if ((repo.StatusCode == HttpStatusCode.OK || repo.StatusCode == HttpStatusCode.PartialContent) && repo.Headers.AllKeys.Contains("kdservice-sessionid") && Auther != null)
		{
			Auther.SID = repo.Headers["kdservice-sessionid"];
		}
	}

	public string Send(ApiRequest request)
	{
		SetAuth(request);
		using (Stream stream = request.HttpRequest.GetRequestStream())
		{
			byte[] bytes = request.Encoder.GetBytes(request.ToJsonString());
			stream.Write(bytes, 0, bytes.Length);
			stream.Flush();
		}
		try
		{
			using HttpWebResponse httpWebResponse = (HttpWebResponse)request.HttpRequest.GetResponse();
			FillCookieOrHeader(httpWebResponse);
			using Stream stream2 = httpWebResponse.GetResponseStream();
			using StreamReader streamReader = new StreamReader(stream2);
			return ValidateResult(streamReader.ReadToEnd());
		}
		catch (WebException ex)
		{
			using StreamReader streamReader2 = new StreamReader(((HttpWebResponse)ex.Response).GetResponseStream(), Encoding.UTF8);
			throw new Exception(streamReader2.ReadToEnd(), ex);
		}
	}

	public void SendAysnc(ApiRequest request, Action<AsyncResult<string>> callback, Action aftersent = null)
	{
		lock (this)
		{
			RequestState state = new RequestState(request, callback, aftersent);
			HttpWebRequest httpRequest = request.HttpRequest;
			SetAuth(request);
			httpRequest.BeginGetRequestStream(BeginGetRequestCallback, state);
		}
	}

	private void BeginGetRequestCallback(IAsyncResult ar)
	{
		RequestState reqs = (RequestState)ar.AsyncState;
		SafeDo(reqs, delegate
		{
			reqs.EndSendRequest(ar);
			if (reqs.SentCallback != null)
			{
				reqs.SentCallback();
			}
			reqs.Request.HttpRequest.BeginGetResponse(GetResponseCallback, ar.AsyncState);
		});
	}

	private void GetResponseCallback(IAsyncResult ar)
	{
		RequestState reqs = (RequestState)ar.AsyncState;
		SafeDo(reqs, delegate
		{
			Action<AsyncResult<string>> callback = reqs.Callback;
			using HttpWebResponse httpWebResponse = (HttpWebResponse)((RequestState)ar.AsyncState).Request.HttpRequest.EndGetResponse(ar);
			if (httpWebResponse.StatusCode == HttpStatusCode.OK)
			{
				FillCookieOrHeader(httpWebResponse);
				using Stream stream = httpWebResponse.GetResponseStream();
				using StreamReader streamReader = new StreamReader(stream, reqs.Request.Encoder);
				string result = ValidateResult(streamReader.ReadToEnd());
				callback(AsyncResult<string>.CreateSuccess(result));
				return;
			}
			ServiceException ex = new ServiceException((int)httpWebResponse.StatusCode, httpWebResponse.StatusDescription);
			callback(AsyncResult<string>.CreateUnsuccess(ex));
		});
	}

	private static string ValidateResult(string responseText)
	{
		if (responseText.StartsWith("response_error:"))
		{
			string text = responseText.TrimStart("response_error:".ToCharArray());
			if (text == null || text == "")
			{
				throw new ServiceException("返回的异常信息为空");
			}
			text = text.Replace("\"", "");
			throw new ServiceException(text);
		}
		return responseText;
	}

	private void SafeDo(RequestState reqs, Action action)
	{
		try
		{
			action();
		}
		catch (ServiceException ex)
		{
			reqs.Callback(AsyncResult<string>.CreateUnsuccess(ex));
		}
		catch (Exception ex2)
		{
			reqs.Callback(AsyncResult<string>.CreateUnsuccess(new ServiceException(ex2)));
		}
	}

	private void RequestTimeout(object state, bool timedOut)
	{
		if (timedOut)
		{
			((WebRequest)state).Abort();
		}
	}
}
