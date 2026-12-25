using Library.Api.Auth;
using Library.Contracts.DTOs;
using Library.Contracts.Serialization;
using Library.Data;
using Library.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Library.Api.Endpoints;

public static class BookEndpoints
{
    public static RouteGroupBuilder MapBookEndpoints(this RouteGroupBuilder group)
    {
        // GET /books - Tra cứu danh sách sách (hỗ trợ lọc search và category)
        group.MapGet("/", async (LibraryDbContext db, string? search, string? category, ILogger<Program> logger) =>
        {
            logger.LogInformation(
                "Handling GET /books with search='{Search}', category='{Category}'",
                LogSanitizer.Clean(search),
                LogSanitizer.Clean(category));

            var query = db.Books.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(b =>
                    b.Title.ToLower().Contains(term) ||
                    b.Author.ToLower().Contains(term) ||
                    (b.Isbn != null && b.Isbn.ToLower().Contains(term)));
            }

            if (!string.IsNullOrWhiteSpace(category))
            {
                var cat = category.Trim().ToLower();
                query = query.Where(b => b.Category != null && b.Category.ToLower() == cat);
            }

            var books = await query
                .OrderBy(b => b.Title)
                .Select(b => new BookListDto(
                    b.Id,
                    b.Title,
                    b.Author,
                    b.Isbn,
                    b.Category,
                    b.PublishYear,
                    b.TotalCopies,
                    b.AvailableCopies
                ))
                .ToListAsync();

            return Results.Ok(books);
        })
        .WithName("GetBooks")
        .WithSummary("Tra cứu danh sách sách và số bản khả dụng")
        .Produces<List<BookListDto>>(StatusCodes.Status200OK);

        // GET /books/categories - Lấy danh sách thể loại động từ DB
        group.MapGet("/categories", async (LibraryDbContext db) =>
        {
            var categories = await db.Books
                .AsNoTracking()
                .Where(b => b.Category != null && b.Category != "")
                .Select(b => b.Category!)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            return Results.Ok(categories);
        })
        .WithName("GetBookCategories")
        .WithSummary("Lấy danh sách thể loại sách hiện có trong thư viện")
        .Produces<List<string>>(StatusCodes.Status200OK);

        // GET /books/{id} - Tra cứu chi tiết sách
        group.MapGet("/{id:guid}", async (Guid id, LibraryDbContext db, ILogger<Program> logger) =>
        {
            logger.LogInformation("Handling GET /books/{Id}", id);

            var book = await db.Books.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id);
            if (book is null)
            {
                logger.LogWarning("Book {Id} not found", id);
                return Results.NotFound(new { message = $"Không tìm thấy sách với mã: {id}" });
            }

            var dto = new BookDetailDto(
                book.Id,
                book.Title,
                book.Author,
                book.Isbn,
                book.Category,
                book.Description,
                book.PublishYear,
                book.TotalCopies,
                book.AvailableCopies
            );

            return Results.Ok(dto);
        })
        .WithName("GetBookById")
        .WithSummary("Tra cứu chi tiết một cuốn sách")
        .Produces<BookDetailDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        // POST /books - Thủ thư thêm đầu sách mới (Yêu cầu quyền Librarian)
        group.MapPost("/", async (CreateBookRequest request, LibraryDbContext db, ILogger<Program> logger) =>
        {
            if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Author))
            {
                return Results.BadRequest(new { message = "Tên sách và tác giả không được để trống." });
            }

            if (request.TotalCopies < 1)
            {
                return Results.BadRequest(new { message = "Tổng số bản sách phải lớn hơn hoặc bằng 1." });
            }

            var cleanIsbn = string.IsNullOrWhiteSpace(request.Isbn) ? null : request.Isbn.Trim();
            if (cleanIsbn is not null)
            {
                var exists = await db.Books.AnyAsync(b => b.Isbn == cleanIsbn);
                if (exists)
                {
                    return Results.Conflict(new { message = $"ISBN '{cleanIsbn}' đã tồn tại trong thư viện." });
                }
            }

            var now = DateTime.UtcNow;
            var book = new Book
            {
                Id = Guid.NewGuid(),
                Title = request.Title.Trim(),
                Author = request.Author.Trim(),
                Isbn = cleanIsbn,
                Category = string.IsNullOrWhiteSpace(request.Category) ? "General" : request.Category.Trim(),
                Description = request.Description?.Trim(),
                PublishYear = request.PublishYear > 1900 ? request.PublishYear : now.Year,
                TotalCopies = request.TotalCopies,
                AvailableCopies = request.TotalCopies,
                CreatedAt = now,
                UpdatedAt = now
            };

            db.Books.Add(book);
            await db.SaveChangesAsync();

            logger.LogInformation(
                "Librarian added new book {BookId}: {Title} ({TotalCopies} copies)",
                book.Id,
                LogSanitizer.Clean(book.Title),
                book.TotalCopies);

            var dto = new BookDetailDto(
                book.Id,
                book.Title,
                book.Author,
                book.Isbn,
                book.Category,
                book.Description,
                book.PublishYear,
                book.TotalCopies,
                book.AvailableCopies
            );

            return Results.Created($"/books/{book.Id}", dto);
        })
        .RequireAuthorization(LibrarianAuthConstants.PolicyName)
        .WithName("CreateBook")
        .WithSummary("Thủ thư thêm đầu sách mới vào kho thư viện")
        .Produces<BookDetailDto>(StatusCodes.Status201Created)
        .Produces(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status409Conflict);

        return group;
    }
}
