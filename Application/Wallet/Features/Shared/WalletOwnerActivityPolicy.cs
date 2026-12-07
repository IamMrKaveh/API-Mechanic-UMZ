using Domain.User.Interfaces;
using Domain.User.ValueObjects;

namespace Application.Wallet.Features.Shared;

public static class WalletOwnerActivityPolicy
{
    public const string InactiveOwnerMessage = "حساب کاربری غیرفعال است و عملیات جدید کیف پول مجاز نیست.";

    public static async Task<bool> CanStartNewOperationAsync(
        IUserRepository userRepository,
        UserId ownerId,
        CancellationToken ct)
        => await userRepository.GetByIdAsync(ownerId, ct) is { IsActive: true };
}
