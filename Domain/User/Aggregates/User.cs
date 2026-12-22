using Domain.Security.Events;
using Domain.User.Entities;
using Domain.User.Events;
using Domain.User.Exceptions;
using Domain.User.ValueObjects;

namespace Domain.User.Aggregates;

public sealed class User : AggregateRoot<UserId>, IAuditable, IActivatable
{
    private const int MaxFailedLoginAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(30);
    private const int MaxAddresses = 10;

    private readonly List<UserAddress> _addresses = [];
    public IReadOnlyList<UserAddress> Addresses => _addresses.AsReadOnly();

    private User()
    { }

    public FullName FullName { get; private set; } = default!;
    public Email Email { get; private set; } = default!;
    public PhoneNumber? PhoneNumber { get; private set; }
    public string PasswordHash { get; private set; } = default!;
    public bool IsActive { get; private set; }
    public bool IsAdmin { get; private set; }
    public bool IsEmailVerified { get; private set; }
    public int FailedLoginAttempts { get; private set; }
    public DateTime? LockoutEnd { get; private set; }
    public DateTime? LastLoginAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public string? ReferralCode { get; private set; }

    public UserAddressId? DefaultAddressId { get; private set; }

    public bool IsLockedOut => LockoutEnd.HasValue && LockoutEnd.Value > DateTime.UtcNow;

