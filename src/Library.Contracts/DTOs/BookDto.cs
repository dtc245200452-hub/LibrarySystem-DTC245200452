namespace Library.Contracts.DTOs;

public record BookListDto(
    Guid Id,
    string Title,
    string Author,
    string? Isbn,
    string? Category,
    int PublishYear,
    int TotalCopies,
    int AvailableCopies
);

public record BookDetailDto(
    Guid Id,
    string Title,
    string Author,
    string? Isbn,
    string? Category,
    string? Description,
    int PublishYear,
    int TotalCopies,
    int AvailableCopies
);

public record CreateBookRequest(
    string Title,
    string Author,
    string? Isbn,
    string? Category,
    string? Description,
    int PublishYear,
    int TotalCopies
);
