namespace SnappShopAdmin.Base;

public abstract class BaseClass
{
    public string GetThis([System.Runtime.CompilerServices.CallerMemberName] string memberName = "")
    {
        return this.GetType().FullName + "." + memberName + "()";
    }
}

