using System.Buffers.Binary;
using Application.Attribute.Features.Shared;
using Application.Product.Contracts;
using Application.Product.Features.Shared;
using Application.Variant.Features.Shared;
using Domain.Brand.ValueObjects;
using Domain.Category.ValueObjects;
using Domain.Product.ValueObjects;
using Domain.Variant.ValueObjects;

namespace Infrastructure.Product.QueryServices;

public sealed class ProductQueryService(
    DBContext context,
    IUrlResolverService urlResolver) : IProductQueryService
{
    private const string ConcurrencyTokenName = "xmin";

    public async Task<AdminProductDetailDto?> GetAdminProductDetailAsync(
        ProductId productId, CancellationToken ct = default)
    {
        var product = await context.Products
            .AsNoTracking()
            .Include(p => p.Brand)
            .Include(p => p.Category)
            .Include(p => p.Variants)
                .ThenInclude(v => v.Attributes)
                    .ThenInclude(va => va.AttributeType)
            .Include(p => p.Variants)
                .ThenInclude(v => v.Attributes)
                    .ThenInclude(va => va.Value)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == productId, ct);

        if (product is null) return null;

        var primaryImagePath = await GetPrimaryImagePathAsync(productId, ct);
        var rowVersion = await GetProductRowVersionAsync(productId, ct);

        return new AdminProductDetailDto
        {
            Id = product.Id.Value,
            Name = product.Name.Value,
            Slug = product.Slug.Value,
            Description = product.Description,
            CategoryId = product.CategoryId.Value,
            CategoryName = product.Category.Name.Value,
            BrandId = product.BrandId.Value,
            BrandName = product.Brand.Name.Value,
            IsActive = product.IsActive,
            IsFeatured = product.IsFeatured,
            IsDeleted = product.IsDeleted,
            CreatedAt = product.CreatedAt,
            UpdatedAt = product.UpdatedAt,
            DeletedAt = product.DeletedAt,
            RowVersion = rowVersion,
            PrimaryImageUrl = primaryImagePath is not null
                ? urlResolver.ResolveMediaUrl(primaryImagePath)
                : null,
            Variants = product.Variants
                .Select(MapToVariantDto)
                .ToList()
        };
    }

    public async Task<PaginatedResult<ProductSlugDto>> GetPublicProductSlugsAsync(
        int page, int pageSize, CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 100;
        if (pageSize > 100) pageSize = 100;

        var query = context.Products
            .AsNoTracking()
            .Where(p => p.IsActive && !p.IsDeleted);

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(p => p.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new { p.Id, p.Slug, p.UpdatedAt })
            .ToListAsync(ct);

        var items = rows
            .Select(r => new ProductSlugDto(r.Id.Value, r.Slug.Value, r.UpdatedAt))
            .ToList();
        return PaginatedResult<ProductSlugDto>.Create(items, total, page, pageSize);
    }

    public async Task<PublicProductDetailDto?> GetPublicProductDetailAsync(
        ProductId productId, CancellationToken ct = default)
    {
        var product = await context.Products
            .AsNoTracking()
            .Include(p => p.Brand)
            .Include(p => p.Category)
            .Include(p => p.Variants.Where(v => v.IsActive && !v.IsDeleted))
                .ThenInclude(v => v.Attributes)
                    .ThenInclude(va => va.AttributeType)
            .Include(p => p.Variants.Where(v => v.IsActive && !v.IsDeleted))
                .ThenInclude(v => v.Attributes)
                    .ThenInclude(va => va.Value)
            .Include(p => p.Variants.Where(v => v.IsActive && !v.IsDeleted))
                .ThenInclude(v => v.Shippings)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == productId && p.IsActive && !p.IsDeleted, ct);

        if (product is null) return null;

        var primaryImagePath = await GetPrimaryImagePathAsync(productId, ct);

        var activeVariants = product.Variants
            .Where(v => v.IsActive && !v.IsDeleted)
            .ToList();

        var variantIds = activeVariants.Select(v => v.Id).ToList();

        var inventories = variantIds.Count == 0
            ? new Dictionary<VariantId, Domain.Inventory.Aggregates.Inventory>()
            : await context.Inventories
                .AsNoTracking()
                .Where(i => variantIds.Contains(i.VariantId))
                .ToDictionaryAsync(i => i.VariantId, ct);

        return new PublicProductDetailDto
        {
            Id = product.Id.Value,
            Name = product.Name.Value,
            Slug = product.Slug.Value,
            Description = product.Description,
            CategoryId = product.CategoryId.Value,
            CategoryName = product.Category.Name.Value,
            BrandId = product.BrandId.Value,
            BrandName = product.Brand.Name.Value,
            IsFeatured = product.IsFeatured,
            IsGiftCard = product.IsGiftCard,
            AverageRating = product.AverageRating,
            ReviewCount = product.ReviewCount,
            PrimaryImageUrl = primaryImagePath is not null
                ? urlResolver.ResolveMediaUrl(primaryImagePath)
                : null,
            Variants = activeVariants
                .Select(v =>
                {
                    inventories.TryGetValue(v.Id, out var inv);
                    return MapToVariantDto(v, inv);
                })
                .ToList()
        };
    }

    public async Task<PaginatedResult<ProductListItemDto>> GetAdminProductsAsync(
        Guid? categoryId,
        Guid? brandId,
        string? search,
        bool? isActive,
        bool includeDeleted,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = context.Products.AsNoTracking();

        if (!includeDeleted)
            query = query.Where(p => !p.IsDeleted);

        if (isActive.HasValue)
            query = query.Where(p => p.IsActive == isActive);

        if (brandId.HasValue)
        {
            var brandFilter = BrandId.From(brandId.Value);
            query = query.Where(p => p.BrandId == brandFilter);
        }

        if (categoryId.HasValue)
        {
            var categoryFilter = CategoryId.From(categoryId.Value);
            query = query.Where(p => p.CategoryId == categoryFilter);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(p =>
                EF.Functions.ILike(p.Name.Value, pattern) ||
                EF.Functions.ILike(p.Slug.Value, pattern));
        }

        var total = await query.CountAsync(ct);

        var projected = await query
            .OrderByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new
            {
                Id = p.Id.Value,
                Name = p.Name.Value,
                Slug = p.Slug.Value,
                BrandId = p.BrandId.Value,
                BrandName = p.Brand.Name.Value,
                CategoryId = p.CategoryId.Value,
                CategoryName = p.Category.Name.Value,
                p.IsActive,
                p.IsFeatured,
                p.IsDeleted,
                MinPrice = p.Variants
                    .Where(v => v.IsActive && !v.IsDeleted)
                    .Min(v => (decimal?)v.SellingPrice.Amount),
                VariantIds = p.Variants
                    .Where(v => v.IsActive && !v.IsDeleted)
                    .Select(v => v.Id)
                    .ToList(),
                PrimaryImagePath = context.Medias
                    .Where(m => m.EntityId == p.Id && m.IsPrimary)
                    .Select(m => m.FilePath)
                    .FirstOrDefault(),
                p.CreatedAt
            })
            .ToListAsync(ct);

        var allVariantIds = projected
            .SelectMany(p => p.VariantIds)
            .Distinct()
            .ToList();

        var inventoryByVariant = new Dictionary<VariantId, (int Stock, bool IsUnlimited)>();

        if (allVariantIds.Count > 0)
        {
            var inventoryRows = await context.Inventories
                .AsNoTracking()
                .Where(i => allVariantIds.Contains(i.VariantId))
                .Select(i => new
                {
                    i.VariantId,
                    Stock = i.StockQuantity.Value,
                    i.IsUnlimited
                })
                .ToListAsync(ct);

            foreach (var row in inventoryRows)
            {
                inventoryByVariant[row.VariantId] = (row.Stock, row.IsUnlimited);
            }
        }

        var items = projected
            .Select(p =>
            {
                var totalStock = 0;
                var hasUnlimited = false;
                foreach (var vid in p.VariantIds)
                {
                    if (inventoryByVariant.TryGetValue(vid, out var inv))
                    {
                        totalStock += inv.Stock;
                        if (inv.IsUnlimited)
                            hasUnlimited = true;
                    }
                }

                return new ProductListItemDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    Slug = p.Slug,
                    BrandId = p.BrandId,
                    BrandName = p.BrandName,
                    CategoryId = p.CategoryId,
                    CategoryName = p.CategoryName,
                    IsActive = p.IsActive,
                    IsFeatured = p.IsFeatured,
                    IsDeleted = p.IsDeleted,
                    MinPrice = p.MinPrice,
                    TotalStock = totalStock,
                    HasStock = hasUnlimited || totalStock > 0,
                    PrimaryImageUrl = p.PrimaryImagePath is not null
                        ? urlResolver.ResolveMediaUrl(p.PrimaryImagePath)
                        : null,
                    CreatedAt = p.CreatedAt
                };
            })
            .ToList();

        return new PaginatedResult<ProductListItemDto>(items, total, page, pageSize);
    }

    public async Task<ProductDetailDto?> GetProductDetailAsync(
        ProductId productId, CancellationToken ct = default)
    {
        var product = await context.Products
            .AsNoTracking()
            .Include(p => p.Brand)
            .Include(p => p.Category)
            .Include(p => p.Variants.Where(v => !v.IsDeleted))
                .ThenInclude(v => v.Attributes)
                    .ThenInclude(va => va.AttributeType)
            .Include(p => p.Variants.Where(v => !v.IsDeleted))
                .ThenInclude(v => v.Attributes)
                    .ThenInclude(va => va.Value)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == productId && !p.IsDeleted, ct);

        if (product is null) return null;

        var primaryImagePath = await GetPrimaryImagePathAsync(productId, ct);
        var rowVersion = await GetProductRowVersionAsync(productId, ct);

        var variantIds = product.Variants
            .Where(v => !v.IsDeleted)
            .Select(v => v.Id)
            .ToList();

        var inventories = variantIds.Count == 0
            ? new Dictionary<VariantId, Domain.Inventory.Aggregates.Inventory>()
            : await context.Inventories
                .AsNoTracking()
                .Where(i => variantIds.Contains(i.VariantId))
                .ToDictionaryAsync(i => i.VariantId, ct);

        return new ProductDetailDto
        {
            Id = product.Id.Value,
            Name = product.Name.Value,
            Slug = product.Slug.Value,
            Description = product.Description,
            CategoryId = product.CategoryId.Value,
            CategoryName = product.Category.Name.Value,
            BrandId = product.BrandId.Value,
            BrandName = product.Brand.Name.Value,
            IsActive = product.IsActive,
            IsFeatured = product.IsFeatured,
            IsDeleted = product.IsDeleted,
            CreatedAt = product.CreatedAt,
            UpdatedAt = product.UpdatedAt,
            RowVersion = rowVersion,
            PrimaryImageUrl = primaryImagePath is not null
                ? urlResolver.ResolveMediaUrl(primaryImagePath)
                : null,
            Variants = product.Variants
                .Where(v => !v.IsDeleted)
                .Select(v =>
                {
                    inventories.TryGetValue(v.Id, out var inv);
                    return MapToVariantDto(v, inv);
                })
                .ToList()
        };
    }

    public async Task<PaginatedResult<ProductCatalogItemDto>> GetProductCatalogAsync(
        ProductCatalogSearchParams searchParams, CancellationToken ct = default)
    {
        var query = context.Products
            .AsNoTracking()
            .Where(p => p.IsActive && !p.IsDeleted);

        if (searchParams.IsFeatured.HasValue)
            query = query.Where(p => p.IsFeatured == searchParams.IsFeatured);

        if (searchParams.CategoryId.HasValue)
            query = query.Where(p => p.CategoryId == searchParams.CategoryId);

        if (searchParams.BrandId.HasValue)
        {
            var brandFilter = BrandId.From(searchParams.BrandId.Value);
            query = query.Where(p => p.BrandId == brandFilter);
        }

        if (!string.IsNullOrWhiteSpace(searchParams.Search))
        {
            var pattern = $"%{searchParams.Search.Trim()}%";
            query = query.Where(p =>
                EF.Functions.ILike(p.Name.Value, pattern) ||
                EF.Functions.ILike(p.Slug.Value, pattern));
        }

        if (searchParams.MinPrice.HasValue)
            query = query.Where(p => p.Variants.Any(v =>
                v.IsActive && !v.IsDeleted &&
                v.SellingPrice.Amount >= searchParams.MinPrice.Value));

        if (searchParams.MaxPrice.HasValue)
            query = query.Where(p => p.Variants.Any(v =>
                v.IsActive && !v.IsDeleted &&
                v.SellingPrice.Amount <= searchParams.MaxPrice.Value));

        if (searchParams.InStockOnly == true)
        {
            query = query.Where(p =>
                context.Inventories.Any(i => p.Variants
                    .Where(v => v.IsActive && !v.IsDeleted)
                    .Select(v => v.Id)
                    .Contains(i.VariantId) && (i.IsUnlimited || i.StockQuantity.Value > 0)));
        }

        if (searchParams.HasDiscount == true)
        {
            query = query.Where(p => p.Variants.Any(v =>
                v.IsActive && !v.IsDeleted &&
                v.OriginalPrice.Amount > 0 &&
                v.SellingPrice.Amount < v.OriginalPrice.Amount));
        }
        else if (searchParams.HasDiscount == false)
        {
            query = query.Where(p => !p.Variants.Any(v =>
                v.IsActive && !v.IsDeleted &&
                v.OriginalPrice.Amount > 0 &&
                v.SellingPrice.Amount < v.OriginalPrice.Amount));
        }

        var ordered = searchParams.SortBy?.ToLowerInvariant() switch
        {
            "price_asc" => query.OrderBy(p => p.Variants
                .Where(v => v.IsActive && !v.IsDeleted)
                .Min(v => (decimal?)v.SellingPrice.Amount) ?? decimal.MaxValue),
            "price_desc" => query.OrderByDescending(p => p.Variants
                .Where(v => v.IsActive && !v.IsDeleted)
                .Max(v => (decimal?)v.SellingPrice.Amount) ?? decimal.MinValue),
            "name_asc" => query.OrderBy(p => p.Name.Value),
            "name_desc" => query.OrderByDescending(p => p.Name.Value),
            "featured" => query.OrderByDescending(p => p.IsFeatured).ThenByDescending(p => p.CreatedAt),
            _ => query.OrderByDescending(p => p.CreatedAt)
        };

        var total = await ordered.CountAsync(ct);

        var projected = await ordered
            .Skip((searchParams.Page - 1) * searchParams.PageSize)
            .Take(searchParams.PageSize)
            .Select(p => new
            {
                Id = p.Id.Value,
                Name = p.Name.Value,
                Slug = p.Slug.Value,
                BrandId = p.BrandId.Value,
                BrandName = p.Brand.Name.Value,
                CategoryId = p.CategoryId.Value,
                CategoryName = p.Category.Name.Value,
                p.IsFeatured,
                MinPrice = p.Variants
                    .Where(v => v.IsActive && !v.IsDeleted)
                    .Min(v => (decimal?)v.SellingPrice.Amount),
                MaxPrice = p.Variants
                    .Where(v => v.IsActive && !v.IsDeleted)
                    .Max(v => (decimal?)v.SellingPrice.Amount),
                OriginalMax = p.Variants
                    .Where(v => v.IsActive && !v.IsDeleted)
                    .Max(v => (decimal?)v.OriginalPrice.Amount),
                VariantIds = p.Variants
                    .Where(v => v.IsActive && !v.IsDeleted)
                    .Select(v => v.Id)
                    .ToList(),
                PrimaryImagePath = context.Medias
                    .Where(m => m.EntityId == p.Id && m.IsPrimary)
                    .Select(m => m.FilePath)
                    .FirstOrDefault()
            })
            .ToListAsync(ct);

        var allVariantIds = projected.SelectMany(p => p.VariantIds).Distinct().ToList();
        var inventoryByVariant = new Dictionary<VariantId, (int Stock, bool IsUnlimited)>();

        if (allVariantIds.Count > 0)
        {
            var inventoryRows = await context.Inventories
                .AsNoTracking()
                .Where(i => allVariantIds.Contains(i.VariantId))
                .Select(i => new { i.VariantId, Stock = i.StockQuantity.Value, i.IsUnlimited })
                .ToListAsync(ct);

            foreach (var row in inventoryRows)
                inventoryByVariant[row.VariantId] = (row.Stock, row.IsUnlimited);
        }

        var items = projected.Select(p =>
        {
            var totalStock = 0;
            var hasUnlimited = false;
            foreach (var vid in p.VariantIds)
            {
                if (inventoryByVariant.TryGetValue(vid, out var inv))
                {
                    totalStock += inv.Stock;
                    if (inv.IsUnlimited) hasUnlimited = true;
                }
            }

            var minPrice = p.MinPrice ?? 0m;
            var originalMax = p.OriginalMax ?? 0m;
            var hasDiscount = originalMax > 0 && minPrice > 0 && minPrice < originalMax;
            var discountPercentage = hasDiscount
                ? (int)Math.Round((originalMax - minPrice) / originalMax * 100m)
                : 0;

            return new ProductCatalogItemDto
            {
                Id = p.Id,
                Name = p.Name,
                Slug = p.Slug,
                BrandId = p.BrandId,
                BrandName = p.BrandName,
                CategoryId = p.CategoryId,
                CategoryName = p.CategoryName,
                IsFeatured = p.IsFeatured,
                MinPrice = p.MinPrice,
                MaxPrice = p.MaxPrice,
                OriginalPrice = originalMax > 0 ? originalMax : null,
                HasDiscount = hasDiscount,
                DiscountPercentage = discountPercentage,
                TotalStock = totalStock,
                HasStock = hasUnlimited || totalStock > 0,
                PrimaryImageUrl = p.PrimaryImagePath is not null
                    ? urlResolver.ResolveMediaUrl(p.PrimaryImagePath)
                    : null
            };
        }).ToList();

        return new PaginatedResult<ProductCatalogItemDto>(items, total, searchParams.Page, searchParams.PageSize);
    }

    private Task<string?> GetPrimaryImagePathAsync(ProductId productId, CancellationToken ct)
        => context.Medias
            .AsNoTracking()
            .Where(m => m.EntityId == productId && m.IsPrimary)
            .Select(m => m.FilePath)
            .FirstOrDefaultAsync(ct);

    private async Task<string?> GetProductRowVersionAsync(ProductId productId, CancellationToken ct)
    {
        var xmin = await context.Products
            .AsNoTracking()
            .Where(p => p.Id == productId)
            .Select(p => EF.Property<uint>(p, ConcurrencyTokenName))
            .FirstOrDefaultAsync(ct);

        if (xmin == 0u)
            return null;

        var buffer = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32BigEndian(buffer, xmin);
        return Convert.ToBase64String(buffer);
    }

    private static ProductVariantViewDto MapToVariantDto(
        Domain.Variant.Aggregates.ProductVariant variant) => MapToVariantDto(variant, null);

    private static ProductVariantViewDto MapToVariantDto(
        Domain.Variant.Aggregates.ProductVariant variant,
        Domain.Inventory.Aggregates.Inventory? inventory)
    {
        var stockQuantity = inventory?.StockQuantity.Value ?? 0;
        var reservedQuantity = inventory?.ReservedQuantity.Value ?? 0;
        var availableQuantity = inventory?.AvailableQuantity ?? 0;
        var isUnlimited = inventory?.IsUnlimited ?? false;
        var isInStock = isUnlimited || availableQuantity > 0;

        var shippings = variant.Shippings ?? Array.Empty<Domain.Variant.Entities.VariantShipping>();
        var shippingMultiplier = shippings.Count > 0
            ? shippings.Min(s => s.ShippingMultiplier)
            : 1m;
        var enabledShippingIds = shippings.Select(s => s.ShippingId.Value).ToList();

        var attributes = (variant.Attributes ?? Array.Empty<Domain.Variant.Entities.VariantAttribute>())
            .GroupBy(a => a.AttributeType?.Name ?? a.AttributeTypeId.Value.ToString())
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var a = g.First();
                    return new AttributeValueDto
                    {
                        Id = a.Value?.Id.Value ?? Guid.Empty,
                        AttributeTypeId = a.AttributeTypeId.Value,
                        Value = a.Value?.Value ?? a.DisplayValue,
                        DisplayValue = a.DisplayValue,
                        HexCode = a.Value?.HexCode,
                        SortOrder = a.Value?.SortOrder ?? 0,
                        IsActive = a.Value?.IsActive ?? true
                    };
                });

        return new ProductVariantViewDto
        {
            Id = variant.Id.Value,
            Sku = variant.Sku.Value,
            SellingPrice = variant.SellingPrice.Amount,
            OriginalPrice = variant.OriginalPrice.Amount,
            HasDiscount = variant.IsDiscounted,
            DiscountPercentage = variant.DiscountPercentage ?? 0m,
            IsActive = variant.IsActive,
            Stock = stockQuantity,
            StockQuantity = stockQuantity,
            ReservedQuantity = reservedQuantity,
            AvailableQuantity = availableQuantity,
            IsUnlimited = isUnlimited,
            IsInStock = isInStock,
            ShippingMultiplier = shippingMultiplier,
            EnabledShippingIds = enabledShippingIds,
            Attributes = attributes
        };
    }
}
