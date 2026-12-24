using System.Globalization;
using System.Text;
using Library.Contracts.Enums;
using Library.Data;
using Library.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Library.Api.Graphql;

public sealed record GraphqlRequest(string? Query, Dictionary<string, object?>? Variables = null);

public sealed record GraphqlError(string Message);

public sealed record GraphqlResponse(
    Dictionary<string, object?>? Data,
    List<GraphqlError>? Errors = null);

/// <summary>
/// Bộ thực thi GraphQL tối giản (phong cách Bài 4 - không phụ thuộc gói NuGet ngoài),
/// hỗ trợ chọn trường động và truy vấn lồng quan hệ cho Books, Users, Reservations và Summary.
/// </summary>
public sealed class LibraryGraphqlExecutor
{
    private const int MaxQueryLength = 4096;
    private const int MaxDepth = 5;
    private const int MaxTotalNodes = 50;
    private const int MaxCollectionLimit = 100;

    private readonly LibraryDbContext _db;

    public LibraryGraphqlExecutor(LibraryDbContext db)
    {
        _db = db;
    }

    public async Task<GraphqlResponse> ExecuteAsync(string? query, bool isLibrarian = false, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return new GraphqlResponse(null, [new GraphqlError("Truy vấn GraphQL (query) không được để trống.")]);
        }

        if (query.Length > MaxQueryLength)
        {
            return new GraphqlResponse(null, [new GraphqlError($"Truy vấn GraphQL vượt quá giới hạn cho phép ({MaxQueryLength} ký tự).")]);
        }

        List<SelectionNode> rootFields;
        try
        {
            var parser = new SimpleGraphqlParser(query, MaxDepth, MaxTotalNodes);
            rootFields = parser.ParseDocument();
        }
        catch (FormatException ex)
        {
            return new GraphqlResponse(null, [new GraphqlError(ex.Message)]);
        }

        if (rootFields.Count == 0)
        {
            return new GraphqlResponse(null, [new GraphqlError("Không tìm thấy trường truy vấn hợp lệ nào trong query.")]);
        }

        var data = new Dictionary<string, object?>();
        var errors = new List<GraphqlError>();

        foreach (var field in rootFields)
        {
            try
            {
                if ((field.Name == "summary" || field.Name == "users") && !isLibrarian)
                {
                    throw new UnauthorizedAccessException($"Trường '{field.Name}' yêu cầu quyền Thủ thư (JWT Bearer hoặc X-Api-Key).");
                }

                data[field.Name] = field.Name switch
                {
                    "books" => await ResolveBooksAsync(field, ct),
                    "book" => await ResolveBookByIdAsync(field, ct),
                    "users" => await ResolveUsersAsync(field, ct),
                    "reservations" => await ResolveReservationsAsync(field, ct),
                    "summary" => await ResolveSummaryAsync(field, ct),
                    _ => throw new InvalidOperationException(
                        $"Trường gốc '{field.Name}' không tồn tại. Các trường hợp lệ: books, book, users, reservations, summary.")
                };
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or UnauthorizedAccessException)
            {
                errors.Add(new GraphqlError(ex.Message));
            }
        }

