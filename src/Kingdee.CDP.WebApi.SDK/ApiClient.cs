using System;
using System.Configuration;
using System.Net;
using System.Text;
using System.Threading;
using Kingdee.CDP.WebApi.SDK.DataEntify;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Kingdee.CDP.WebApi.SDK;

public class ApiClient
{
	private HttpClient httpClient;

	private string serverUrl;

	private FailCallbackHandler defaultFailCallback;

	private CookieContainer CookiesContainer;

	private Encoding Encoder;

	private const string X_KDApi_ServerUrl = "X-KDApi-ServerUrl";

	private const string X_KDApi_TimeOut = "X-KDApi-TimeOut";

	private const string AuthServiceName = "Kingdee.BOS.WebApi.ServicesStub.AuthService.";

	private int m_defaultTimeout;

	protected int DefaultTimeout
	{
		get
		{
			if (m_defaultTimeout != 0)
			{
				return m_defaultTimeout;
			}
			string text = ConfigurationManager.AppSettings.Get("X-KDApi-TimeOut");
			if (!string.IsNullOrWhiteSpace(text))
			{
				m_defaultTimeout = int.Parse(text) * 1000;
			}
			else
			{
				m_defaultTimeout = 300000;
			}
			return m_defaultTimeout;
		}
		private set
		{
			m_defaultTimeout = value;
		}
	}

	protected string GetServerUrl()
	{
		string text = ConfigurationManager.AppSettings.Get("X-KDApi-ServerUrl");
		if (text != null)
		{
			if (!text.EndsWith("/"))
			{
				return text + "/";
			}
			return text;
		}
		return "https://api.kingdee.com/galaxyapi/";
	}

	public ApiClient()
		: this(null)
	{
	}

	public ApiClient(string serverUrl)
	{
		if (string.IsNullOrWhiteSpace(serverUrl))
		{
			serverUrl = GetServerUrl();
		}
		Encoder = new UTF8Encoding();
		this.serverUrl = serverUrl;
		CookiesContainer = new CookieContainer();
		httpClient = new HttpClient();
		LoadConfig(httpClient);
	}

	public ApiClient(string serverUrl, int timeout)
		: this(serverUrl)
	{
		m_defaultTimeout = timeout * 1000;
	}

	public ApiClient(string serverUrl, FailCallbackHandler defaultfailcallback)
		: this(serverUrl)
	{
		defaultFailCallback = defaultfailcallback;
	}

	public ApiClient(string serverUrl, FailCallbackHandler defaultfailcallback, int timeout)
		: this(serverUrl, defaultfailcallback)
	{
		m_defaultTimeout = timeout * 1000;
	}

	private void LoadConfig(HttpClient client)
	{
		string text = ConfigurationManager.AppSettings.Get("X-KDApi-AppID");
		StringBuilder stringBuilder = new StringBuilder();
		if (!string.IsNullOrWhiteSpace(text))
		{
			string text2 = ConfigurationManager.AppSettings.Get("X-KDApi-AppSec");
			string text3 = ConfigurationManager.AppSettings.Get("X-KDApi-UserName");
			string text4 = ConfigurationManager.AppSettings.Get("X-KDApi-AcctID");
			string text5 = ConfigurationManager.AppSettings.Get("X-KDApi-LCID");
			string orgNum = ConfigurationManager.AppSettings.Get("X-KDApi-OrgNum");
			if (string.IsNullOrWhiteSpace(text2))
			{
				stringBuilder.AppendLine("X-KDApi-AppSec is required for ApiClient!");
			}
			if (string.IsNullOrWhiteSpace(text3))
			{
				stringBuilder.AppendLine("X-KDApi-UserName is required for ApiClient!");
			}
			if (string.IsNullOrWhiteSpace(text4))
			{
				stringBuilder.AppendLine("X-KDApi-AcctID is required for ApiClient!");
			}
			if (string.IsNullOrWhiteSpace(text5))
			{
				text5 = "2052";
			}
			if (stringBuilder.Length != 0)
			{
				throw new ArgumentException(stringBuilder.ToString());
			}
			client.InitAuthInfo(text4, text, text2, text3, int.Parse(text5), orgNum);
		}
	}

	public void InitClient(string acctID, string appID, string appSec, string userName, int lcid = 2052, string orgNum = null, string serverUrl = null)
	{
		if (!string.IsNullOrWhiteSpace(serverUrl))
		{
			this.serverUrl = serverUrl;
		}
		httpClient.InitAuthInfo(acctID, appID, appSec, userName, lcid, orgNum);
	}

	public bool Logout()
	{
		return Execute<bool>("Kingdee.BOS.WebApi.ServicesStub.AuthService.Logout", null);
	}

	public bool Login(string dbId, string userName, string password, int lcid)
	{
		object[] parameters = new object[4]
		{
			dbId,
			EnDecode.Encode(userName),
			EnDecode.Encode(password),
			lcid
		};
		if (JObject.Parse(Execute<string>("Kingdee.BOS.WebApi.ServicesStub.AuthService.ValidateUserEnDeCode", parameters))["LoginResultType"].Value<int>() == 1)
		{
			return true;
		}
		return false;
	}

