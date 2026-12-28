using CoWorking.Web.Data;
using CoWorking.Web.Infrastructure;
using CoWorking.Web.Models;
using CoWorking.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CoWorking.Web.Controllers;

[Perm(P.ContractsView)]
public class ContractsController(AppDbContext db, ContractService service) : AppController
{
    public async Task<IActionResult> Index(string? q, ContractStatus? status, int? buildingId)
    {
        ViewBag.Buildings = await BuildingList();
        return View(await PageAsync(db.Contracts.AsNoTracking().InScope(Me).Include(x => x.Customer).Include(x => x.Building).Include(x => x.Lines)
            .Where(x => status == null || x.Status == status)
            .Where(x => buildingId == null || x.BuildingId == buildingId)
            .Where(x => q == null || x.Number.Contains(q) || x.Customer!.Name.Contains(q))
            .OrderByDescending(x => x.Id)));
    }

    public async Task<IActionResult> Details(int id)
    {
        var c = await db.Contracts.AsNoTracking().InScope(Me).Include(x => x.Customer).Include(x => x.Building)
            .Include(x => x.Lines).ThenInclude(l => l.Space).FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return NotFound();
        ViewBag.Spaces = (await db.Spaces.AsNoTracking().Where(x => x.BuildingId == c.BuildingId && x.IsActive && x.MonthlyRate > 0).OrderBy(x => x.Code).ToListAsync())
            .Select(x => new SelectListItem($"{x.Code} · {x.Name} ({x.MonthlyRate.Money()}/{Lang.T("tháng")}, {x.Units} {Lang.T("suất")})", x.Id.ToString())).ToList();
        ViewBag.Invoices = Me.Has(P.InvoicesView)
            ? await db.Invoices.AsNoTracking().Where(i => i.Lines.Any(l => l.ContractId == id)).OrderBy(i => i.Period).ToListAsync()
            : new List<Invoice>();
        return View(c);
    }

    [Perm(P.ContractsEdit)]
    public async Task<IActionResult> Create()
    {
        await LoadLookups();
        return View(new Contract { StartDate = DateTime.Today, EndDate = DateTime.Today.AddYears(1).AddDays(-1) });
    }

    [HttpPost, Perm(P.ContractsEdit)]
    public async Task<IActionResult> Create([Bind("BuildingId,CustomerId,StartDate,EndDate,Deposit,Note")] Contract c)
    {
        if (c.EndDate < c.StartDate) ModelState.AddModelError(nameof(c.EndDate), Lang.T("Ngày kết thúc phải sau ngày bắt đầu."));
        if (c.BuildingId is null || !Me.CanAccessBuilding(c.BuildingId) || !await db.Buildings.AnyAsync(b => b.Id == c.BuildingId))
            ModelState.AddModelError(nameof(c.BuildingId), Lang.T("Chọn tòa nhà hợp lệ."));
        if (!await db.Customers.AnyAsync(x => x.Id == c.CustomerId))
            ModelState.AddModelError(nameof(c.CustomerId), Lang.T("Chọn khách hàng."));
        if (ModelState.IsValid)
        {
            c.Number = ContractService.NewNumber();
            c.Status = ContractStatus.Draft;
            db.Contracts.Add(c);
            await db.SaveChangesAsync();
            return Done(null, "Đã tạo hợp đồng nháp, hãy thêm không gian thuê.", nameof(Details), new { id = c.Id });
        }
        await LoadLookups();
        return View(c);
    }

