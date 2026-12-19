# Bảng Test Case Kiểm Thử Hệ Thống (Mốc M4)

Tài liệu ghi nhận kết quả kiểm thử đơn vị (Unit Test) và kiểm thử tích hợp thực tế (Integration Test qua MQTT + REST API + MySQL + Mosquitto) cho hệ thống **Máy bán nước thông minh (mô phỏng)**.

## 1. Môi trường kiểm thử

| Thành phần | Phiên bản / Cấu hình |
|---|---|
| Server | ASP.NET Core Web API (.NET 8), cổng `http://localhost:5000` |
| Database | MySQL 8.0 (`vending`, đã nạp `schema.sql` và `seed.sql`) |
| MQTT Broker | Eclipse Mosquitto 2, cổng `1883`, xác thực username/password |
| Unit Test | xUnit (`Server.Tests/ServerRulesTests.cs`) — **54/54 Passed** |
| Integration Test | Chạy trực tiếp trên Server thật qua `mosquitto_pub`/`mosquitto_sub` và `curl` |

---

## 2. Bảng Test Case Kiểm Thử Tích Hợp (MQTT & REST)

### 2.1. Nhóm A — Luồng mua hàng, thanh toán, nhả hàng & thiết bị (MQTT)

| Mã TC | Use Case / BR | Tên kịch bản | Dữ liệu / Thao tác | Kết quả mong đợi | Kết quả thực tế | Trạng thái |
|---|---|---|---|---|---|---|
| TC-01 | UC09, UC10, BR-09 | Mua hàng thành công | Gửi `order/create` (`M01`, `A1`) → `payment/callback` (`SUCCESS`, đúng giá) → `dispense/started` → `dispense/result` (`OK`) | Đơn chuyển `PENDING_PAYMENT → PAID → DISPENSING → COMPLETED`; tồn kho giảm 1; Server publish `trays` mới | Đơn `COMPLETED`, tồn kho giảm từ 8 xuống 7 | **PASS** |
| TC-02 | BR-16 | Chống tạo trùng đơn (Idempotency) | Gửi lại `order/create` với cùng `requestId` đã dùng ở TC-01 | Không tạo đơn mới, trả về đúng `orderId` và trạng thái của đơn cũ | Trả về đúng `orderId` cũ | **PASS** |
| TC-03 | UC10, UC12, BR-10 | Kẹt hàng (`JAMMED`) và hoàn tiền tự động | Tạo đơn → thanh toán `SUCCESS` → `dispense/started` → gửi `dispense/result` (`result: "JAMMED"`) | Đơn chuyển `DISPENSE_FAILED → REFUNDED`; không trừ tồn kho; sinh cảnh báo `JAMMED` chưa xử lý | Đơn `REFUNDED`, xuất hiện cảnh báo `JAMMED` trên `/api/alerts` | **PASS** |
| TC-04 | UC09, BR-06 | Thanh toán thất bại (`FAILED`) | Tạo đơn (`M01`, `A1`, 5.000đ) → gửi `payment/callback` với `result: "FAILED"` | Đơn chuyển `PAYMENT_FAILED`, nhả chỗ giữ khay, publish trạng thái về máy | Order 6 → `PAYMENT_FAILED`, MQTT nhận `status: "PAYMENT_FAILED"` | **PASS** |
| TC-05 | UC09, BR-06 | Thanh toán sai số tiền | Tạo đơn (`M01`, `A1`, 5.000đ) → gửi `payment/callback` với `result: "SUCCESS"`, `amount: 1000` | Server từ chối nhận tiền, đơn chuyển `PAYMENT_FAILED`, nhả chỗ giữ khay | Order 7 → `PAYMENT_FAILED`, MQTT nhận `status: "PAYMENT_FAILED"` | **PASS** |
| TC-06 | UC09, BR-05, BR-20 | Đơn hết hạn thanh toán sau 120s | Tạo đơn → quá `expires_at` (120s) → gửi `payment/callback` (`SUCCESS`) muộn | `CheckAndExpireOrder` chuyển đơn sang `EXPIRED`, không nhận tiền, trả về `EXPIRED` | Order 8 → `EXPIRED`, MQTT nhận `status: "EXPIRED"` | **PASS** |
| TC-07 | UC10, UC12, BR-07, BR-20 | Máy không ACK sau 60s từ lúc `PAID` | Tạo đơn → thanh toán `SUCCESS` (`PAID`) → không gửi `dispense/started` quá 60s → quét đơn | Đơn chuyển `DISPENSE_FAILED → REFUNDED` với lý do `DEVICE_NO_ACK`, hoàn đủ tiền, nhả chỗ giữ | Order 9 → `REFUNDED`, `reason: "DEVICE_NO_ACK"`, `refundAmount: 5000` | **PASS** |
| TC-08 | UC10, UC12, BR-08, BR-20 | Quá 30s nhả hàng không có kết quả | Tạo đơn → `PAID` → gửi `dispense/started` (`DISPENSING`) → không gửi `dispense/result` quá 30s → quét đơn | Đơn chuyển `DISPENSE_FAILED → REFUNDED` với lý do `DISPENSE_TIMEOUT`, hoàn đủ tiền | Order 10 → `REFUNDED`, `reason: "DISPENSE_TIMEOUT"`, `refundAmount: 5000` | **PASS** |
| TC-09 | BR-04 | Máy đang bảo trì từ chối bán hàng | Đổi máy `M02` sang `MAINTENANCE` qua REST → gửi `order/create` cho `M02` | Không tạo đơn, trả lỗi `MACHINE_NOT_ACTIVE` qua `vending/M02/order/status` | Nhận `{"error":{"code":"MACHINE_NOT_ACTIVE","message":"Máy đang bảo trì"}}` | **PASS** |
| TC-10 | UC11, BR-12 | Heartbeat `ONLINE` & LWT `OFFLINE` + cảnh báo ảo | Gửi `vending/M02/heartbeat` → kiểm tra `/api/machines` → gửi LWT `vending/M02/status` (`{"online":false}`) → kiểm tra `/api/machines` và `/api/alerts` | Sau heartbeat: `connection: "ONLINE"`; sau LWT: `connection: "OFFLINE"` và có cảnh báo ảo `MACHINE_OFFLINE` (`virtual: true`) | Đúng `ONLINE` (giờ `+07:00`) → sau LWT thành `OFFLINE` + alert `MACHINE_OFFLINE` (`virtual: true`) | **PASS** |

