using QES.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace QES.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Item> Items => Set<Item>();
    public DbSet<MaterialItem> MaterialItems => Set<MaterialItem>();
    public DbSet<Station> Stations => Set<Station>();
    public DbSet<StationCostHistory> StationCostHistories => Set<StationCostHistory>();
    public DbSet<WoConfig> WoConfigs => Set<WoConfig>();
    public DbSet<ResultCost> ResultCosts => Set<ResultCost>();
    public DbSet<SystemConfig> SystemConfigs => Set<SystemConfig>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Lưu UTC; khi đọc ra gắn Kind = Utc để JSON có hậu tố "Z".
        builder.Properties<DateTime>().HaveConversion<UtcConverter>().HaveColumnType("datetime");
        builder.Properties<DateTime?>().HaveConversion<UtcConverter>().HaveColumnType("datetime");
    }

    protected override void OnModelCreating(ModelBuilder mb)
    {
        // Không khai báo quan hệ / FK: các cột *_id chỉ lưu Id.
        mb.Entity<Item>(b =>
        {
            b.ToTable("item");
            b.Property(x => x.Id).HasColumnName("Id");
            b.Property(x => x.ItemNo).HasColumnName("Item_no").HasMaxLength(50).IsRequired();
            b.Property(x => x.Revision).HasColumnName("revision");
            b.Property(x => x.DwgNo).HasColumnName("dwg_no").HasMaxLength(50);
            b.Property(x => x.Description).HasColumnName("description").HasMaxLength(255);
            b.Property(x => x.CreateAt).HasColumnName("create_at");
            b.Property(x => x.UpdateAt).HasColumnName("update_at");
            b.HasIndex(x => new { x.ItemNo, x.Revision }).IsUnique().HasDatabaseName("UQ_item_Item_no_revision");
        });

        mb.Entity<MaterialItem>(b =>
        {
            b.ToTable("material_item");
            b.Property(x => x.Id).HasColumnName("Id");
            b.Property(x => x.ItemId).HasColumnName("Item_id");
            b.Property(x => x.MaterialNo).HasColumnName("material_no").HasMaxLength(50).IsRequired();
            b.Property(x => x.Weight).HasColumnName("weight").HasPrecision(18, 6);
            b.Property(x => x.Bom).HasColumnName("bom").HasPrecision(18, 6);
            b.Property(x => x.CreateAt).HasColumnName("create_at");
            b.Property(x => x.UpdateAt).HasColumnName("update_at");
            b.HasIndex(x => x.ItemId);
            b.HasIndex(x => new { x.ItemId, x.MaterialNo }).IsUnique();
        });

        mb.Entity<Station>(b =>
        {
            b.ToTable("station");
            b.Property(x => x.Id).HasColumnName("Id");
            b.Property(x => x.StationCode).HasColumnName("station_code").HasMaxLength(50).IsRequired();
            b.Property(x => x.StationName).HasColumnName("station_name").HasMaxLength(100).IsRequired();
            b.Property(x => x.Description).HasColumnName("description").HasMaxLength(255);
            b.Property(x => x.IsActive).HasColumnName("isactive");
            b.Property(x => x.CreateAt).HasColumnName("create_at");
            b.Property(x => x.UpdateAt).HasColumnName("update_at");
            b.HasIndex(x => x.StationCode).IsUnique();
        });

        mb.Entity<StationCostHistory>(b =>
        {
            b.ToTable("station_cost_history");
            b.Property(x => x.Id).HasColumnName("Id");
            b.Property(x => x.StationId).HasColumnName("station_id");
            b.Property(x => x.StationCost).HasColumnName("station_cost").HasPrecision(28, 16);
            b.Property(x => x.IsActivate).HasColumnName("is_activate");
            b.Property(x => x.CreateAt).HasColumnName("create_at");
            b.Property(x => x.CreateBy).HasColumnName("create_by").HasMaxLength(100).IsRequired();
            b.HasIndex(x => new { x.StationId, x.CreateAt }).HasDatabaseName("IX_station_cost_history_station_create_at");
            // Mỗi trạm tối đa 1 giá đang áp dụng (index lọc trong script).
            b.HasIndex(x => x.StationId).IsUnique().HasFilter("[is_activate] = 1")
                .HasDatabaseName(StationCostHistory.ActiveIndexName);
        });

        mb.Entity<WoConfig>(b =>
        {
            b.ToTable("wo_config");
            b.Property(x => x.Id).HasColumnName("Id");
            b.Property(x => x.ItemId).HasColumnName("item_id");
            b.Property(x => x.StationId).HasColumnName("station_id");
            b.Property(x => x.Time).HasColumnName("time").HasPrecision(10, 4);
            b.Property(x => x.CreateAt).HasColumnName("create_at");
            b.Property(x => x.UpdateAt).HasColumnName("update_at");
            b.HasIndex(x => new { x.ItemId, x.StationId }).IsUnique();
            b.HasIndex(x => x.StationId);
        });

        mb.Entity<ResultCost>(b =>
        {
            b.ToTable("results_cost");
            b.Property(x => x.Id).HasColumnName("Id");
            b.Property(x => x.ItemId).HasColumnName("item_id");
            b.Property(x => x.MaterialCost).HasColumnName("material_cost").HasPrecision(18, 2);
            b.Property(x => x.LaborCost).HasColumnName("labor_cost").HasPrecision(18, 2);
            b.Property(x => x.ProcessCost).HasColumnName("process_cost").HasPrecision(18, 2);
            b.Property(x => x.CreateAt).HasColumnName("create_at");
            b.Property(x => x.CreateBy).HasColumnName("create_by").HasMaxLength(100);
            b.Property(x => x.CalcData).HasColumnName("calc_data");
            b.HasIndex(x => x.ItemId).IsUnique();
            b.HasIndex(x => x.CreateAt);
        });

        mb.Entity<SystemConfig>(b =>
        {
            b.ToTable("system_config");
            b.Property(x => x.Id).HasColumnName("Id");
            b.Property(x => x.Key).HasColumnName("config_key").HasMaxLength(50).IsRequired();
            b.Property(x => x.Value).HasColumnName("config_value").HasPrecision(18, 6);
            b.Property(x => x.CreateAt).HasColumnName("create_at");
            b.Property(x => x.CreateBy).HasColumnName("create_by").HasMaxLength(100).IsRequired();
            b.HasIndex(x => new { x.Key, x.CreateAt });
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        foreach (var e in ChangeTracker.Entries<BaseEntity>())
        {
            if (e.State == EntityState.Added) e.Entity.CreateAt = now;
            else if (e.State == EntityState.Modified)
            {
                e.Property(x => x.CreateAt).IsModified = false;
                e.Entity.UpdateAt = now;
            }
        }
        return base.SaveChangesAsync(ct);
    }

    private class UtcConverter() : ValueConverter<DateTime, DateTime>(
        v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
