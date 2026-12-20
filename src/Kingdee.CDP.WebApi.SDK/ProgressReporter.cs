using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;

namespace Kingdee.CDP.WebApi.SDK;

internal class ProgressReporter
{
	private static ConcurrentDictionary<string, ProgressReporter> reporters = new ConcurrentDictionary<string, ProgressReporter>();

	private ProgressChangedHandler progressCallback;

	private ApiClient client;

	private Timer timer;

	private string requestId;

	private LockOneTime locker = new LockOneTime();

	private bool getLastAuto = true;

	internal static ProgressReporter Create(ApiClient client, ApiRequest request, ProgressChangedHandler progressCallback, int interval)
	{
		string key = request.RequestId;
		reporters[key] = new ProgressReporter(client, request, progressCallback, interval);
		return reporters[key];
	}

	private ProgressReporter(ApiClient client, ApiRequest request, ProgressChangedHandler progressCallback, int interval)
	{
		string text = request.RequestId;
		if (interval < 0 || interval > 30)
		{
			interval = 5;
		}
		int num = 1000 * interval;
		timer = new Timer(TimerCallback, null, num, num);
		requestId = text;
		this.progressCallback = progressCallback;
		this.client = client;
		getLastAuto = request.AutoGetLastProgress;
	}

	internal static void Finish(string rid)
	{
		if (reporters.ContainsKey(rid))
		{
			reporters[rid].DoLast();
			reporters.TryRemove(rid, out var _);
		}
	}

	private void DoLast()
	{
		if (getLastAuto)
		{
			timer.Change(0, 0);
		}
	}

	internal void TimerCallback(object state)
	{
		locker.Run(delegate
		{
			ProgressInfo[] progress = GetProgress();
			if (progress != null && progress.Length != 0)
			{
				progressCallback(progress);
			}
		});
	}

	internal ProgressInfo[] GetProgress()
	{
		try
		{
			ApiRequest request = client.CreateProgressQuery(requestId);
			string text = client.Call(request);
			if (!string.IsNullOrEmpty(text))
			{
				return JsonArray.Parse(text).ConvertTo<ProgressInfo>().ToArray();
			}
		}
		catch (Exception ex)
		{
			Console.Write(ex.Message);
		}
		return null;
	}
}