---

### 2.2. Nhóm B — Xác thực & Phân quyền (REST + JWT)

| Mã TC | Use Case / BR | Tên kịch bản | Endpoint / Thao tác | Kết quả mong đợi | Kết quả thực tế | Trạng thái |
|---|---|---|---|---|---|---|
| TC-11 | Hệ thống | Kiểm tra sức khỏe Server & DB | `GET /api/health` | `200 OK`, `{"status":"ok","database":"ok"}` | `200 OK`, `{"status":"ok","database":"ok"}` | **PASS** |
| TC-12 | UC01, BR-18 | Đăng nhập Admin và Nhân viên | `POST /api/auth/login` với `admin` và `staff1` | `200 OK`, trả về JWT token, `expiresAt` và thông tin role | Trả về token hợp lệ cho cả `ADMIN` và `STAFF` | **PASS** |
| TC-13 | BR-17 | Gọi API không có token | `GET /api/products` không gửi header `Authorization` | `401 Unauthorized` | `401 Unauthorized` | **PASS** |
| TC-14 | BR-17 | Nhân viên gọi API chỉ dành cho Admin | Dùng token `staff1` gọi endpoint quyền Admin (tạo phiếu bổ sung / báo cáo doanh thu) | `403 Forbidden` | `403 Forbidden` | **PASS** |

---

### 2.3. Nhóm C — Quản lý Sản phẩm, Máy, Khay & Cảnh báo (REST)

| Mã TC | Use Case / BR | Tên kịch bản | Endpoint / Thao tác | Kết quả mong đợi | Kết quả thực tế | Trạng thái |
|---|---|---|---|---|---|---|
| TC-15 | UC02, UC05 | Đọc danh sách sản phẩm, máy và khay | `GET /api/products`, `GET /api/machines`, `GET /api/machines/1/trays` | `200 OK`, trả đủ danh sách khớp dữ liệu DB | Trả về đúng sản phẩm, máy (`M01`, `M02`) và 6 khay của `M01` | **PASS** |
| TC-16 | UC07, BR-21 | Đọc và xử lý cảnh báo `JAMMED` | `GET /api/alerts?resolved=false&type=JAMMED` → `POST /api/alerts/{id}/resolve` | `200 OK`, cảnh báo được đánh dấu đã xử lý (`isResolved: true`), khay được mở khóa | Cảnh báo `JAMMED` từ TC-03 được resolve thành công | **PASS** |

---

### 2.4. Nhóm D — Phiếu bổ sung hàng / Restock (REST)

| Mã TC | Use Case / BR | Tên kịch bản | Endpoint / Thao tác | Kết quả mong đợi | Kết quả thực tế | Trạng thái |
|---|---|---|---|---|---|---|
| TC-17 | UC03, BR-15 | Xem gợi ý bổ sung hàng | `GET /api/restock/suggestions` | `200 OK`, máy có khay hết hàng xếp trước khay sắp hết | Trả về danh sách gợi ý đúng thứ tự khẩn cấp | **PASS** |
| TC-18 | UC03, BR-13 | Tạo và hủy phiếu bổ sung | `POST /api/restock-tickets` (`{machineId, staffId, note}`) → `POST /api/restock-tickets/{id}/cancel` | Tạo phiếu trạng thái `OPEN`, hủy thành công sang `CANCELLED` | Tạo phiếu và chuyển sang `CANCELLED` thành công | **PASS** |
| TC-19 | UC08, BR-14 | Thực hiện và xác nhận phiếu bổ sung | `POST /api/restock-tickets/{id}/start` → `POST /api/restock-tickets/{id}/confirm` bởi đúng nhân viên được giao | Chuyển `OPEN → IN_PROGRESS → DONE`; cộng tồn kho thực tế; tự đóng cảnh báo thiếu hàng | Chuyển trạng thái đầy đủ `OPEN → IN_PROGRESS → DONE` | **PASS** |
| TC-20 | BR-17 | Nhân viên thao tác phiếu của người khác | Nhân viên không phải người được giao gọi `start` / `confirm` | `403 Forbidden` ("Phiếu này không được giao cho bạn") | `403 Forbidden` đúng thông báo | **PASS** |

