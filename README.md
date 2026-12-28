# CoWorking - Quản lý cho thuê tòa nhà văn phòng dạng co-working

ASP.NET Core 10 MVC (C#) · EF Core 10 + Migrations · SQL Server 2022 · Docker · Bootstrap 5.3 · Song ngữ Việt/Anh

## Chạy
1. Sao chép `.env.example` thành `.env`, điền `SA_PASSWORD` và `APP_DB_PASSWORD` (và `ADMIN_PASSWORD` nếu muốn).
2. `docker compose up -d --build` (hoặc chạy `ChayDocker.bat`).
3. Mở http://localhost:8171 (cổng đặt bằng `WEB_PORT` trong `.env`), đăng nhập `admin` (mật khẩu trong `.env` hoặc trong `docker compose logs coworking-web`).

### Tài khoản CSDL
- `sa` chỉ dùng để quản trị SQL Server và cho bước khởi tạo `coworking-dbinit` (script `db/init-db.sql`, chạy mỗi lần khởi động rồi thoát).
- Ứng dụng web kết nối bằng login riêng `coworking_app`: `db_owner` của **riêng** CSDL `CoWorking`, không có quyền cấp máy chủ. Đổi `APP_DB_PASSWORD` rồi khởi động lại là mật khẩu login được cập nhật.
- Báo cáo động chạy dưới user `coworking_report` (chỉ đọc, không có login).

Khi khởi động, hệ thống tự chạy EF Migrations. CSDL cũ tạo bằng `EnsureCreated` được nhận diện và nâng cấp tại chỗ, không mất dữ liệu:
- 4 vai trò cũ chuyển thành 4 nhóm quyền.
- Người dùng cũ giữ phạm vi "mọi tòa nhà".
- Hợp đồng, hóa đơn, dịch vụ, yêu cầu hỗ trợ cũ được gắn với tòa nhà tương ứng.

### Dữ liệu mẫu
`SEED_DEMO=true` (mặc định trong Docker) nạp một lần bộ dữ liệu đầy đủ để hiểu nghiệp vụ, gồm:
- 3 tòa nhà, khoảng 30 khách hàng, hợp đồng ở mọi trạng thái;
- 4 tháng đặt chỗ, dịch vụ, hóa đơn, thu tiền và nợ quá hạn;
- yêu cầu hỗ trợ, dataset và báo cáo động mẫu;
- 5 người dùng mẫu (mật khẩu `Demo@2026`), mỗi người một nhóm quyền và vùng dữ liệu khác nhau.

Cũng nạp được bằng nút ở **Cài đặt hệ thống**. **Khi dùng thật, đặt `SEED_DEMO=false`**, vì tài khoản mẫu có mật khẩu công khai.

Các bước làm theo trên dữ liệu mẫu nằm ở **Trợ giúp → Kịch bản nghiệp vụ**.

## Phân hệ
| Phân hệ | Chức năng |
|---|---|
| Tòa nhà, Không gian | Hot desk, bàn cố định, văn phòng riêng, phòng họp, sự kiện, văn phòng ảo; giá giờ/ngày/tháng; chặn giảm suất dưới mức đang thuê |
| Khách hàng | Cá nhân, doanh nghiệp; trang tổng hợp hợp đồng, hóa đơn, đặt chỗ, hỗ trợ |
| Hợp đồng | Nháp → hiệu lực → thanh lý; chặn bán vượt số suất; gắn với tòa nhà |
| Đặt chỗ | Theo giờ/ngày, nhận/trả chỗ, chặn trùng (giao dịch Serializable) |
| Dịch vụ | Danh mục, ghi nhận sử dụng theo tòa nhà |
| Hóa đơn, công nợ | Lập theo kỳ cho từng khách × tòa nhà, không tính trùng; thu nhiều lần (ghi người thu); hủy; in; nhật ký thu tiền |
| Hỗ trợ | Phiếu yêu cầu theo tòa nhà, mức độ, trạng thái |
| Dashboard | Widget cấu hình được: thêm/xóa, kéo thả, đổi độ rộng, widget từ dataset; bố cục riêng hoặc mặc định hệ thống |
| Báo cáo chuẩn | 10 báo cáo: doanh thu theo kỳ/khách hàng, thu tiền theo phương thức, tuổi nợ, hóa đơn quá hạn, lấp đầy, hợp đồng sắp hết hạn, đặt chỗ theo không gian, sử dụng dịch vụ, hỗ trợ theo mức độ. Có biểu đồ, xuất CSV, in |
| Báo cáo động | Dataset T-SQL (chỉ đọc) kèm tham số → báo cáo có biểu đồ, giới hạn theo nhóm quyền |
| Quản trị | Người dùng, nhóm quyền, nhật ký thao tác, cài đặt hệ thống |
| Trợ giúp | Hướng dẫn sử dụng, kịch bản nghiệp vụ (Việt/Anh) |

## Phân quyền (4 lớp)
1. **Tính năng × thao tác**: 28 quyền, danh mục ở `Models/Permissions.cs`, ví dụ `Invoices.Pay`, `Contracts.Approve`.
2. **Nhóm quyền**: cấu hình trên màn hình bằng ma trận quyền. Một người dùng có thể thuộc nhiều nhóm.
3. **Người dùng**: cấp thêm hoặc tước từng quyền so với nhóm.
4. **Vùng dữ liệu**: mọi tòa nhà, hoặc danh sách tòa nhà. Áp cho không gian, hợp đồng, đặt chỗ, dịch vụ, hóa đơn, thu tiền, hỗ trợ, báo cáo, dashboard và tham số `@ScopeBuildingIds` của dataset. Danh bạ khách hàng dùng chung.

Bảo mật phiên đăng nhập:
- Mỗi request đều kiểm tra lại tài khoản còn hoạt động và security stamp, nên khóa tài khoản hoặc đặt lại mật khẩu sẽ đăng xuất ngay.
- Nhập sai 5 lần thì khóa tạm 15 phút. Mỗi IP đăng nhập tối đa 10 lần/phút.

## Giao diện
- Mỗi người dùng tự cấu hình (có thêm bản mặc định cho toàn hệ thống): vị trí menu trái/phải/trên/dưới, sáng/tối/theo hệ điều hành, màu chủ đạo, font, cỡ chữ, mật độ, số dòng/trang.
- Menu thu nhỏ/mở rộng (`Alt+M`), mở/thu toàn bộ menu con (`Alt+]` / `Alt+[`), lọc chức năng, điều hướng `g` + phím (ví dụ `g h` Hợp đồng). Nhấn `?` để xem toàn bộ phím tắt.
- Bảng dữ liệu: phân trang 20/50/100, ẩn/hiện cột, kéo thả đổi thứ tự cột, kéo mép đổi độ rộng. Cấu hình lưu **trên máy chủ** theo từng bảng và người dùng (bảng `GridSettings`), nên đổi máy hay trình duyệt vẫn giữ nguyên; trình duyệt giữ thêm một bản sao dự phòng.
- Song ngữ Việt/Anh: từ điển ở `Infrastructure/Translations.cs`. Khóa là chuỗi tiếng Việt; chuỗi chưa dịch hiển thị tiếng Việt.

## Báo cáo động: an toàn T-SQL
Chỉ người có quyền `Reports.Design` được viết dataset. Câu lệnh được bảo vệ nhiều lớp:
- chỉ cho phép một câu `SELECT`/`WITH`;
- chặn các từ khóa ghi và thực thi (`INSERT`, `UPDATE`, `DELETE`, `EXEC`, `REVERT`, `SELECT INTO`, `OPENROWSET`...);
- chạy dưới user CSDL `coworking_report` (chỉ `db_datareader`, bị chặn cột mật khẩu và bảng cài đặt) bằng `EXECUTE AS ... WITH NO REVERT`;
- **vùng dữ liệu được SQL Server tự áp** bằng Row-Level Security (`Data/ScopeSecurity.cs`): vùng của người xem được ghi vào `SESSION_CONTEXT` ở chế độ chỉ đọc, và 12 bảng có tòa nhà được lọc theo đó. Câu lệnh không có điều kiện vẫn không đọc được dữ liệu ngoài vùng; nhật ký thao tác chỉ người xem mọi tòa nhà mới đọc được;
- kết nối riêng không pooling, giao dịch luôn rollback;
- tối đa 30 giây, 5.000 dòng (xuất CSV tối đa 50.000).

## Chống ghi đè khi sửa đồng thời
Mọi bảng nghiệp vụ có cột `rowversion`. Form sửa gửi kèm phiên bản bản ghi lúc mở trang:
- nếu người khác đã lưu trước, lần lưu bị từ chối kèm thông báo tải lại, không còn ghi đè ngầm;
- các thao tác khác (thu tiền, kích hoạt, đặt chỗ...) gặp xung đột hoặc deadlock thì được hoàn tác và báo người dùng thử lại.

## Nhật ký thao tác
Mọi thêm/sửa/xóa được ghi tự động, kèm giá trị trước và sau (mật khẩu được che). Ngoài ra còn ghi:
- đăng nhập, đăng nhập sai, đăng xuất;
- lập hóa đơn;
- chạy báo cáo động, xuất CSV.

## Quy ước tính tiền
- Tiền thuê tháng lẻ tính theo số ngày hiệu lực / số ngày của tháng.
- Đặt theo giờ làm tròn lên từng giờ; theo ngày tính mỗi ngày lịch.
- Hóa đơn kỳ (mỗi khách × tòa nhà) gồm tiền thuê của kỳ, cộng đặt chỗ và dịch vụ chưa lên hóa đơn đến hết kỳ. Lập lại cùng kỳ không tính trùng.
- VAT và số ngày hạn thu: `Billing` trong `appsettings.json` (mặc định 10%, 7 ngày). Kế toán cần xác nhận thuế suất.

## Phát triển
- Thêm thay đổi CSDL: `dotnet ef migrations add <Ten> -o Data/Migrations` (trong `src/CoWorking.Web`).
- Thêm chuỗi giao diện: bọc bằng `T("...")` trong view/controller, rồi thêm bản tiếng Anh vào `Translations.cs`.
- Thêm quyền mới: khai báo trong `Models/Permissions.cs`. Nhóm "Quản trị hệ thống" tự nhận quyền mới khi khởi động.
- Unit test: `dotnet test` ở thư mục gốc (project `tests/CoWorking.Tests`, xUnit). Gồm quy tắc tính tiền, kiểm tra suất, bộ lọc T-SQL, chống chèn CSS/CSV, song ngữ (báo lỗi khi nhãn mới chưa có bản dịch), danh mục quyền, và các service đặt chỗ/hợp đồng/lập hóa đơn/thu tiền chạy trên SQLite trong bộ nhớ.
- Thêm bảng có tòa nhà mà báo cáo động đọc được: bổ sung predicate vào `Data/ScopeSecurity.cs`.

## Giới hạn hiện tại
- Chưa có: hóa đơn điện tử, cổng thanh toán, cổng khách hàng tự đặt, kiểm soát cửa, hoàn cọc tự động, sửa hợp đồng đã hiệu lực.
- Thanh lý hợp đồng sau khi kỳ đó đã lập hóa đơn: hệ thống cảnh báo nhưng chưa tự điều chỉnh. Cách xử lý: hủy hóa đơn (nếu chưa thu) rồi lập lại kỳ.
- Cache quyền nằm trong bộ nhớ của một máy chủ (thay đổi có hiệu lực tối đa sau 60 giây). Nếu chạy nhiều máy chủ thì cần cache phân tán.
- Chỉ chạy HTTP và chỉ mở trên `127.0.0.1`. Nếu đưa ra mạng thì cần reverse proxy có TLS.