	public string ValidateLogin(string dbId, string userName, string password, int lcid)
	{
		object[] parameters = new object[4]
		{
			dbId,
			EnDecode.Encode(userName),
			EnDecode.Encode(password),
			lcid
		};
		return Execute<string>("Kingdee.BOS.WebApi.ServicesStub.AuthService.ValidateUserEnDeCode", parameters);
	}

	public string LoginByAppSecret(string dbId, string userName, string appId, string appSecret, int lcid)
	{
		object[] parameters = new object[5] { dbId, userName, appId, appSecret, lcid };
		return Execute<string>("Kingdee.BOS.WebApi.ServicesStub.AuthService.LoginByAppSecret", parameters);
	}

	public string LoginBySign(string dbId, string userName, string appId, long timestamp, string sign, int lcid)
	{
		object[] parameters = new object[6] { dbId, userName, appId, timestamp, sign, lcid };
		return Execute<string>("Kingdee.BOS.WebApi.ServicesStub.AuthService.LoginBySign", parameters);
	}

	public string LoginBySimplePassport(string passportForBase64, int lcid = 2052)
	{
		object[] parameters = new object[2] { passportForBase64, lcid };
		return Execute<string>("Kingdee.BOS.WebApi.ServicesStub.AuthService.LoginBySimplePassport", parameters);
	}

	public string LoginByMobileCard(string passportForBase64, string customizationParameter, int lcid = 2052)
	{
		object[] parameters = new object[3] { passportForBase64, customizationParameter, lcid };
		return Execute<string>("Kingdee.BOS.WebApi.ServicesStub.AuthService.LoginByMobileCard", parameters);
	}

	public string LoginByRSAAuth(string json)
	{
		object[] parameters = new object[1] { json };
		return Execute<string>("Kingdee.BOS.WebApi.ServicesStub.AuthService.LoginByRSAAuth", parameters);
	}

	public ApiRequest CreateAsyncRequest(string servicename, object[] parameters = null)
	{
		return new ApiServiceRequest(serverUrl, async: true, Encoder, CookiesContainer, servicename, parameters);
	}

	public ApiRequest CreateRequest(string servicename, object[] parameters = null)
	{
		return new ApiServiceRequest(serverUrl, async: false, Encoder, CookiesContainer, servicename, parameters);
	}

	public ApiQueryServiceRequest CreateQueryRequest(string servicename, object[] parameters = null)
	{
		return new ApiQueryServiceRequest(serverUrl, async: false, Encoder, CookiesContainer, servicename, parameters);
	}

	public ApiRequest CreateProgressQuery(string reqId)
	{
		return new ApiProgressRequest(serverUrl, async: false, Encoder, CookiesContainer, reqId);
	}

	public T Execute<T>(string servicename, object[] parameters = null)
	{
		return Execute<T>(servicename, parameters, null, DefaultTimeout);
	}

	public T Execute<T>(string servicename, object[] parameters = null, FailCallbackHandler failcallback = null, int timeout = 300)
	{
		ApiRequest apiRequest = CreateRequest(servicename, parameters);
		apiRequest.HttpRequest.Timeout = timeout * 1000;
		return Call<T>(apiRequest, failcallback);
	}

	public T ExecuteJson<T>(string serviceName, object[] parameters = null, InvokeMode type = InvokeMode.Syn)
	{
		return ExecuteJson<T>(serviceName, parameters, null, DefaultTimeout, type);
	}

	public T ExecuteJson<T>(string serviceName, object[] parameters = null, FailCallbackHandler failcallback = null, int timeout = 300, InvokeMode type = InvokeMode.Syn)
	{
		switch (type)
		{
		case InvokeMode.Query:
		{
			new RequestBodyObject(parameters);
			ApiQueryServiceRequest request = CreateQueryRequest(serviceName, parameters);
			return ExecuteByQuery<T>(request, failcallback);
		}
		case InvokeMode.Syn:
		{
			ApiRequest apiRequest = CreateRequest(serviceName, parameters);
			apiRequest.HttpRequest.Timeout = timeout * 1000;
			return Call<T>(apiRequest, failcallback);
		}
		default:
			throw new Exception("No support yet,for InvokeMode:" + type);
		}
	}

