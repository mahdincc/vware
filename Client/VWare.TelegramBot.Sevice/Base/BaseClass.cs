using GiliX.Common;

namespace VWare.TelegramBot.Service.Base
{
    public abstract class BaseClass
    {
        public string GetThis([System.Runtime.CompilerServices.CallerMemberName] string memberName = "")
        {
            return this.GetType().FullName + "." + memberName + "()";
        }

        public string GetAllErrorMessages(Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += $", Inner: {ex.InnerException.Message}";
            }
            return msg;
        }

        public string GetAllResultErrorMessages(IReadOnlyList<string> errorLst)
        {
            string msg = "Error: ";
            foreach (var err in errorLst)
            {
                if (!err.Trim().IsNullOrEmpty())
                {
                    msg += ", " + err;
                }
            }
            return msg;
        }
    }
}