    public static User Create(
        FullName fullName,
        Email email,
        string passwordHash,
        PhoneNumber? phoneNumber = null)
    {
        Guard.Against.Null(fullName, nameof(fullName));
        Guard.Against.Null(email, nameof(email));
        Guard.Against.NullOrWhiteSpace(passwordHash, nameof(passwordHash));

        var user = new User
        {
            Id = UserId.NewId(),
            FullName = fullName,
            Email = email,
            PasswordHash = passwordHash,
            PhoneNumber = phoneNumber,
            IsActive = true,
            IsAdmin = false,
            IsEmailVerified = false,
            FailedLoginAttempts = 0,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        user.RaiseDomainEvent(new UserRegisteredEvent(user.Id, email, fullName.FirstName, fullName.LastName));
        return user;
    }

    public static User CreateExternal(
        FullName fullName,
        Email email,
        PhoneNumber? phoneNumber = null)
    {
        Guard.Against.Null(fullName, nameof(fullName));
        Guard.Against.Null(email, nameof(email));

        var user = new User
        {
            Id = UserId.NewId(),
            FullName = fullName,
            Email = email,
            PasswordHash = string.Empty,
            PhoneNumber = phoneNumber,
            IsActive = true,
            IsAdmin = false,
            IsEmailVerified = true,
            FailedLoginAttempts = 0,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        user.RaiseDomainEvent(new UserRegisteredEvent(user.Id, email, fullName.FirstName, fullName.LastName));
        return user;
    }

    public static User RegisterByPhone(PhoneNumber phoneNumber)
    {
        Guard.Against.Null(phoneNumber, nameof(phoneNumber));

        var user = new User
        {
            Id = UserId.NewId(),
            PhoneNumber = phoneNumber,
            FullName = FullName.Empty(),
            Email = Email.CreateTemp(phoneNumber),
            PasswordHash = string.Empty,
            IsActive = true,
            IsAdmin = false,
            IsEmailVerified = false,
            FailedLoginAttempts = 0,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        user.RaiseDomainEvent(new UserRegisteredEvent(
            user.Id,
            user.Email,
            string.Empty,
            string.Empty));

        return user;
    }

    public void UpdateProfile(FullName fullName, PhoneNumber? phoneNumber)
    {
        EnsureActive();
        Guard.Against.Null(fullName, nameof(fullName));

        FullName = fullName;
        PhoneNumber = phoneNumber;
        UpdatedAt = DateTime.UtcNow;

        RaiseDomainEvent(new UserProfileUpdatedEvent(Id, FullName.FirstName, FullName.LastName, PhoneNumber?.Value));
    }

    public void ChangePasswordHash(string newPasswordHash)
    {
        Guard.Against.NullOrWhiteSpace(newPasswordHash, nameof(newPasswordHash));

        PasswordHash = newPasswordHash;
        FailedLoginAttempts = 0;
        LockoutEnd = null;
        UpdatedAt = DateTime.UtcNow;

        RaiseDomainEvent(new UserPasswordChangedEvent(Id));
    }

    public void VerifyEmail()
    {
        if (IsEmailVerified)
            return;

        IsEmailVerified = true;
        UpdatedAt = DateTime.UtcNow;

        RaiseDomainEvent(new UserEmailVerifiedEvent(Id, Email));
    }

    public void Activate()
    {
        if (IsActive)
            return;

        IsActive = true;
        UpdatedAt = DateTime.UtcNow;

        RaiseDomainEvent(new UserActivatedEvent(Id));
    }

    public void Deactivate()
    {
        if (!IsActive)
            return;

        IsActive = false;
        UpdatedAt = DateTime.UtcNow;

        RaiseDomainEvent(new UserDeactivatedEvent(Id));
    }

    public void AssignReferralCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("کد ارجاع الزامی است.");

        ReferralCode = code.Trim().ToUpperInvariant();
        UpdatedAt = DateTime.UtcNow;
    }

    public void PromoteToAdmin()
    {
        EnsureActive();

        if (IsAdmin)
            return;

        IsAdmin = true;
        UpdatedAt = DateTime.UtcNow;

        RaiseDomainEvent(new UserPromotedToAdminEvent(Id));
    }

    public void DemoteFromAdmin()
    {
        if (!IsAdmin)
            return;

        IsAdmin = false;
        UpdatedAt = DateTime.UtcNow;

        RaiseDomainEvent(new UserDemotedFromAdminEvent(Id));
    }

    public void RecordSuccessfulLogin()
    {
        EnsureActive();

        if (IsLockedOut)
            throw new DomainException("حساب کاربری قفل شده است.");

        FailedLoginAttempts = 0;
        LockoutEnd = null;
        LastLoginAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;

        RaiseDomainEvent(new UserLoggedInEvent(Id));
    }

    public void RecordFailedLogin()
        => RecordFailedLogin(MaxFailedLoginAttempts, LockoutDuration);

    public void RecordFailedLogin(int maxFailedAttempts, TimeSpan lockoutDuration)
    {
        FailedLoginAttempts++;
        UpdatedAt = DateTime.UtcNow;

        if (maxFailedAttempts > 0 && FailedLoginAttempts >= maxFailedAttempts)
        {
            LockoutEnd = DateTime.UtcNow.Add(lockoutDuration);
            RaiseDomainEvent(new UserLockedOutEvent(Id, LockoutEnd.Value, FailedLoginAttempts));
        }

        RaiseDomainEvent(new UserLoginFailedEvent(Id, FailedLoginAttempts));
    }

    public UserAddress AddAddress(
        UserAddressId addressId,
        string title,
        string receiverName,
        PhoneNumber phoneNumber,
        string province,
        string city,
        string address,
        string postalCode,
        decimal? latitude = null,
        decimal? longitude = null)
    {
        EnsureActive();

        if (_addresses.Count >= MaxAddresses)
            throw new DomainException($"حداکثر تعداد آدرس مجاز {MaxAddresses} عدد است.");

        var userAddress = UserAddress.Create(
            addressId,
            Id,
            title,
            receiverName,
            phoneNumber,
            province,
            city,
            address,
            postalCode,
            latitude,
            longitude);

        _addresses.Add(userAddress);
        UpdatedAt = DateTime.UtcNow;

        RaiseDomainEvent(new UserAddressAddedEvent(Id, addressId));
        return userAddress;
    }

    public void UpdateAddress(
        UserAddressId addressId,
        string title,
        string receiverName,
        PhoneNumber phoneNumber,
        string province,
        string city,
        string address,
        string postalCode,
        bool isDefault,
        decimal? latitude = null,
        decimal? longitude = null)
    {
        EnsureActive();

        var userAddress = GetAddress(addressId);
        userAddress.UpdateDetails(title, receiverName, phoneNumber, province, city, address, postalCode, isDefault, latitude, longitude);
        UpdatedAt = DateTime.UtcNow;

        RaiseDomainEvent(new UserAddressUpdatedEvent(Id, addressId));
    }

    public void RemoveAddress(UserAddressId addressId)
    {
        var address = GetAddress(addressId);
        _addresses.Remove(address);

        if (DefaultAddressId == addressId)
        {
            var newDefault = _addresses.FirstOrDefault();
            DefaultAddressId = newDefault?.Id;
        }

        UpdatedAt = DateTime.UtcNow;

        RaiseDomainEvent(new UserAddressRemovedEvent(Id, addressId));
    }

    public void SetDefaultAddress(UserAddressId addressId)
    {
        EnsureActive();

        var address = GetAddress(addressId);

        if (DefaultAddressId == addressId)
            return;

        foreach (var existingAddress in _addresses)
            existingAddress.UnsetDefault();

        address.SetAsDefault();

        var previous = DefaultAddressId;
        DefaultAddressId = addressId;
        UpdatedAt = DateTime.UtcNow;

        RaiseDomainEvent(new UserDefaultAddressChangedEvent(Id, previous, addressId));
        RaiseDomainEvent(new UserAddressSetAsDefaultEvent(Id, addressId));
    }

    public bool HasAddress(UserAddressId addressId)
        => _addresses.Any(a => a.Id == addressId);

    public int GetRemainingLoginAttempts()
        => Math.Max(0, MaxFailedLoginAttempts - FailedLoginAttempts);

    private UserAddress GetAddress(UserAddressId addressId)
    {
        var address = _addresses.FirstOrDefault(a => a.Id == addressId);
        return address is null ? throw new UserAddressNotFoundException(addressId) : address;
    }

    private void EnsureActive()
    {
        if (IsActive is false)
            throw new UserInactiveException(Id);
    }

    public void ChangePhoneNumber(PhoneNumber phoneNumber)
    {
        Guard.Against.Null(phoneNumber, nameof(phoneNumber));

        if (PhoneNumber is null)
            throw new DomainException("شماره تلفن قبلی برای تغییر وجود ندارد.");

        if (PhoneNumber.Equals(phoneNumber))
            return;

        EnsureActive();

        var oldPhone = PhoneNumber;
        PhoneNumber = phoneNumber;
        UpdatedAt = DateTime.UtcNow;

        RaiseDomainEvent(new UserPhoneChangedEvent(Id, oldPhone, phoneNumber));
    }
}