---

### 2.5. Nhóm E — Đơn hàng & Báo cáo doanh thu (REST)

| Mã TC | Use Case / BR | Tên kịch bản | Endpoint / Thao tác | Kết quả mong đợi | Kết quả thực tế | Trạng thái |
|---|---|---|---|---|---|---|
| TC-21 | UC06 | Tra cứu danh sách và chi tiết đơn hàng | `GET /api/orders?page=1&pageSize=10`, `GET /api/orders/{id}` | `200 OK`, phân trang đúng, chi tiết có thông tin thanh toán và hoàn tiền (nếu có) | Trả về đúng danh sách và chi tiết đơn | **PASS** |
| TC-22 | UC04 | Báo cáo doanh thu theo ngày / máy / sản phẩm | `GET /api/reports/revenue?groupBy=day\|machine\|product` | `200 OK`, chỉ tính đơn `COMPLETED` (không tính đơn `REFUNDED` / `EXPIRED`) | Trả về đúng số liệu cho cả 3 chế độ `day`, `machine`, `product` | **PASS** |

---

## 3. Kết quả Unit Test tự động (`Server.Tests`)

Chạy lệnh `dotnet test` trên toàn bộ solution: **54/54 Passed (0 Failed, 0 Skipped)**.

| Nhóm Test (`ServerRulesTests.cs`) | Phạm vi kiểm tra | Số ca | Kết quả |
|---|---|---|---|
| `OrderRulesTests` | Kiểm tra điều kiện tạo đơn (`CheckCanCreate`), thời hạn 120s (`ExpiresAtFor`), biên hết hạn (`IsPaymentOverdue`), lý do hoàn tiền quá hạn (`StaleRefundReason`), bảng chuyển trạng thái hợp lệ/không hợp lệ (`CanTransition`), đủ 8 trạng thái đơn | 27 | **PASS** |
| `AlertAndTrayRulesTests` | Ngưỡng cảnh báo `OUT_OF_STOCK` / `LOW_STOCK`, điều kiện khay bán được (`TrayRules.IsAvailable`) | 10 | **PASS** |
| `MachineRulesTests` | Tính trạng thái `ONLINE`/`OFFLINE` theo biên 60 giây (`null`, 30s, 60s, 61s) | 4 | **PASS** |
| `RestockRulesTests` | Điều kiện cần châm hàng (`NeedsRestock`), số lượng dự kiến (`PlannedQty`), kiểm tra vượt sức chứa (`WouldExceedCapacity`), chuyển trạng thái phiếu (`OPEN`/`IN_PROGRESS`/`DONE`/`CANCELLED`), sắp xếp gợi ý theo độ khẩn cấp (`BuildSuggestions`) | 13 | **PASS** |

---

## 4. Hạng mục kiểm thử giao diện thủ công trên Windows (WinForms)

Do ứng dụng WinForms (`DeviceSimulator` và `AdminApp`) chạy trên Windows, cần kiểm tra trực tiếp trên máy Windows theo các bước sau:

| Mã TC | Ứng dụng | Kịch bản kiểm tra thủ công | Trạng thái |
|---|---|---|---|
| UI-01 | `DeviceSimulator` | Khởi chạy mặc định (`M01` — 6 khay) và chạy máy thứ 2 với `--machine M02` (4 khay), xác nhận hiển thị đúng ảnh sản phẩm, giá và tồn kho | Chờ chạy trên Windows |
| UI-02 | `DeviceSimulator` | Chọn sản phẩm → hiển thị mã QR + đếm ngược 120s → bấm mô phỏng Thanh toán thành công → mô phỏng Nhả hàng OK / Kẹt hàng (`JAMMED`) | Chờ chạy trên Windows |
| UI-03 | `AdminApp` | Đăng nhập tài khoản `admin` (thấy đủ menu) và tài khoản `staff1` (ẩn các mục chỉ của Admin) | Chờ chạy trên Windows |
| UI-04 | `AdminApp` | Thao tác CRUD Sản phẩm, đổi trạng thái Máy/Khay, xem Cảnh báo tự làm mới mỗi 10s, tạo & xác nhận Phiếu bổ sung, xem Đơn hàng và Báo cáo doanh thu | Chờ chạy trên Windows |
