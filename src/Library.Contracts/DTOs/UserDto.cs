namespace Library.Contracts.DTOs;

public record UserDto(
    Guid Id,
    string FullName,
    string Email,
    string StudentCode,
    string Role
);
