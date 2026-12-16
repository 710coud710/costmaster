namespace costmaster.Services.Interfaces;

/// <summary>Người dùng đang thao tác (ghi vào create_by).</summary>
public interface ICurrentUser
{
    string Name { get; }
}
