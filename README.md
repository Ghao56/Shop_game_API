# GameShopApi

Web API cửa hàng vật phẩm game (GAM106 - Buổi 1) viết bằng ASP.NET Core 8, Entity Framework Core 8 và MySQL 8.

## Yêu cầu

- .NET 8 SDK
- MySQL 8

## Cách chạy

1. Clone repo và mở thư mục dự án.
2. Mở `appsettings.json`, sửa chuỗi kết nối `ConnectionStrings:Default` theo MySQL của bạn (thay `YOUR_MYSQL_PASSWORD` bằng mật khẩu thật).
3. Chạy:

   ```bash
   dotnet run
   ```

   Ứng dụng tự chạy migration, lắng nghe tại `http://localhost:5080`.
   Dữ liệu mẫu (tài khoản, vật phẩm, kho đồ) **chỉ được tạo khi database còn trống** (bảng `Players` và `Items` chưa có dòng nào). Database đã có dữ liệu thì bước tạo mẫu được bỏ qua.
4. Mở Swagger: `http://localhost:5080/swagger`.

## Thử API trên Swagger

1. Gọi `POST /api/auth/login` với body `{"username": "player1", "password": "Abc@123"}`.
2. JWT được ghi vào cookie `access_token`, và Swagger UI tự gửi cookie đó ở các request sau. Không cần bấm nút **Authorize**.
3. Gọi các endpoint cần đăng nhập (ví dụ `GET /api/shop/inventory`) trong cùng một tab trình duyệt.
4. Đổi tài khoản thì gọi `/api/auth/logout` rồi login lại.

## Tài khoản mẫu

| Username | Mật khẩu | Vai trò |
|---|---|---|
| `admin` | `Abc@123` | Admin |
| `player1` .. `player5` | `Abc@123` | Player |

## Endpoint

| Method | Đường dẫn | Quyền | Chức năng |
|---|---|---|---|
| POST | `/api/auth/register` | Công khai | Đăng ký tài khoản Player |
| POST | `/api/auth/login` | Công khai | Đăng nhập, ghi JWT vào cookie |
| POST | `/api/auth/logout` | Đã đăng nhập | Đăng xuất, thu hồi token |
| GET | `/api/account/me` | Đã đăng nhập | Xem hồ sơ cá nhân |
| POST | `/api/account/change-password` | Đã đăng nhập | Đổi mật khẩu, thu hồi token cũ |
| GET | `/api/shop/items` | Player | Danh sách vật phẩm đang bán (lọc `search`, `type`) |
| POST | `/api/shop/buy` | Player | Mua vật phẩm |
| GET | `/api/shop/inventory` | Player | Kho đồ của người chơi |
| POST | `/api/shop/sell` | Player | Bán lại vật phẩm |
| GET | `/api/shop/purchases` | Player | Lịch sử mua hàng |
| GET | `/api/admin/items` | Admin | Danh sách toàn bộ vật phẩm (lọc `search`) |
| POST | `/api/admin/items` | Admin | Tạo vật phẩm |
| PUT | `/api/admin/items/{id}` | Admin | Cập nhật giá, tồn kho, trạng thái bán |
| DELETE | `/api/admin/items/{id}` | Admin | Xóa vật phẩm chưa có lịch sử/kho đồ |
| GET | `/api/admin/players` | Admin | Danh sách người chơi (lọc `username`) |
| PUT | `/api/admin/players/{id}/lock` | Admin | Khóa / mở khóa người chơi |

## Token và bảo mật

- JWT được lưu trong cookie `access_token` với `HttpOnly`, `SameSite=Strict` (và `Secure` khi chạy HTTPS). Body đăng nhập không trả token.
- Mỗi request được kiểm tra với database: `TokenVersion` phải khớp và `IsLocked` phải là `false`.
- Gọi `/api/auth/logout` hoặc `/api/account/change-password` sẽ tăng `TokenVersion`, làm token cũ mất hiệu lực ngay. Admin khóa người chơi thì mọi request của người đó bị chặn.

## Cấu hình (`appsettings.json`)

| Khóa | Ý nghĩa |
|---|---|
| `ConnectionStrings:Default` | Chuỗi kết nối MySQL |
| `Jwt:Key` | Khóa ký JWT (tối thiểu 32 ký tự) |
| `Jwt:Issuer` | Nhà phát hành JWT |
| `Jwt:Audience` | Đối tượng nhận JWT |
| `Jwt:ExpireHours` | Thời hạn token (giờ) |
| `Game:StartingGold` | Gold khởi đầu của người chơi |
| `Game:MaxBuyQuantity` | Số lượng mua tối đa mỗi lần |
| `Game:SellRefundPercent` | Phần trăm giá bán hoàn lại khi bán vật phẩm (%) |
| `Game:MinPrice`, `Game:MaxPrice` | Khoảng giá vật phẩm |
| `Game:MinPasswordLength` | Độ dài mật khẩu tối thiểu |
| `Game:SeedPassword` | Mật khẩu các tài khoản mẫu |
| `MySql:ServerVersion` | Phiên bản MySQL dùng khi cấu hình EF Core |
