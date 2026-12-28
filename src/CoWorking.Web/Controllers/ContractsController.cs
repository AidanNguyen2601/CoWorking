using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using CoWorking.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

public class ContractsController(AppDbContext db, ContractService service) : AppController
{
    private const string Writers = "Admin,Sales";

    public async Task<IActionResult> Index(ContractStatus? status) =>
        View(await db.Contracts.Include(x => x.Customer).Include(x => x.Lines)
            .Where(x => status == null || x.Status == status).OrderByDescending(x => x.Id).ToListAsync());

    public async Task<IActionResult> Details(int id)
    {
        var c = await db.Contracts.Include(x => x.Customer).Include(x => x.Lines).ThenInclude(l => l.Space)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return NotFound();
        ViewBag.Spaces = (await db.Spaces.Where(x => x.IsActive && x.MonthlyRate > 0).OrderBy(x => x.Code).ToListAsync())
            .Select(x => new SelectListItem($"{x.Code} · {x.Name} ({x.MonthlyRate.Money()}/tháng)", x.Id.ToString())).ToList();
        return View(c);
    }

    [Authorize(Roles = Writers)]
    public async Task<IActionResult> Create()
    {
        await LoadCustomers();
        return View(new Contract { StartDate = DateTime.Today, EndDate = DateTime.Today.AddYears(1).AddDays(-1) });
    }

    [HttpPost, Authorize(Roles = Writers)]
    public async Task<IActionResult> Create([Bind("CustomerId,StartDate,EndDate,Deposit,Note")] Contract c)
    {
        if (c.EndDate < c.StartDate) ModelState.AddModelError("", "Ngày kết thúc phải sau ngày bắt đầu.");
        if (ModelState.IsValid && await db.Customers.AnyAsync(x => x.Id == c.CustomerId))
        {
            c.Number = $"HDT{DateTime.Now:yyyyMMddHHmmssfff}";
            db.Contracts.Add(c);
            await db.SaveChangesAsync();
            return Done(null, "Đã tạo hợp đồng nháp, hãy thêm không gian thuê.", nameof(Details), new { id = c.Id });
        }
        await LoadCustomers();
        return View(c);
    }

    [HttpPost, Authorize(Roles = Writers)]
    public async Task<IActionResult> AddLine(int id, int spaceId, int quantity, decimal? monthlyPrice)
    {
        var c = await db.Contracts.FindAsync(id);
        var s = await db.Spaces.FindAsync(spaceId);
        if (c is null || s is null) return NotFound();
        if (c.Status != ContractStatus.Draft || quantity < 1 || quantity > s.Units || monthlyPrice < 0)
            return Done("Không thêm được: kiểm tra số suất, đơn giá và trạng thái hợp đồng.", "", nameof(Details), new { id });
        db.ContractLines.Add(new ContractLine { ContractId = id, SpaceId = spaceId, Quantity = quantity, MonthlyPrice = monthlyPrice ?? s.MonthlyRate });
        await db.SaveChangesAsync();
        return Done(null, "Đã thêm.", nameof(Details), new { id });
    }

    [HttpPost, Authorize(Roles = Writers)]
    public async Task<IActionResult> RemoveLine(int id, int lineId)
    {
        var line = await db.ContractLines.Include(l => l.Contract).FirstOrDefaultAsync(l => l.Id == lineId && l.ContractId == id);
        if (line is null) return NotFound();
        if (line.Contract!.Status != ContractStatus.Draft) return Done("Chỉ sửa được hợp đồng nháp.", "", nameof(Details), new { id });
        db.ContractLines.Remove(line);
        await db.SaveChangesAsync();
        return Done(null, "Đã xóa dòng.", nameof(Details), new { id });
    }

    [HttpPost, Authorize(Roles = Writers)]
    public async Task<IActionResult> Activate(int id) =>
        Done(await service.ActivateAsync(id), "Hợp đồng đã hiệu lực.", nameof(Details), new { id });

    [HttpPost, Authorize(Roles = Writers)]
    public async Task<IActionResult> Close(int id, DateTime? endDate)
    {
        var c = await db.Contracts.FindAsync(id);
        if (c is null) return NotFound();
        if (c.Status == ContractStatus.Draft) c.Status = ContractStatus.Cancelled;
        else if (c.Status == ContractStatus.Active && endDate >= c.StartDate && endDate <= c.EndDate)
        {
            c.Status = ContractStatus.Terminated;
            c.EndDate = endDate.Value;
        }
        else return Done("Ngày thanh lý phải nằm trong thời hạn hợp đồng.", "", nameof(Details), new { id });
        await db.SaveChangesAsync();

        // Kỳ đã lập hóa đơn tính cả những ngày sau ngày thanh lý: cần kế toán điều chỉnh.
        var endPeriod = c.EndDate.ToString("yyyy-MM");
        var overbilled = c.Status == ContractStatus.Terminated && await db.InvoiceLines.AnyAsync(l => l.ContractId == id &&
            db.Invoices.Any(i => i.Id == l.InvoiceId && i.Status != InvoiceStatus.Void && string.Compare(i.Period, endPeriod) >= 0));
        return Done(null, overbilled
            ? $"Đã thanh lý. Lưu ý: đã có hóa đơn từ kỳ {endPeriod} trở đi, hãy kiểm tra; nếu chưa thu thì hủy và lập lại kỳ."
            : "Đã cập nhật hợp đồng.", nameof(Details), new { id });
    }

    private async Task LoadCustomers() =>
        ViewBag.Customers = new SelectList(await db.Customers.OrderBy(x => x.Name).ToListAsync(), "Id", "Name");
}
