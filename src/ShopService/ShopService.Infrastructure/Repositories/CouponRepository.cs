using Microsoft.EntityFrameworkCore;
using ShopService.Application.DTOs.CouponDTOs;
using ShopService.Application.Interfaces;
using ShopService.Domain.Entities;
using ShopService.Domain.Enums;
using ShopService.Infrastructure.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using System.Threading.Tasks;

namespace ShopService.Infrastructure.Repositories
{
    public class CouponRepository : ICouponRepository
    {
        private readonly AppDbContext _appDbContext;
        public CouponRepository(AppDbContext appDbContext)
        {
            _appDbContext = appDbContext;
        }
        public async Task<bool> AddProductToCouponAsync(Guid couponId, Guid productId)
        {
            var result = await GetCouponByIdAsync(couponId);
            if (result is null) return false;
            if (result.products.Any(p => p.Id == productId)) return false;
            var product = await _appDbContext.Products.FirstOrDefaultAsync(e => e.Id == productId);
            if (product is null) return false;
            result.products.Add(product);
            await _appDbContext.SaveChangesAsync();
            return true;
        }

        public async Task<bool> CodeExistsAsync(string code)
        {
            var normalized = code.Trim().ToUpperInvariant();
            return await _appDbContext.Coupons.AnyAsync(e => e.Code == normalized);
        }

        public async Task<Coupon?> CreateCouponAsync(Coupon coupon)
        {
            coupon.Code = coupon.Code.Trim().ToUpperInvariant();
            var check = await CodeExistsAsync(coupon.Code);
            if (check)
            {
                return null;
            }
            _appDbContext.Coupons.Add(coupon);
            await _appDbContext.SaveChangesAsync();
            return coupon;
        }

        public async Task<bool> DecrementUsedCountAsync(Guid couponId)
        {
            var affected = await _appDbContext.Coupons
      .Where(c => c.Id == couponId && c.UsedCount > 0)
      .ExecuteUpdateAsync(s => s
          .SetProperty(c => c.UsedCount, c => c.UsedCount - 1)
          .SetProperty(c => c.UpdatedAt, DateTime.UtcNow));

            return affected > 0;
        }

        public async Task<bool> DeleteCouponAsync(Guid couponId)
        {
            var result = await _appDbContext.Coupons
          .FirstOrDefaultAsync(c => c.Id == couponId);
            if (result is null) return false;

            bool hasOrders = await _appDbContext.Orders
                .AnyAsync(o => o.CouponId == couponId);
            if (hasOrders) return false;

            _appDbContext.Coupons.Remove(result);
            await _appDbContext.SaveChangesAsync();
            return true;
        }

