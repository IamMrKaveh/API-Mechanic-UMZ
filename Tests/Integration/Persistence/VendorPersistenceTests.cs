using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Application.Auth.Features.Shared;
using global::Domain.Security.ValueObjects;
using global::Domain.Vendor.Entities;
using global::Domain.Vendor.Enums;
using Infrastructure.Auth.Services;
using Infrastructure.Vendor.QueryServices;
using Infrastructure.Vendor.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SharedContracts.FeatureManagement;
using SharedKernel.Constants;
using VendorAggregate = global::Domain.Vendor.Aggregates.Vendor;

namespace Tests.Integration.Persistence;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public sealed class VendorPersistenceTests(PostgresContainerFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync()
    {
        Skip.IfNot(fixture.IsDockerAvailable, fixture.UnavailabilityReason ?? "Docker engine not available.");
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (fixture.IsDockerAvailable)
            await fixture.ResetAsync();
    }

    [SkippableFact]
    public async Task RepositoryAndQueryService_PersistMembersAndReadRowVersionWithoutTrackingLeaks()
    {
        var now = DateTime.UtcNow;
        var ownerId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var vendor = VendorAggregate.Create(
            "فروشگاه آزمون پایداری", "شرکت آزمون پایداری", "88776655", null, "تهران", "1234567890",
            "02188776655", null, ownerId, now);
        vendor.AddMember(memberId, now);

        await using (var seed = fixture.CreateContext())
        {
            var repo = new VendorRepository(seed);
            await repo.AddAsync(vendor, CancellationToken.None);
            await seed.SaveChangesAsync();
        }

        await using (var read = fixture.CreateContext())
        {
            var repo = new VendorRepository(read);
            var loaded = await repo.GetByIdAsync(vendor.Id, CancellationToken.None);
            loaded.ShouldNotBeNull();
            loaded!.Members.Count.ShouldBe(2);
            repo.GetRowVersion(loaded).ShouldNotBeNull();

            loaded.RemoveMember(memberId, now.AddMinutes(1));
            repo.Update(loaded, repo.GetRowVersion(loaded));
            await read.SaveChangesAsync();
        }

        await using (var verify = fixture.CreateContext())
        {
            var query = new VendorQueryService(verify);
            var dto = await query.GetByIdAsync(vendor.Id.Value, CancellationToken.None);
            dto.ShouldNotBeNull();
            dto!.Members.Count.ShouldBe(1);
            dto.RowVersion.ShouldNotBeNullOrWhiteSpace();

            (await query.ListForUserAsync(memberId, CancellationToken.None)).ShouldBeEmpty();
            (await query.ListForUserAsync(ownerId, CancellationToken.None)).Count.ShouldBe(1);
            (await query.ListAsync("Pending", "پایداری", CancellationToken.None)).Count.ShouldBe(1);
            (await query.ListAsync("Approved", null, CancellationToken.None)).ShouldBeEmpty();
        }
    }

    [SkippableFact]
    public async Task UniqueIndexes_EnforceTaxIdentifierAndMembershipUniqueness()
    {
        var now = DateTime.UtcNow;
        await using (var context = fixture.CreateContext())
        {
            var first = VendorAggregate.Create(
                "فروشنده یک", "شرکت یک", "556677", null, "تهران", "1234567890", "02112345678", null, Guid.NewGuid(), now);
            context.Vendors.Add(first);
            await context.SaveChangesAsync();

            var duplicateTax = VendorAggregate.Create(
                "فروشنده دو", "شرکت دو", "556677", null, "تهران", "1234567890", "02112345678", null, Guid.NewGuid(), now);
            await Should.ThrowAsync<DbUpdateException>(async () =>
            {
                context.Vendors.Add(duplicateTax);
                await context.SaveChangesAsync();
            });
        }

        await using (var context = fixture.CreateContext())
        {
            var vendor = await context.Vendors.Include(v => v.Members).FirstAsync();
            var ownerId = vendor.Members.Single().UserId;
            context.VendorMembers.Add(VendorMember.Create(vendor.Id, ownerId, VendorMemberRole.Owner, now));

            await Should.ThrowAsync<DbUpdateException>(async () => await context.SaveChangesAsync());
        }
    }

    [SkippableFact]
    public async Task StaleRowVersion_ThrowsDbUpdateConcurrencyException()
    {
        var now = DateTime.UtcNow;
        VendorIdWrapper wrapper;
        await using (var seed = fixture.CreateContext())
        {
            var vendor = VendorAggregate.Create(
                "فروشنده نسخه", "شرکت نسخه", "998877", null, "تهران", "1234567890", "02112345678", null, Guid.NewGuid(), now);
            seed.Vendors.Add(vendor);
            await seed.SaveChangesAsync();
            var stale = seed.Entry(vendor).Property<byte[]>("RowVersion").CurrentValue;
            wrapper = new VendorIdWrapper(vendor.Id, stale);
        }

        await using (var writer = fixture.CreateContext())
        {
            var tracked = await writer.Vendors.FirstAsync(v => v.Id == wrapper.Id);
            tracked.Approve(Guid.NewGuid(), "تأیید توسط همزمان دیگر", now.AddMinutes(1));
            await writer.SaveChangesAsync();
        }

        await using (var staleWriter = fixture.CreateContext())
        {
            var tracked = await staleWriter.Vendors.FirstAsync(v => v.Id == wrapper.Id);
            var repo = new VendorRepository(staleWriter);
            tracked.AddMember(Guid.NewGuid(), now.AddMinutes(2));
            repo.Update(tracked, wrapper.OriginalRowVersion);

            await Should.ThrowAsync<DbUpdateConcurrencyException>(() => staleWriter.SaveChangesAsync());
        }
    }

    [SkippableFact]
    public async Task JwtGenerator_WithRealDatabase_EmitsVendorRoleOnlyForApprovedActiveVendorsAndWhenFlagOn()
    {
        var now = DateTime.UtcNow;
        var approvedOwner = new UserBuilder().WithPhoneNumber(new PhoneNumberBuilder().Build()).Build();
        var pendingOwner = new UserBuilder().WithPhoneNumber(new PhoneNumberBuilder().Build()).Build();
        var suspendedOwner = new UserBuilder().WithPhoneNumber(new PhoneNumberBuilder().Build()).Build();

        await using (var seed = fixture.CreateContext())
        {
            var approved = VendorAggregate.Create(
                "تأییدشده", "شرکت تأییدشده", "100001", null, "تهران", "1234567890", "02112345678", null, approvedOwner.Id.Value, now);
            approved.Approve(Guid.NewGuid(), null, now);
            var pending = VendorAggregate.Create(
                "در انتظار", "شرکت در انتظار", "100002", null, "تهران", "1234567890", "02112345678", null, pendingOwner.Id.Value, now);
            var suspended = VendorAggregate.Create(
                "معلق", "شرکت معلق", "100003", null, "تهران", "1234567890", "02112345678", null, suspendedOwner.Id.Value, now);
            suspended.Approve(Guid.NewGuid(), null, now);
            suspended.Suspend(Guid.NewGuid(), "تعلیق", now);

            seed.Vendors.AddRange(approved, pending, suspended);
            await seed.SaveChangesAsync();
        }

        await using var queryContext = fixture.CreateContext();
        var features = Substitute.For<IFeatureManager>();
        features.IsEnabledAsync(FeatureFlags.Marketplace).Returns(true);
        var generator = new JwtTokenGenerator(BuildJwtOptions(), queryContext, features);

        RolesOf(generator.GenerateAccessToken(approvedOwner, SessionId.NewId())).ShouldContain(AppRoles.Vendor);
        RolesOf(generator.GenerateAccessToken(pendingOwner, SessionId.NewId())).ShouldNotContain(AppRoles.Vendor);
        RolesOf(generator.GenerateAccessToken(suspendedOwner, SessionId.NewId())).ShouldNotContain(AppRoles.Vendor);

        features.IsEnabledAsync(FeatureFlags.Marketplace).Returns(false);
        RolesOf(generator.GenerateAccessToken(approvedOwner, SessionId.NewId())).ShouldNotContain(AppRoles.Vendor);
    }

    [SkippableFact]
    public async Task SoftDeletedVendor_IsHiddenAndReleasesFilteredUniqueTaxIdentifier()
    {
        var now = DateTime.UtcNow;
        var ownerId = Guid.NewGuid();
        Guid vendorId;

        await using (var seed = fixture.CreateContext())
        {
            var vendor = VendorAggregate.Create(
                "حذف نرم", "شرکت حذف نرم", "300001", null, "تهران", "1234567890", "02112345678", null, ownerId, now);
            seed.Vendors.Add(vendor);
            await seed.SaveChangesAsync();
            vendorId = vendor.Id.Value;

            seed.Entry(vendor).Property(v => v.IsDeleted).CurrentValue = true;
            await seed.SaveChangesAsync();
        }

        await using var read = fixture.CreateContext();
        var repo = new VendorRepository(read);
        (await repo.GetByIdAsync(global::Domain.Vendor.ValueObjects.VendorId.From(vendorId), CancellationToken.None)).ShouldBeNull();
        (await new VendorQueryService(read).ListForUserAsync(ownerId, CancellationToken.None)).ShouldBeEmpty();

        var replacement = VendorAggregate.Create(
            "جایگزین", "شرکت جایگزین", "300001", null, "تهران", "1234567890", "02112345678", null, Guid.NewGuid(), now);
        read.Vendors.Add(replacement);
        await read.SaveChangesAsync();
    }

    private static IReadOnlyList<string> RolesOf(string token)
        => new JwtSecurityTokenHandler().ReadJwtToken(token).Claims
            .Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ToList();

    private static IOptions<JwtOptions> BuildJwtOptions() => Options.Create(new JwtOptions
    {
        Key = "test-signing-key-with-at-least-32-characters-length",
        Issuer = "issuer",
        Audience = "audience",
        AccessTokenExpirationMinutes = 30,
        RefreshTokenExpirationDays = 7
    });

    private sealed record VendorIdWrapper(global::Domain.Vendor.ValueObjects.VendorId Id, byte[] OriginalRowVersion);
}