	private T ExecuteByQuery<T>(ApiQueryServiceRequest request, FailCallbackHandler queryCallback = null)
	{
		int num = request.ServiceName.LastIndexOf(".");
		string servicename = "QueryAsyncResult";
		if (num != -1)
		{
			servicename = string.Format("{0}.{1}", request.ServiceName.Substring(0, num), "QueryAsyncResult");
		}
		T result = default(T);
		try
		{
			QueryResultInfo queryResultInfo = JsonConvert.DeserializeObject<QueryResultInfo>(httpClient.Send(request));
			if (queryResultInfo.Status != 2)
			{
				ApiServiceRequest request2 = new ApiServiceRequest(request.ServerUrl, async: false, Encoder, CookiesContainer, servicename, new object[1]
				{
					new QueryInfo
					{
						TaskId = queryResultInfo.TaskId
					}
				});
				queryResultInfo = InternalExcuteByQuery(request2, queryCallback);
			}
			if (!queryResultInfo.IsFaulted)
			{
				if (queryResultInfo.Result != null)
				{
					result = JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(queryResultInfo.Result));
					return result;
				}
			}
			else
			{
				queryCallback?.Invoke(queryResultInfo.FaultedException);
			}
		}
		catch (Exception ex)
		{
			QueryResultInfo queryResultInfo = new QueryResultInfo
			{
				IsFaulted = true,
				FaultedException = new ServiceException(0, ex.Message, ex),
				Status = 2,
				Message = ex.Message,
				Progress = 100
			};
			queryCallback?.Invoke(queryResultInfo.FaultedException);
		}
		return result;
	}

	private QueryResultInfo InternalExcuteByQuery(ApiServiceRequest request, FailCallbackHandler queryCallback)
	{
		QueryResultInfo queryResultInfo = JsonConvert.DeserializeObject<QueryResultInfo>(httpClient.Send(request));
		if (queryResultInfo.Status != 2)
		{
			Thread.Sleep(1000);
			return InternalExcuteByQuery(request, queryCallback);
		}
		return queryResultInfo;
	}

	public ApiRequest ExecuteAsync<T>(string servicename, Action<T> successCallback, object[] parameters = null, ProgressChangedHandler progressCallback = null, FailCallbackHandler failcallback = null, int timeout = 0, int reportInterval = 5)
	{
		return ExecuteAsyncInternal(servicename, delegate(AsyncResult<T> ret)
		{
			if (ret.Successful)
			{
				successCallback(ret.ReturnValue);
			}
			else
			{
				FailCallbackHandler reallyFailCallback = GetReallyFailCallback(failcallback);
				if (reallyFailCallback != null)
				{
					reallyFailCallback(ret.Exception);
				}
				else
				{
					ret.ThrowEx();
				}
			}
		}, parameters, progressCallback, timeout, reportInterval);
	}

	private ApiRequest ExecuteAsyncInternal<T>(string servicename, Action<AsyncResult<T>> callback, object[] parameters = null, ProgressChangedHandler progressCallback = null, int timeout = 0, int reportInterval = 5)
	{
		ApiRequest apiRequest = CreateAsyncRequest(servicename, parameters);
		apiRequest.HttpRequest.Timeout = timeout * 1000;
		CallAsync(apiRequest, callback, progressCallback, 0, reportInterval);
		return apiRequest;
	}

	public string Call(ApiRequest request, FailCallbackHandler failcallback = null)
	{
		return SafeDo(() => httpClient.Send(request), GetReallyFailCallback(failcallback));
	}

	public T Call<T>(ApiRequest request, FailCallbackHandler failcallback = null)
	{
		return SafeDo(delegate
		{
			string text = httpClient.Send(request);
			try
			{
				if (string.IsNullOrEmpty(text))
				{
					return default(T);
				}
				return JsonObject.Deserialize<T>(text);
			}
			catch (Exception innerException)
			{
				throw new Exception(text, innerException);
			}
		}, GetReallyFailCallback(failcallback));
	}

	public void CallAsync<T>(ApiRequest request, Action<AsyncResult<T>> callback, ProgressChangedHandler progressCallback = null, int timeout = 0, int reportInterval = 5)
	{
		httpClient.SendAysnc(request, delegate(AsyncResult<string> ret)
		{
			ProgressReporter.Finish(request.RequestId);
			callback(ret.Cast<T>());
		});
		if (progressCallback != null)
		{
			ProgressReporter.Create(this, request, progressCallback, reportInterval);
		}
		if (timeout <= 0)
		{
			return;
		}
		new DelayInvoker<ApiRequest>(delegate(ApiRequest r)
		{
			try
			{
				r.Abort();
			}
			catch (WebException ex)
			{
				if (ex.Status == WebExceptionStatus.RequestCanceled)
				{
					throw new TimeoutException($"请求超时{timeout}秒，请求被终止");
				}
			}
		}, request, timeout).Invoke();
	}

	private FailCallbackHandler GetReallyFailCallback(FailCallbackHandler failcallback)
	{
		if (failcallback != null)
		{
			return failcallback;
		}
		if (defaultFailCallback != null)
		{
			return defaultFailCallback;
		}
		return null;
	}

	private T SafeDo<T>(Func<T> action, FailCallbackHandler failcallback)
	{
		try
		{
			return action();
		}
		catch (ServiceException ex)
		{
			bool flag = false;
			if (failcallback != null)
			{
				failcallback(ex);
				flag = ex.Handled;
			}
			if (!flag)
			{
				throw;
			}
		}
		return default(T);
	}
}
