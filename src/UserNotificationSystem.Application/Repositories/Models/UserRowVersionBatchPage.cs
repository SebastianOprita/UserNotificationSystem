using UserNotificationSystem.Domain;

namespace UserNotificationSystem.Application.Repositories.Models;

public sealed record UserRowVersionBatchPage(
    IReadOnlyList<User> Records,
    byte[]? NextContinuationRowVersion);