    [HttpPost, Perm(P.ContractsEdit)]
    public async Task<IActionResult> AddLine(int id, int spaceId, int quantity, decimal? monthlyPrice)
    {
        var c = await db.Contracts.InScope(Me).FirstOrDefaultAsync(x => x.Id == id);
        var s = await db.Spaces.FindAsync(spaceId);
        if (c is null || s is null) return NotFound();
        if (c.Status != ContractStatus.Draft || s.BuildingId != c.BuildingId || !s.IsActive || s.MonthlyRate <= 0
            || quantity < 1 || quantity > s.Units || monthlyPrice < 0)
            return Done("Không thêm được: kiểm tra số suất, đơn giá, không gian và trạng thái hợp đồng.", "", nameof(Details), new { id });
        db.ContractLines.Add(new ContractLine { ContractId = id, SpaceId = spaceId, Quantity = quantity, MonthlyPrice = monthlyPrice ?? s.MonthlyRate });
        await db.SaveChangesAsync();
        return Done(null, "Đã thêm.", nameof(Details), new { id });
    }

    [HttpPost, Perm(P.ContractsEdit)]
    public async Task<IActionResult> RemoveLine(int id, int lineId)
    {
        var line = await db.ContractLines.Include(l => l.Contract).FirstOrDefaultAsync(l => l.Id == lineId && l.ContractId == id);
        if (line is null || !Me.CanAccessBuilding(line.Contract!.BuildingId)) return NotFound();
        if (line.Contract.Status != ContractStatus.Draft) return Done("Chỉ sửa được hợp đồng nháp.", "", nameof(Details), new { id });
        db.ContractLines.Remove(line);
        await db.SaveChangesAsync();
        return Done(null, "Đã xóa dòng.", nameof(Details), new { id });
    }

    [HttpPost, Perm(P.ContractsApprove)]
    public async Task<IActionResult> Activate(int id)
    {
        if (!await db.Contracts.InScope(Me).AnyAsync(x => x.Id == id)) return NotFound();
        return Done(await service.ActivateAsync(id), "Hợp đồng đã hiệu lực.", nameof(Details), new { id });
    }

    [HttpPost, Perm(P.ContractsApprove)]
    public async Task<IActionResult> Close(int id, DateTime? endDate)
    {
        var c = await db.Contracts.InScope(Me).FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return NotFound();
        if (c.Status == ContractStatus.Draft) c.Status = ContractStatus.Cancelled;
        else if (c.Status == ContractStatus.Active && endDate >= c.StartDate && endDate <= c.EndDate)
        {
            c.Status = ContractStatus.Terminated;
            c.EndDate = endDate.Value;
        }
        else if (c.Status != ContractStatus.Active) return Done("Hợp đồng đã kết thúc.", "", nameof(Details), new { id });
        else return Done("Ngày thanh lý phải nằm trong thời hạn hợp đồng.", "", nameof(Details), new { id });
        await db.SaveChangesAsync();

        // Kỳ đã lập hóa đơn tính cả những ngày sau ngày thanh lý: cần kế toán điều chỉnh.
        var endPeriod = c.EndDate.ToString("yyyy-MM");
        var overbilled = c.Status == ContractStatus.Terminated && await db.InvoiceLines.AnyAsync(l => l.ContractId == id &&
            db.Invoices.Any(i => i.Id == l.InvoiceId && i.Status != InvoiceStatus.Void && string.Compare(i.Period, endPeriod) >= 0));
        if (overbilled)
        {
            TempData["Ok"] = Lang.T("Đã thanh lý. Lưu ý: đã có hóa đơn từ kỳ {0} trở đi, hãy kiểm tra; nếu chưa thu thì hủy và lập lại kỳ.", endPeriod);
            return RedirectToAction(nameof(Details), new { id });
        }
        return Done(null, "Đã cập nhật hợp đồng.", nameof(Details), new { id });
    }

    private async Task<SelectList> BuildingList() =>
        new(await db.Buildings.AsNoTracking().InScope(Me).OrderBy(x => x.Code).ToListAsync(), "Id", "Name");

    private async Task LoadLookups()
    {
        ViewBag.Buildings = await BuildingList();
        ViewBag.Customers = new SelectList(await db.Customers.AsNoTracking().OrderBy(x => x.Name).ToListAsync(), "Id", "Name");
    }
}
