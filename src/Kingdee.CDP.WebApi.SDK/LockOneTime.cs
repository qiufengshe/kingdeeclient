using System;
using System.Threading;

namespace Kingdee.CDP.WebApi.SDK;

internal class LockOneTime
{
	private static int max = 1;

	private SemaphoreSlim sema = new SemaphoreSlim(max);

	internal void Run(Action action)
	{
		if (sema.CurrentCount == 0)
		{
			return;
		}
		sema.Wait();
		try
		{
			action();
		}
		finally
		{
			sema.Release();
		}
	}
}
