using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Infrastructure;

/// <summary>
/// Xung đột khi nhiều người thao tác cùng lúc:
/// - SQL Server chọn giao dịch Serializable làm nạn nhân deadlock (1205);
/// - RowVersion đã đổi (người khác vừa lưu bản ghi) → DbUpdateConcurrencyException.
/// Giao dịch đã hoàn tác, không mất dữ liệu: báo người dùng tải lại rồi thử lại.
/// </summary>
public class DeadlockFilter(ITempDataDictionaryFactory tempData) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        string? message = null;
        for (Exception? e = context.Exception; e is not null && message is null; e = e.InnerException)
            message = e switch
            {
                SqlException { Number: 1205 } => "Có người vừa thao tác cùng lúc. Vui lòng thử lại.",
                DbUpdateConcurrencyException => "Dữ liệu vừa được người khác thay đổi. Trang đã được tải lại với dữ liệu mới nhất, vui lòng kiểm tra và thực hiện lại.",
                _ => null
            };
        if (message is null) return;
        tempData.GetTempData(context.HttpContext)["Error"] = Lang.T(message);
        var referer = context.HttpContext.Request.Headers.Referer.ToString();
        var local = Uri.TryCreate(referer, UriKind.Absolute, out var uri) && uri.Host == context.HttpContext.Request.Host.Host
            ? uri.PathAndQuery : null;
        context.Result = local is not null ? new RedirectResult(local) : new RedirectToActionResult("Index", null, null);
        context.ExceptionHandled = true;
    }
}
