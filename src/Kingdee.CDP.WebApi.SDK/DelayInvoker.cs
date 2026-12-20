using System;
using System.Threading;

namespace Kingdee.CDP.WebApi.SDK;

internal class DelayInvoker<T>
{
	private int timeout;

	private T state;

	private Action<T> action;

	public DelayInvoker(Action<T> action, T state, int timeout)
	{
		this.action = action;
		this.state = state;
		this.timeout = timeout * 1000;
	}

	internal void Invoke()
	{
		new Timer(delegate(object s)
		{
			action((T)s);
		}, state, timeout, -1);
	}
}
