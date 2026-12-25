namespace Library.Contracts.Serialization;

/// <summary>
/// Loại bỏ ký tự xuống dòng (\r, \n) trước khi ghi dữ liệu đầu vào ra log để chống Log Forging (CWE-117).
/// </summary>
public static class LogSanitizer
{
    public static string Clean(string? value, int maxLength = 128)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var sanitized = value
            .Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", string.Empty, StringComparison.Ordinal);

        return sanitized.Length > maxLength ? sanitized[..maxLength] : sanitized;
    }
}
