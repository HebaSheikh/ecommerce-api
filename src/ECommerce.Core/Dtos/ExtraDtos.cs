using System.ComponentModel.DataAnnotations;

namespace ECommerce.Core.Dtos;

public record ReviewRequest([Range(1, 5)] int Rating, [Required, StringLength(1000)] string Comment);
public record ReviewDto(int Id, int ProductId, string AuthorName, int Rating, string Comment, DateTime CreatedAtUtc, bool VerifiedPurchase, bool Mine);
public record ReviewListDto(IReadOnlyList<ReviewDto> Reviews, double AverageRating, int Count);

public record AddressRequest(
    [Required, StringLength(50)] string Label,
    [Required, StringLength(200)] string Line1,
    [Required, StringLength(100)] string City,
    [Required, StringLength(100)] string Country,
    bool IsDefault = false);
public record AddressDto(int Id, string Label, string Line1, string City, string Country, bool IsDefault);

public record NotificationDto(int Id, string Subject, string Body, DateTime CreatedAtUtc);
