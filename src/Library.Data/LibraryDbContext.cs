using Library.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Library.Data;

public class LibraryDbContext : DbContext
{
    private static readonly DateTime SeedTimestampUtc = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    // Fixed ICTU Seed User GUIDs (5 Readers + 1 Librarian)
    public static readonly Guid SeedUser1Id = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid SeedUser2Id = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid SeedUser3Id = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid SeedUser4Id = Guid.Parse("44444444-4444-4444-4444-444444444444");
    public static readonly Guid SeedUser5Id = Guid.Parse("55555555-5555-5555-5555-555555555555");
    public static readonly Guid SeedLibrarianId = Guid.Parse("99999999-9999-9999-9999-999999999999");

    // Fixed Seed Book GUIDs (8 CS & Distributed Systems Books)
    public static readonly Guid SeedBook1Id = Guid.Parse("bbbbbbbb-0001-0000-0000-000000000001");
    public static readonly Guid SeedBook2Id = Guid.Parse("bbbbbbbb-0002-0000-0000-000000000002");
    public static readonly Guid SeedBook3Id = Guid.Parse("bbbbbbbb-0003-0000-0000-000000000003");
    public static readonly Guid SeedBook4Id = Guid.Parse("bbbbbbbb-0004-0000-0000-000000000004");
    public static readonly Guid SeedBook5Id = Guid.Parse("bbbbbbbb-0005-0000-0000-000000000005");
    public static readonly Guid SeedBook6Id = Guid.Parse("bbbbbbbb-0006-0000-0000-000000000006");
    public static readonly Guid SeedBook7Id = Guid.Parse("bbbbbbbb-0007-0000-0000-000000000007");
    public static readonly Guid SeedBook8Id = Guid.Parse("bbbbbbbb-0008-0000-0000-000000000008");

    public LibraryDbContext(DbContextOptions<LibraryDbContext> options) : base(options)
    {
    }

