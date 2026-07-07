using System.Runtime.CompilerServices;

namespace VWare.Calculator.Service.Helper
{
    public static class MyThis<T> where T : class
    {
        //

        public static string? GetCurrentNamespace(T myClass)
        {
            return myClass.GetType().Namespace;
        }

        [System.Runtime.CompilerServices.MethodImpl(MethodImplOptions.NoInlining)]
        public static string? GetCurrentNamespace()
        {
            return System.Reflection.Assembly.GetCallingAssembly().EntryPoint.DeclaringType.Namespace;
        }
    }
}
