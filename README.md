# CoWorking - Quản lý cho thuê tòa nhà văn phòng dạng co-working

ASP.NET Core 10 MVC · EF Core · SQL Server 2022 · Docker

## Chạy
1. Sao chép `.env.example` thành `.env`, điền `SA_PASSWORD`.
2. `docker compose up -d --build`
3. Mở http://localhost:8170, đăng nhập `admin` (mật khẩu trong `.env` hoặc trong `docker compose logs coworking-web`).

## Phân hệ
| Phân hệ | Chức năng | Vai trò được ghi |
|---|---|---|
| Tòa nhà, Không gian | Hot desk, bàn cố định, văn phòng riêng, phòng họp, sự kiện, văn phòng ảo; giá giờ/ngày/tháng | Admin |
| Khách hàng | Cá nhân, doanh nghiệp | Admin, Sales, Reception |
| Hợp đồng | Nháp → hiệu lực → thanh lý; chặn bán vượt số suất | Admin, Sales |
| Đặt chỗ | Theo giờ/ngày, nhận/trả chỗ, chặn trùng | Admin, Sales, Reception |
| Dịch vụ | Danh mục, ghi nhận sử dụng | Admin (danh mục); Admin, Reception, Accountant (ghi nhận) |
| Hóa đơn, công nợ | Lập theo kỳ, thu nhiều lần, hủy, in | Admin, Accountant |
| Hỗ trợ | Phiếu yêu cầu | Admin, Sales, Reception |
| Tổng quan, Báo cáo | Lấp đầy, công nợ, sắp hết hạn, doanh thu, xuất CSV | |

## Quy ước tính tiền
- Tiền thuê tháng lẻ tính theo số ngày hiệu lực / số ngày của tháng.
- Đặt theo giờ làm tròn lên từng giờ; theo ngày tính mỗi ngày lịch.
- Hóa đơn kỳ gồm tiền thuê của kỳ, cộng đặt chỗ và dịch vụ chưa lên hóa đơn đến hết kỳ. Lập lại cùng kỳ không tính trùng.
- VAT và số ngày hạn thu: `Billing` trong `appsettings.json` (mặc định 10%, 7 ngày). Kế toán cần xác nhận thuế suất.

## Giới hạn hiện tại
- CSDL tạo bằng `EnsureCreated`. Trước khi dùng thật, chuyển sang EF Migrations để nâng cấp không mất dữ liệu.
- Chưa có: hóa đơn điện tử, cổng thanh toán, cổng khách hàng tự đặt, kiểm soát cửa, hoàn cọc tự động, sửa hợp đồng đã hiệu lực.
- Thanh lý hợp đồng sau khi kỳ đó đã lập hóa đơn: hệ thống cảnh báo, chưa tự điều chỉnh. Hủy hóa đơn (nếu chưa thu) rồi lập lại kỳ.
