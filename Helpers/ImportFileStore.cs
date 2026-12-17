using costmaster.Services;

namespace costmaster.Helpers;

/// <summary>
/// Lưu file import tạm giữa bước Preview và Confirm: {folder}/{guid:N}.csv hoặc .xlsx (giữ phần mở rộng để biết cách đọc).
/// Token luôn là Guid và phần mở rộng chỉ lấy từ danh sách cố định nên không thể trỏ ra ngoài thư mục tạm (chống path traversal).
/// </summary>
public class ImportFileStore
{
    /// <summary>File tạm quá thời gian này bị coi là hết hạn và bị dọn.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(1);

    private readonly string _folder;

    public ImportFileStore(string folder) => _folder = folder;

    /// <summary>Lưu file upload, trả về token (Guid dạng "N"). <paramref name="extension"/> phải nằm trong <see cref="ImportFileReader.Extensions"/>.</summary>
    public async Task<string> SaveAsync(IFormFile file, string extension)
    {
        var ext = ImportFileReader.Extensions.FirstOrDefault(e => e.Equals(extension, StringComparison.OrdinalIgnoreCase))
                  ?? throw new ArgumentException($"Phần mở rộng không hỗ trợ: {extension}", nameof(extension));
        Directory.CreateDirectory(_folder);
        var token = Guid.NewGuid().ToString("N");
        await using var fs = new FileStream(PathOf(token, ext), FileMode.CreateNew, FileAccess.Write);
        await file.CopyToAsync(fs);
        return token;
    }

    /// <summary>Đường dẫn file tạm còn hạn theo token; token sai định dạng / file không có / hết hạn → null.</summary>
    public string? Find(string? token)
    {
        if (!Guid.TryParseExact(token, "N", out var guid)) return null;
        foreach (var ext in ImportFileReader.Extensions)
        {
            var path = PathOf(guid.ToString("N"), ext);
            if (!File.Exists(path)) continue;
            if (DateTime.UtcNow - File.GetLastWriteTimeUtc(path) > MaxAge)
            {
                TryDelete(path);
                return null;
            }
            return path;
        }
        return null;
    }

    /// <summary>
    /// Nhận file tạm để import thật: mở độc quyền (FileShare.None) và tự xóa khi đóng (DeleteOnClose),
    /// nên khi nhiều request Confirm cùng token chạy song song chỉ một request đọc được file.
    /// (File.Move không dùng được: trên Windows nhiều luồng cùng move một file vẫn có thể cùng "thành công".)
    /// Phần mở rộng của file: Path.GetExtension(stream.Name).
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
        if (!Guid.TryParseExact(token, "N", out var guid)) return;
        foreach (var ext in ImportFileReader.Extensions) TryDelete(PathOf(guid.ToString("N"), ext));
    }

    /// <summary>Xóa các file tạm cũ hơn <see cref="MaxAge"/>.</summary>
    public void CleanupExpired()
    {
        if (!Directory.Exists(_folder)) return;
        var limit = DateTime.UtcNow - MaxAge;
        foreach (var ext in ImportFileReader.Extensions)
        foreach (var path in Directory.EnumerateFiles(_folder, "*" + ext))
        {
            if (File.GetLastWriteTimeUtc(path) < limit) TryDelete(path);
        }
    }

    private string PathOf(string token, string ext) => Path.Combine(_folder, token + ext);

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { /* đang bị khóa: lần dọn sau sẽ xóa */ }
        catch (UnauthorizedAccessException) { }
    }
}
