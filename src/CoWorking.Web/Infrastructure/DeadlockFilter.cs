using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.SqlClient;

namespace CoWorking.Web.Infrastructure;

/// <summary>
/// Giao dịch Serializable tranh chấp cùng một chỗ có thể bị SQL Server chọn làm nạn nhân deadlock (1205).
/// Giao dịch đã được hoàn tác, chỉ cần báo người dùng thử lại.
/// </summary>
public class DeadlockFilter(ITempDataDictionaryFactory tempData) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        for (Exception? e = context.Exception; e is not null; e = e.InnerException)
            if (e is SqlException { Number: 1205 })
            {
                tempData.GetTempData(context.HttpContext)["Error"] = "Có người vừa thao tác cùng lúc. Vui lòng thử lại.";
                context.Result = new RedirectToActionResult("Index", null, null);
                context.ExceptionHandled = true;
                return;
            }
    }
}
