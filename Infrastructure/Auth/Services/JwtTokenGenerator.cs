using System.Globalization;
using Application.Auth.Contracts;
using Application.Auth.Features.Shared;
using Domain.Security.ValueObjects;
using Domain.Vendor.Enums;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Constants;

namespace Infrastructure.Auth.Services;

public sealed class JwtTokenGenerator(
    IOptions<JwtOptions> jwtOptions,
    DBContext? context = null,
    IFeatureManager? featureManager = null) : IJwtTokenGenerator
{
    private readonly JwtOptions _jwtOptions = jwtOptions.Value;

    public string GenerateAccessToken(Domain.User.Aggregates.User user, SessionId sessionId)
    {
        var isVendor = HasApprovedVendorMembership(user.Id.Value);
        var claims = BuildClaims(user, sessionId, isVendor);
        return CreateToken(claims, DateTime.UtcNow.AddMinutes(_jwtOptions.AccessTokenExpirationMinutes));
    }

    public static List<Claim> BuildClaims(Domain.User.Aggregates.User user, SessionId sessionId, bool isVendor = false)
    {
        var userId = user.Id.Value.ToString();

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Sid, sessionId.Value.ToString()),
            new("sid", sessionId.Value.ToString()),
            new("nameid", userId),
            new("auth_time", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64),
            new(ClaimTypes.MobilePhone, user.PhoneNumber!.Value),
            new(ClaimTypes.Role, AppRoles.User),
        };

        if (user.IsAdmin)
            claims.Add(new Claim(ClaimTypes.Role, AppRoles.Admin));

        if (isVendor)
            claims.Add(new Claim(ClaimTypes.Role, AppRoles.Vendor));

        return claims;
    }

    private bool HasApprovedVendorMembership(Guid userId)
    {
        if (context is null || featureManager is null)
            return false;

        if (!featureManager.IsEnabledAsync(FeatureFlags.Marketplace).GetAwaiter().GetResult())
            return false;

        return context.Vendors
            .AsNoTracking()
            .Any(v => v.Status == VendorStatus.Approved && v.Members.Any(m => m.UserId == userId));
    }

    private string CreateToken(IEnumerable<Claim> claims, DateTime expires)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtOptions.Key));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: _jwtOptions.Audience,
            claims: claims,
            expires: expires,
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