        return errors.Count > 0
            ? new GraphqlResponse(data.Count > 0 ? data : null, errors)
            : new GraphqlResponse(data);
    }

    private async Task<List<Dictionary<string, object?>>> ResolveBooksAsync(SelectionNode node, CancellationToken ct)
    {
        EnsureSubSelections(node, "books");
        var includeReservations = node.Children.Any(c => c.Name == "reservations");

        IQueryable<Book> query = _db.Books.AsNoTrackingWithIdentityResolution();
        if (includeReservations)
        {
            query = query.Include(b => b.Reservations).ThenInclude(r => r.User);
        }

        if (TryGetStringArg(node, "search", out var search) && !string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim().ToLowerInvariant();
            query = query.Where(b =>
                b.Title.ToLower().Contains(keyword) ||
                b.Author.ToLower().Contains(keyword) ||
                (b.Isbn != null && b.Isbn.ToLower().Contains(keyword)));
        }

        if (TryGetStringArg(node, "category", out var category) && !string.IsNullOrWhiteSpace(category))
        {
            query = query.Where(b => b.Category == category.Trim());
        }

        if (TryGetBoolArg(node, "availableOnly", out var availableOnly) && availableOnly)
        {
            query = query.Where(b => b.AvailableCopies > 0);
        }

        var limit = MaxCollectionLimit;
        if (TryGetIntArg(node, "limit", out var customLimit))
        {
            limit = Math.Clamp(customLimit, 1, MaxCollectionLimit);
        }

        var books = await query.OrderBy(b => b.Title).Take(limit).ToListAsync(ct);
        return books.Select(b => ProjectBook(b, node.Children)).ToList();
    }

    private async Task<Dictionary<string, object?>?> ResolveBookByIdAsync(SelectionNode node, CancellationToken ct)
    {
        EnsureSubSelections(node, "book");
        if (!TryGetStringArg(node, "id", out var idRaw) || !Guid.TryParse(idRaw, out var bookId))
        {
            throw new ArgumentException("Trường 'book' yêu cầu tham số 'id' dạng GUID hợp lệ.");
        }

        var includeReservations = node.Children.Any(c => c.Name == "reservations");
        IQueryable<Book> query = _db.Books.AsNoTrackingWithIdentityResolution();
        if (includeReservations)
        {
            query = query.Include(b => b.Reservations).ThenInclude(r => r.User);
        }

        var book = await query.FirstOrDefaultAsync(b => b.Id == bookId, ct);
        return book is null ? null : ProjectBook(book, node.Children);
    }

    private async Task<List<Dictionary<string, object?>>> ResolveUsersAsync(SelectionNode node, CancellationToken ct)
    {
        EnsureSubSelections(node, "users");
        var includeReservations = node.Children.Any(c => c.Name == "reservations");

        IQueryable<User> query = _db.Users.AsNoTrackingWithIdentityResolution();
        if (includeReservations)
        {
            query = query.Include(u => u.Reservations).ThenInclude(r => r.Book);
        }

        if (TryGetStringArg(node, "role", out var role) && !string.IsNullOrWhiteSpace(role))
        {
            query = query.Where(u => u.Role == role.Trim());
        }

        var limit = MaxCollectionLimit;
        if (TryGetIntArg(node, "limit", out var customLimit))
        {
            limit = Math.Clamp(customLimit, 1, MaxCollectionLimit);
        }

        var users = await query.OrderBy(u => u.StudentCode).Take(limit).ToListAsync(ct);
        return users.Select(u => ProjectUser(u, node.Children)).ToList();
    }

    private async Task<List<Dictionary<string, object?>>> ResolveReservationsAsync(SelectionNode node, CancellationToken ct)
    {
        EnsureSubSelections(node, "reservations");
        var includeBook = node.Children.Any(c => c.Name == "book");
        var includeUser = node.Children.Any(c => c.Name == "user");

        IQueryable<Reservation> query = _db.Reservations.AsNoTracking();
        if (includeBook) query = query.Include(r => r.Book);
        if (includeUser) query = query.Include(r => r.User);

        if (TryGetStringArg(node, "status", out var statusRaw) && !string.IsNullOrWhiteSpace(statusRaw))
        {
            if (!Enum.TryParse<ReservationStatus>(statusRaw.Trim(), ignoreCase: true, out var statusVal))
            {
                throw new ArgumentException($"Giá trị status '{statusRaw}' không hợp lệ.");
            }
            query = query.Where(r => r.Status == statusVal);
        }

        if (TryGetStringArg(node, "userId", out var userIdRaw) && !string.IsNullOrWhiteSpace(userIdRaw))
        {
            if (!Guid.TryParse(userIdRaw.Trim(), out var userId))
            {
                throw new ArgumentException($"Tham số userId '{userIdRaw}' không phải GUID hợp lệ.");
            }
            query = query.Where(r => r.UserId == userId);
        }

        if (TryGetIntArg(node, "priority", out var priority))
        {
            query = query.Where(r => r.Priority == priority);
        }

        var limit = 50;
        if (TryGetIntArg(node, "limit", out var customLimit))
        {
            limit = Math.Clamp(customLimit, 1, 200);
        }

        var list = await query
            .OrderByDescending(r => r.CreatedAt)
            .Take(limit)
            .ToListAsync(ct);

        return list.Select(r => ProjectReservation(r, node.Children)).ToList();
    }

    private async Task<Dictionary<string, object?>> ResolveSummaryAsync(SelectionNode node, CancellationToken ct)
    {
        EnsureSubSelections(node, "summary");
        var totalBooks = await _db.Books.CountAsync(ct);
        var totalCopies = await _db.Books.SumAsync(b => (int?)b.TotalCopies, ct) ?? 0;
        var availableCopies = await _db.Books.SumAsync(b => (int?)b.AvailableCopies, ct) ?? 0;
        var totalUsers = await _db.Users.CountAsync(ct);
        var totalReservations = await _db.Reservations.CountAsync(ct);
        var pending = await _db.Reservations.CountAsync(r => r.Status == ReservationStatus.Pending, ct);
        var reserved = await _db.Reservations.CountAsync(r => r.Status == ReservationStatus.Reserved, ct);
        var borrowed = await _db.Reservations.CountAsync(r => r.Status == ReservationStatus.Borrowed, ct);

        var obj = new Dictionary<string, object?>();
        foreach (var child in node.Children)
        {
            obj[child.Name] = child.Name switch
            {
                "totalBooks" => totalBooks,
                "totalCopies" => totalCopies,
                "availableCopies" => availableCopies,
                "totalUsers" => totalUsers,
                "totalReservations" => totalReservations,
                "pendingReservations" => pending,
                "reservedReservations" => reserved,
                "borrowedReservations" => borrowed,
                _ => throw new InvalidOperationException($"Trường '{child.Name}' không tồn tại trên kiểu Summary.")
            };
        }
        return obj;
    }

    private static Dictionary<string, object?> ProjectBook(Book book, List<SelectionNode> fields)
    {
        var obj = new Dictionary<string, object?>();
        foreach (var f in fields)
        {
            obj[f.Name] = f.Name switch
            {
                "id" => book.Id,
                "title" => book.Title,
                "author" => book.Author,
                "isbn" => book.Isbn,
                "category" => book.Category,
                "description" => book.Description,
                "publishYear" => book.PublishYear,
                "totalCopies" => book.TotalCopies,
                "availableCopies" => book.AvailableCopies,
                "reservations" => ProjectNestedReservations(book.Reservations, f),
                _ => throw new InvalidOperationException($"Trường '{f.Name}' không tồn tại trên kiểu Book.")
            };
        }
        return obj;
    }

    private static Dictionary<string, object?> ProjectUser(User user, List<SelectionNode> fields)
    {
        var obj = new Dictionary<string, object?>();
        foreach (var f in fields)
        {
            obj[f.Name] = f.Name switch
            {
                "id" => user.Id,
                "fullName" => user.FullName,
                "email" => user.Email,
                "studentCode" => user.StudentCode,
                "role" => user.Role,
                "reservations" => ProjectNestedReservations(user.Reservations, f),
                _ => throw new InvalidOperationException($"Trường '{f.Name}' không tồn tại trên kiểu User.")
            };
        }
        return obj;
    }

    private static List<Dictionary<string, object?>> ProjectNestedReservations(ICollection<Reservation>? reservations, SelectionNode node)
    {
        EnsureSubSelections(node, "reservations");
        if (reservations is null || reservations.Count == 0)
        {
            return [];
        }

        return reservations
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => ProjectReservation(r, node.Children))
            .ToList();
    }

    private static Dictionary<string, object?> ProjectReservation(Reservation r, List<SelectionNode> fields)
    {
        var obj = new Dictionary<string, object?>();
        foreach (var f in fields)
        {
            obj[f.Name] = f.Name switch
            {
                "id" => r.Id,
                "bookId" => r.BookId,
                "userId" => r.UserId,
                "status" => r.Status.ToString(),
                "priority" => r.Priority,
                "rejectReason" => r.RejectReason,
                "correlationId" => r.CorrelationId,
                "createdAt" => r.CreatedAt,
                "processedAt" => r.ProcessedAt,
                "expiresAt" => r.ExpiresAt,
                "borrowedAt" => r.BorrowedAt,
                "returnedAt" => r.ReturnedAt,
                "cancelledAt" => r.CancelledAt,
                "book" => ProjectNestedBook(r.Book, f),
                "user" => ProjectNestedUser(r.User, f),
                _ => throw new InvalidOperationException($"Trường '{f.Name}' không tồn tại trên kiểu Reservation.")
            };
        }
        return obj;
    }

    private static Dictionary<string, object?>? ProjectNestedBook(Book? book, SelectionNode node)
    {
        EnsureSubSelections(node, "book");
        return book is null ? null : ProjectBook(book, node.Children);
    }

    private static Dictionary<string, object?>? ProjectNestedUser(User? user, SelectionNode node)
    {
        EnsureSubSelections(node, "user");
        return user is null ? null : ProjectUser(user, node.Children);
    }

    private static void EnsureSubSelections(SelectionNode node, string typeName)
    {
        if (node.Children.Count == 0)
        {
            throw new InvalidOperationException($"Trường đối tượng '{typeName}' phải chọn ít nhất một trường con bên trong '{{ ... }}'.");
        }
    }

    private static bool TryGetStringArg(SelectionNode node, string name, out string value)
    {
        if (node.Arguments.TryGetValue(name, out var raw) && raw is not null)
        {
            value = raw.ToString() ?? string.Empty;
            return true;
        }
        value = string.Empty;
        return false;
    }

    private static bool TryGetIntArg(SelectionNode node, string name, out int value)
    {
        if (node.Arguments.TryGetValue(name, out var raw) && raw is not null)
        {
            if (raw is int i) { value = i; return true; }
            if (int.TryParse(raw.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                return true;
            throw new ArgumentException($"Tham số '{name}' phải là số nguyên.");
        }
        value = 0;
        return false;
    }

    private static bool TryGetBoolArg(SelectionNode node, string name, out bool value)
    {
        if (node.Arguments.TryGetValue(name, out var raw) && raw is not null)
        {
            if (raw is bool b) { value = b; return true; }
            if (bool.TryParse(raw.ToString(), out value))
                return true;
            throw new ArgumentException($"Tham số '{name}' phải là true hoặc false.");
        }
        value = false;
        return false;
    }

    private sealed class SelectionNode
    {
        public string Name { get; init; } = string.Empty;
        public Dictionary<string, object?> Arguments { get; } = new(StringComparer.Ordinal);
        public List<SelectionNode> Children { get; } = [];
    }

    private sealed class SimpleGraphqlParser
    {
        private readonly string _src;
        private readonly int _maxDepth;
        private readonly int _maxNodes;
        private int _pos;
        private int _nodeCount;

        public SimpleGraphqlParser(string src, int maxDepth, int maxNodes)
        {
            _src = src;
            _maxDepth = maxDepth;
            _maxNodes = maxNodes;
        }

        public List<SelectionNode> ParseDocument()
        {
            SkipTrivia();
            if (PeekIdentifier("query"))
            {
                ReadIdentifier();
                SkipTrivia();
                // Optional operation name
                if (_pos < _src.Length && (char.IsLetter(_src[_pos]) || _src[_pos] == '_'))
                {
                    ReadIdentifier();
                    SkipTrivia();
                }
            }
            else if (PeekIdentifier("mutation"))
            {
                throw new FormatException("Endpoint /graphql chỉ hỗ trợ truy vấn đọc (query); thao tác ghi sử dụng REST API + Transactional Outbox.");
            }

            Expect('{');
            var fields = ParseSelectionSet(depth: 1);
            Expect('}');
            SkipTrivia();

            if (_pos < _src.Length)
            {
                throw new FormatException($"Ký tự thừa không hợp lệ tại vị trí {_pos}.");
            }

            return fields;
        }

        private List<SelectionNode> ParseSelectionSet(int depth)
        {
            if (depth > _maxDepth)
            {
                throw new FormatException($"Độ sâu lồng nhau của truy vấn GraphQL vượt quá giới hạn tối đa ({_maxDepth}).");
            }

            var nodes = new List<SelectionNode>();
            while (true)
            {
                SkipTrivia();
                if (_pos >= _src.Length || _src[_pos] == '}')
                {
                    break;
                }

                if (++_nodeCount > _maxNodes)
                {
                    throw new FormatException($"Số lượng trường truy vấn GraphQL vượt quá giới hạn tối đa ({_maxNodes}).");
                }

                var name = ReadIdentifier();
                var node = new SelectionNode { Name = name };
                SkipTrivia();

                if (_pos < _src.Length && _src[_pos] == '(')
                {
                    ParseArguments(node.Arguments);
                    SkipTrivia();
                }

                if (_pos < _src.Length && _src[_pos] == '{')
                {
                    _pos++;
                    node.Children.AddRange(ParseSelectionSet(depth + 1));
                    Expect('}');
                }

                nodes.Add(node);
            }

            return nodes;
        }

        private void ParseArguments(Dictionary<string, object?> args)
        {
            Expect('(');
            while (true)
            {
                SkipTrivia();
                if (_pos < _src.Length && _src[_pos] == ')')
                {
                    _pos++;
                    return;
                }

                var key = ReadIdentifier();
                SkipTrivia();
                Expect(':');
                SkipTrivia();
                var val = ReadValue();
                args[key] = val;
                SkipTrivia();
            }
        }

        private object? ReadValue()
        {
            if (_pos >= _src.Length)
            {
                throw new FormatException("Thiếu giá trị tham số trong truy vấn GraphQL.");
            }

            var ch = _src[_pos];
            if (ch == '"')
            {
                return ReadString();
            }

            if (ch == '-' || char.IsDigit(ch))
            {
                var start = _pos;
                if (_src[_pos] == '-') _pos++;
                while (_pos < _src.Length && char.IsDigit(_src[_pos])) _pos++;
                var numStr = _src[start.._pos];
                if (!int.TryParse(numStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedInt))
                {
                    throw new FormatException($"Giá trị số nguyên '{numStr}' không hợp lệ hoặc vượt quá phạm vi 32-bit.");
                }
                return parsedInt;
            }

            var ident = ReadIdentifier();
            return ident switch
            {
                "true" => true,
                "false" => false,
                "null" => null,
                _ => ident // Enum literal such as Reserved, Pending
            };
        }

        private string ReadString()
        {
            Expect('"');
            var sb = new StringBuilder();
            while (_pos < _src.Length)
            {
                var ch = _src[_pos++];
                if (ch == '"') return sb.ToString();
                if (ch == '\\' && _pos < _src.Length)
                {
                    var next = _src[_pos++];
                    sb.Append(next switch
                    {
                        '"' => '"',
                        '\\' => '\\',
                        'n' => '\n',
                        'r' => '\r',
                        't' => '\t',
                        _ => next
                    });
                }
                else
                {
                    sb.Append(ch);
                }
            }
            throw new FormatException("Chuỗi ký tự chưa được đóng dấu ngoặc kép '\"'.");
        }

        private string ReadIdentifier()
        {
            var start = _pos;
            while (_pos < _src.Length && (char.IsLetterOrDigit(_src[_pos]) || _src[_pos] == '_'))
            {
                _pos++;
            }
            if (_pos == start)
            {
                throw new FormatException($"Cú pháp GraphQL không hợp lệ gần vị trí {_pos}.");
            }
            return _src[start.._pos];
        }

        private bool PeekIdentifier(string expected)
        {
            if (_pos + expected.Length > _src.Length) return false;
            if (!_src.AsSpan(_pos, expected.Length).Equals(expected.AsSpan(), StringComparison.Ordinal))
                return false;
            var endPos = _pos + expected.Length;
            return endPos >= _src.Length || (!char.IsLetterOrDigit(_src[endPos]) && _src[endPos] != '_');
        }

        private void Expect(char expected)
        {
            SkipTrivia();
            if (_pos >= _src.Length || _src[_pos] != expected)
            {
                throw new FormatException($"Thiếu ký tự '{expected}' trong truy vấn GraphQL tại vị trí {_pos}.");
            }
            _pos++;
        }

        private void SkipTrivia()
        {
            while (_pos < _src.Length)
            {
                var ch = _src[_pos];
                if (char.IsWhiteSpace(ch) || ch == ',')
                {
                    _pos++;
                }
                else if (ch == '#')
                {
                    while (_pos < _src.Length && _src[_pos] != '\n') _pos++;
                }
                else
                {
                    break;
                }
            }
        }
    }
}
