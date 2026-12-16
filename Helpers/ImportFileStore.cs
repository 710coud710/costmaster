namespace costmaster.Helpers;

/// <summary>
/// Lưu file import tạm giữa bước Preview và Confirm: {folder}/{guid:N}.csv.
/// Token luôn là Guid nên không thể trỏ ra ngoài thư mục tạm (chống path traversal).
/// </summary>
public class ImportFileStore
{
    /// <summary>File tạm quá thời gian này bị coi là hết hạn và bị dọn.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(1);

    private readonly string _folder;

    public ImportFileStore(string folder) => _folder = folder;

    /// <summary>Lưu file upload, trả về token (Guid dạng "N").</summary>
    public async Task<string> SaveAsync(IFormFile file)
    {
        Directory.CreateDirectory(_folder);
        var token = Guid.NewGuid().ToString("N");
        await using var fs = new FileStream(PathOf(token), FileMode.CreateNew, FileAccess.Write);
        await file.CopyToAsync(fs);
        return token;
    }

    /// <summary>Đường dẫn file tạm còn hạn theo token; token sai định dạng / file không có / hết hạn → null.</summary>
    public string? Find(string? token)
    {
        if (!Guid.TryParseExact(token, "N", out var guid)) return null;
        var path = PathOf(guid.ToString("N"));
        if (!File.Exists(path)) return null;
        if (DateTime.UtcNow - File.GetLastWriteTimeUtc(path) > MaxAge)
        {
            TryDelete(path);
            return null;
        }
        return path;
    }

    /// <summary>
    /// Nhận file tạm để import thật: mở độc quyền (FileShare.None) và tự xóa khi đóng (DeleteOnClose),
    /// nên khi nhiều request Confirm cùng token chạy song song chỉ một request đọc được file.
    /// (File.Move không dùng được: trên Windows nhiều luồng cùng move một file vẫn có thể cùng "thành công".)
    /// Trả về null nếu token sai / file không còn / hết hạn / đang được request khác xử lý.
    /// </summary>
    public FileStream? Claim(string? token)
    {
        var path = Find(token);
        if (path is null) return null;
        try
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None, 4096,
                FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        }
        catch (IOException) { return null; }                // đang được mở / vừa bị xóa
        catch (UnauthorizedAccessException) { return null; } // đang chờ xóa
    }

    /// <summary>Xóa file tạm theo token (bỏ qua token không hợp lệ).</summary>
    public void Delete(string? token)
    {
        if (Guid.TryParseExact(token, "N", out var guid)) TryDelete(PathOf(guid.ToString("N")));
    }

    /// <summary>Xóa các file tạm cũ hơn <see cref="MaxAge"/>.</summary>
    public void CleanupExpired()
    {
        if (!Directory.Exists(_folder)) return;
        var limit = DateTime.UtcNow - MaxAge;
        foreach (var path in Directory.EnumerateFiles(_folder, "*.csv"))
        {
            if (File.GetLastWriteTimeUtc(path) < limit) TryDelete(path);
        }
    }

    private string PathOf(string token) => Path.Combine(_folder, token + ".csv");

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { /* đang bị khóa: lần dọn sau sẽ xóa */ }
        catch (UnauthorizedAccessException) { }
    }
}
