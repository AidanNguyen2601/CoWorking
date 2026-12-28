using CoWorking.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace CoWorking.Web.Controllers;

/// <summary>Hướng dẫn sử dụng và kịch bản nghiệp vụ, mỗi trang có bản Việt và Anh.</summary>
public class HelpController : AppController
{
    public IActionResult Index() => View(Lang.IsEnglish ? "Index.en" : "Index");
    public IActionResult Scenarios() => View(Lang.IsEnglish ? "Scenarios.en" : "Scenarios");
}