    public DbSet<Book> Books => Set<Book>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Book>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.Title).IsRequired().HasMaxLength(250);
            b.Property(x => x.Author).IsRequired().HasMaxLength(200);
            b.Property(x => x.Isbn).HasMaxLength(50);
            b.Property(x => x.Category).HasMaxLength(100);
            b.HasIndex(x => x.Isbn).IsUnique();
            b.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Books_TotalCopies_Positive", "\"TotalCopies\" >= 1");
                t.HasCheckConstraint("CK_Books_AvailableCopies_Range", "\"AvailableCopies\" >= 0 AND \"AvailableCopies\" <= \"TotalCopies\"");
            });
        });

        modelBuilder.Entity<User>(u =>
        {
            u.HasKey(x => x.Id);
            u.Property(x => x.FullName).IsRequired().HasMaxLength(150);
            u.Property(x => x.Email).IsRequired().HasMaxLength(150);
            u.Property(x => x.StudentCode).IsRequired().HasMaxLength(50);
            u.Property(x => x.Role).IsRequired().HasMaxLength(30);
            u.HasIndex(x => x.StudentCode).IsUnique();
            u.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<Reservation>(r =>
        {
            r.HasKey(x => x.Id);
            r.Property(x => x.Status).HasConversion<int>();
            r.Property(x => x.Priority).HasDefaultValue(1);
            r.Property(x => x.RejectReason).HasMaxLength(500);
            r.Property(x => x.CorrelationId).HasMaxLength(100);
            r.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Reservations_Priority_Range", "\"Priority\" >= 1 AND \"Priority\" <= 3");
            });

            r.HasOne(x => x.Book)
                .WithMany(b => b.Reservations)
                .HasForeignKey(x => x.BookId)
                .OnDelete(DeleteBehavior.Restrict);

            r.HasOne(x => x.User)
                .WithMany(u => u.Reservations)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            r.HasIndex(x => x.Status);
            r.HasIndex(x => new { x.UserId, x.Status });
            r.HasIndex(x => new { x.BookId, x.Status });
            r.HasIndex(x => new { x.Status, x.ExpiresAt });
        });

        modelBuilder.Entity<OutboxMessage>(o =>
        {
            o.HasKey(x => x.Id);
            o.Property(x => x.EventType).IsRequired().HasMaxLength(120);
            o.Property(x => x.Destination).IsRequired().HasMaxLength(150);
            o.Property(x => x.RoutingKey).IsRequired().HasMaxLength(150);
            o.Property(x => x.Payload).IsRequired();
            o.Property(x => x.Priority).HasDefaultValue((byte)1);
            o.Property(x => x.CorrelationId).HasMaxLength(100);
            o.Property(x => x.LastError).HasMaxLength(1000);
            o.HasIndex(x => x.CreatedAtUtc)
                .HasFilter("\"ProcessedAtUtc\" IS NULL");
        });

        modelBuilder.Entity<ProcessedMessage>(p =>
        {
            p.HasKey(x => new { x.MessageId, x.ConsumerName });
            p.Property(x => x.ConsumerName).IsRequired().HasMaxLength(100);
            p.Property(x => x.CorrelationId).HasMaxLength(100);
            p.HasIndex(x => x.ProcessedAtUtc);
        });

        modelBuilder.Entity<AuditLog>(a =>
        {
            a.HasKey(x => x.Id);
            a.Property(x => x.EventType).IsRequired().HasMaxLength(100);
            a.Property(x => x.RoutingKey).IsRequired().HasMaxLength(120);
            a.Property(x => x.Actor).IsRequired().HasMaxLength(100);
            a.Property(x => x.Summary).IsRequired().HasMaxLength(500);
            a.Property(x => x.CorrelationId).HasMaxLength(100);
            a.HasIndex(x => x.EventId).IsUnique();
            a.HasIndex(x => x.OccurredAtUtc);
            a.HasIndex(x => x.CorrelationId);
        });

        SeedInitialData(modelBuilder);
    }

    private static void SeedInitialData(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>().HasData(
            new User
            {
                Id = SeedUser1Id,
                FullName = "Nguyễn Tuấn Đạt",
                Email = "dtc245200452@ictu.edu.vn",
                StudentCode = "DTC245200452",
                Role = "Reader",
                CreatedAt = SeedTimestampUtc
            },
            new User
            {
                Id = SeedUser2Id,
                FullName = "Trần Minh Quân",
                Email = "dtc245200453@ictu.edu.vn",
                StudentCode = "DTC245200453",
                Role = "Reader",
                CreatedAt = SeedTimestampUtc
            },
            new User
            {
                Id = SeedUser3Id,
                FullName = "Lê Thị Hồng Nhung",
                Email = "dtc245200454@ictu.edu.vn",
                StudentCode = "DTC245200454",
                Role = "Reader",
                CreatedAt = SeedTimestampUtc
            },
            new User
            {
                Id = SeedUser4Id,
                FullName = "Phạm Quang Huy",
                Email = "dtc245200455@ictu.edu.vn",
                StudentCode = "DTC245200455",
                Role = "Reader",
                CreatedAt = SeedTimestampUtc
            },
            new User
            {
                Id = SeedUser5Id,
                FullName = "Vũ Ngọc Ánh",
                Email = "dtc245200456@ictu.edu.vn",
                StudentCode = "DTC245200456",
                Role = "Reader",
                CreatedAt = SeedTimestampUtc
            },
            new User
            {
                Id = SeedLibrarianId,
                FullName = "Thủ thư Thư viện ICTU",
                Email = "librarian@ictu.edu.vn",
                StudentCode = "LIB-ICTU-001",
                Role = "Librarian",
                CreatedAt = SeedTimestampUtc
            }
        );

        modelBuilder.Entity<Book>().HasData(
            new Book
            {
                Id = SeedBook1Id,
                Title = "Designing Data-Intensive Applications",
                Author = "Martin Kleppmann",
                Isbn = "978-1449373320",
                Category = "Distributed Systems",
                Description = "Cẩm nang toàn diện về hệ thống phân tán, sao chép dữ liệu, phân mảnh, đồng thuận và xử lý dòng sự kiện tin cậy.",
                PublishYear = 2017,
                TotalCopies = 3,
                AvailableCopies = 3,
                CreatedAt = SeedTimestampUtc,
                UpdatedAt = SeedTimestampUtc
            },
            new Book
            {
                Id = SeedBook2Id,
                Title = "Clean Architecture: A Craftsman's Guide",
                Author = "Robert C. Martin",
                Isbn = "978-0134494164",
                Category = "Software Engineering",
                Description = "Nguyên lý kiến trúc phần mềm sạch, tách biệt ranh giới nghiệp vụ và thiết kế hướng thành phần bền vững.",
                PublishYear = 2017,
                TotalCopies = 2,
                AvailableCopies = 2,
                CreatedAt = SeedTimestampUtc,
                UpdatedAt = SeedTimestampUtc
            },
            new Book
            {
                Id = SeedBook3Id,
                Title = "The Pragmatic Programmer (20th Anniversary)",
                Author = "David Thomas, Andrew Hunt",
                Isbn = "978-0135957059",
                Category = "Software Engineering",
                Description = "Kinh điển thực hành kỹ nghệ phần mềm hiện đại. Đầu sách chỉ có 1 bản duy nhất để kiểm thử tranh chấp đồng thời (Race Condition).",
                PublishYear = 2019,
                TotalCopies = 1,
                AvailableCopies = 1,
                CreatedAt = SeedTimestampUtc,
                UpdatedAt = SeedTimestampUtc
            },
            new Book
            {
                Id = SeedBook4Id,
                Title = "Building Microservices: Designing Fine-Grained Systems",
                Author = "Sam Newman",
                Isbn = "978-1492034025",
                Category = "Architecture",
                Description = "Hướng dẫn thực chiến xây dựng, triển khai, giám sát và cô lập lỗi cho hệ thống vi dịch vụ phân tán.",
                PublishYear = 2021,
                TotalCopies = 4,
                AvailableCopies = 4,
                CreatedAt = SeedTimestampUtc,
                UpdatedAt = SeedTimestampUtc
            },
            new Book
            {
                Id = SeedBook5Id,
                Title = "Database System Concepts (7th Edition)",
                Author = "Abraham Silberschatz, Henry F. Korth",
                Isbn = "978-0078022159",
                Category = "Database",
                Description = "Giáo trình kinh điển về hệ quản trị cơ sở dữ liệu, kiểm soát tương tranh, giao dịch ACID và phục hồi dữ liệu.",
                PublishYear = 2019,
                TotalCopies = 2,
                AvailableCopies = 2,
                CreatedAt = SeedTimestampUtc,
                UpdatedAt = SeedTimestampUtc
            },
            new Book
            {
                Id = SeedBook6Id,
                Title = "Distributed Systems: Principles and Paradigms (3rd Edition)",
                Author = "Andrew S. Tanenbaum, Maarten van Steen",
                Isbn = "978-1543057386",
                Category = "Distributed Systems",
                Description = "Giáo trình nền tảng về kiến trúc phân tán, truyền thông RPC/MOM, đồng bộ hóa, sao lưu và chịu lỗi.",
                PublishYear = 2021,
                TotalCopies = 3,
                AvailableCopies = 3,
                CreatedAt = SeedTimestampUtc,
                UpdatedAt = SeedTimestampUtc
            },
            new Book
            {
                Id = SeedBook7Id,
                Title = "Software Architecture in Practice (4th Edition)",
                Author = "Len Bass, Paul Clements, Rick Kazman",
                Isbn = "978-0136886099",
                Category = "Architecture",
                Description = "Phân tích thuộc tính chất lượng hệ thống (Availability, Scalability, Security) và các mẫu quyết định kiến trúc.",
                PublishYear = 2021,
                TotalCopies = 2,
                AvailableCopies = 2,
                CreatedAt = SeedTimestampUtc,
                UpdatedAt = SeedTimestampUtc
            },
            new Book
            {
                Id = SeedBook8Id,
                Title = "Enterprise Integration Patterns",
                Author = "Gregor Hohpe, Bobby Woolf",
                Isbn = "978-0321200686",
                Category = "Messaging & Integration",
                Description = "Tập hợp các mẫu tích hợp hướng thông điệp bất đồng bộ, hàng đợi công việc, Pub/Sub, Dead-Letter Channel và Idempotent Receiver.",
                PublishYear = 2003,
                TotalCopies = 2,
                AvailableCopies = 2,
                CreatedAt = SeedTimestampUtc,
                UpdatedAt = SeedTimestampUtc
            }
        );
    }
}
