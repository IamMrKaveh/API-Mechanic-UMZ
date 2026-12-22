using Domain.Common.Interfaces;
using Domain.User.Entities;
using Domain.User.ValueObjects;

namespace Domain.User.Interfaces;

public interface IUserRepository : IRepository<Aggregates.User, UserId>
{
    Task<Aggregates.User?> GetByPhoneNumberAsync(
        PhoneNumber phoneNumber,
        CancellationToken ct = default);

    Task<Aggregates.User?> GetByEmailAsync(
        Email email,
        CancellationToken ct = default);

    Task<Aggregates.User?> GetByReferralCodeAsync(
        string referralCode,
        CancellationToken ct = default);

    Task<Aggregates.User?> GetWithAddressesAsync(
        UserId id,
        CancellationToken ct = default);

    Task<Aggregates.User?> GetActiveByIdAsync(
        UserId id,
        CancellationToken ct = default);

    Task<bool> ExistsByPhoneNumberAsync(
        PhoneNumber phoneNumber,
        UserId? excludeUserId = null,
        CancellationToken ct = default);

    Task<UserAddress?> GetUserAddressAsync(
        UserAddressId addressId,
        CancellationToken ct = default);

    Task<IReadOnlyList<Guid>> GetAllActiveUserIdsAsync(CancellationToken ct = default);

    Task<IReadOnlyList<Guid>> ListAdminUserIdsAsync(CancellationToken ct = default);
}