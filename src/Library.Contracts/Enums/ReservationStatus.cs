namespace Library.Contracts.Enums;

public enum ReservationStatus
{
    Pending = 0,    // Đang chờ Worker xử lý
    Reserved = 1,   // Đặt thành công, đã giữ sách
    Rejected = 2,   // Bị từ chối (hết sách hoặc vi phạm quy tắc)
    Borrowed = 3,   // Đã nhận/mượn sách
    Returned = 4,   // Đã hoàn trả sách
    Cancelled = 5,  // Độc giả chủ động hủy giữ chỗ
    Expired = 6     // Tự động hết hạn giữ chỗ do quá thời gian nhận sách
}