        public async Task<IEnumerable<CouponResponseDTO>?> GetAllCouponsAsync(int pageNumber = 1, int pageSize = 10)
        {
            return await _appDbContext
                .Coupons
                .AsNoTracking()
                .Where(c=>c.IsActive==true)
                .OrderByDescending(e => e.CreatedAt)
                .ThenBy(e => e.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(MapToCouponResponseDTO())
                .ToListAsync();
        }
        public async Task<Coupon?> GetCouponByCodeAsync(string code)
        {
            var normalized = code.Trim().ToUpperInvariant();
            var result = await _appDbContext.Coupons.FirstOrDefaultAsync(e => e.Code == normalized);
            return result;
        }

        public async Task<Coupon?> GetCouponByIdAsync(Guid couponId)
        {
            var result = await _appDbContext
                .Coupons
                .Include(e=>e.products)
                .FirstOrDefaultAsync(e=>e.Id==couponId);
            return result;
        }

        public async Task<IEnumerable<CouponResponseDTO>> GetCouponsLinkedToProduct(Guid productId, int pageNumber = 1, int pageSize = 10)
        {
         return await _appDbContext
        .Coupons
        .AsNoTracking()
        .Where(c => c.products.Any(p => p.Id == productId) && c.IsActive==true)
        .OrderByDescending(c => c.CreatedAt)
        .ThenBy(c => c.Id)
        .Skip((pageNumber - 1) * pageSize)
        .Take(pageSize)
        .Select(MapToCouponResponseDTO())
        .ToListAsync();
        }
        
        public async Task<IEnumerable<ProductSummaryDTO>> GetProductsLinkedToCoupon(Guid couponId, int pageNumber = 1, int pageSize = 10)
        {
         return await _appDbContext
        .Products
        .AsNoTracking()
        .Where(e => e.Coupons.Any(c => c.Id == couponId && c.IsActive==true))
        .OrderByDescending(c => c.CreatedAt)
        .ThenBy(c=>c.Id)
        .Skip((pageNumber - 1) * pageSize)
        .Take(pageSize)
        .Select(MapToProductSummaryDTO())
        .ToListAsync();
        }

        public async Task<int> GetUserUsageCountAsync(Guid couponId, Guid userId)
        {
            return await _appDbContext.Orders
     .CountAsync(e => e.CouponId == couponId
                   && e.UserId == userId
                   && e.OrderStatus != OrderStatus.Cancelled
                   && e.OrderStatus != OrderStatus.Returned);

        }

        public async Task<bool> RemoveProductFromCouponAsync(Guid couponId, Guid productId)
        {
            var coupon = await GetCouponByIdAsync(couponId);
            if (coupon is null)
            {
                return false;
            }
            var product = coupon.products.FirstOrDefault(p => p.Id == productId);
            if (product is null)
            {
                return false;
            }
            coupon.products.Remove(product);
            await _appDbContext.SaveChangesAsync();
            return true;

        }

        public async Task<bool> TryIncrementUsedCountAsync(Guid couponId)
        {
            var affected = await _appDbContext.Coupons
        .Where(c => c.Id == couponId
                 && (!c.MaxUses.HasValue || c.UsedCount < c.MaxUses.Value))
        .ExecuteUpdateAsync(s => s
            .SetProperty(c => c.UsedCount, c => c.UsedCount + 1)
            .SetProperty(c => c.UpdatedAt, DateTime.UtcNow));

            return affected > 0;
        }

        public async Task<Coupon?> UpdateCouponAsync(Coupon updatedCoupon, Guid couponId)
        {
            var existing = await GetCouponByIdAsync(couponId);
            if (existing is null) return null;

            var newCode = updatedCoupon.Code.Trim().ToUpperInvariant();
            if (newCode != existing.Code)
            {
                bool exists = await _appDbContext.Coupons
                    .AnyAsync(c => c.Id != couponId && c.Code == newCode);
                if (exists) return null;
            }

            existing.Code = newCode;
            existing.Name = updatedCoupon.Name;
            existing.Description = updatedCoupon.Description;
            existing.DiscountType = updatedCoupon.DiscountType;
            existing.DiscountValue = updatedCoupon.DiscountValue;
            existing.MinOrderAmount = updatedCoupon.MinOrderAmount;
            existing.MaxDiscountAmount = updatedCoupon.MaxDiscountAmount;
            existing.MaxUses = updatedCoupon.MaxUses;
            existing.MaxUsesPerUser = updatedCoupon.MaxUsesPerUser;
            existing.StartDate = updatedCoupon.StartDate;
            existing.EndDate = updatedCoupon.EndDate;
            existing.IsActive = updatedCoupon.IsActive;
            existing.UpdatedAt = DateTime.UtcNow;

            await _appDbContext.SaveChangesAsync();
            return existing;
        }
        private static Expression<Func<Coupon, CouponResponseDTO>> MapToCouponResponseDTO()
        {
            return coupon => new CouponResponseDTO
            {
                Id = coupon.Id,
                Code = coupon.Code,
                Name = coupon.Name,
                Description = coupon.Description,
                DiscountType = coupon.DiscountType,
                DiscountValue = coupon.DiscountValue,
                MinOrderAmount = coupon.MinOrderAmount,
                MaxDiscountAmount = coupon.MaxDiscountAmount,
                MaxUses = coupon.MaxUses,
                MaxUsesPerUser = coupon.MaxUsesPerUser,
                UsedCount = coupon.UsedCount,
                StartDate = coupon.StartDate,
                EndDate = coupon.EndDate,
                IsActive = coupon.IsActive,
                CreatedAt = coupon.CreatedAt,
                UpdatedAt = coupon.UpdatedAt
            };
        }

        private static Expression<Func<Product, ProductSummaryDTO>> MapToProductSummaryDTO()
        {
            return product => new ProductSummaryDTO
            {
                Id = product.Id,
                Name = product.Name,
                Price = product.Price,
                Sku = product.Sku,
                IsActive = product.IsActive
            };
        }

        public async Task<Coupon?> GetCouponByIdNoTrackingAsync(Guid couponId)
        {
            return await _appDbContext.Coupons
    .AsNoTracking()
    .FirstOrDefaultAsync(e => e.Id == couponId);
        }
    }
}
