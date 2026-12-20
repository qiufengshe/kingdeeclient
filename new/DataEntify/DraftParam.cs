using System.Collections.Generic;

namespace Kingdee.CDP.WebApi.SDK.DataEntify;

public class DraftParam<T> : BaseEntify
{
    public virtual int Creator { get; set; }

    public IList<string>? NeedReturnFields { get; set; }

    public IList<string>? NeedUpdateFields { get; set; }

    public T? Model { get; set; }

    public DraftParam()
    {
        NeedReturnFields = new List<string>();
        NeedUpdateFields = new List<string>();
    }

    public DraftParam(T model)
        : this()
    {
        Model = model;
    }
}
