using Microsoft.EntityFrameworkCore;
using ShopService.Application.DTOs.CartDTOs;
using ShopService.Application.DTOs.CategoryDTOs;
using ShopService.Application.Interfaces;
using ShopService.Domain.Entities;
using ShopService.Infrastructure.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using System.Threading.Tasks;

namespace ShopService.Infrastructure.Repositories
{
    public class CartRepository : ICartRepository
    {
        private readonly AppDbContext _appDbContext;
        public CartRepository(AppDbContext appDbContext)
        {
            _appDbContext = appDbContext;
        }
        public async Task<CartItem?> AddCartItemToCart(CartItem cartItem, Guid userId)
        {
            var cart = await _appDbContext.Carts.FirstOrDefaultAsync(c => c.UserId == userId);
            if (cart is null) return null; 

            cartItem.CartId = cart.Id;

            var existing = await _appDbContext.CartItems
                .Include(e => e.Product)
                .FirstOrDefaultAsync(e => e.CartId == cart.Id && e.ProductId == cartItem.ProductId);

            if (existing is not null)
            {
                var affected = await _appDbContext.CartItems
         .Where(ci => ci.Id == existing.Id
                   && ci.Product.StockQuantity >= ci.Quantity + cartItem.Quantity)
         .ExecuteUpdateAsync(s => s
             .SetProperty(ci => ci.Quantity, ci => ci.Quantity + cartItem.Quantity)
             .SetProperty(ci => ci.UnitPrice, ci => ci.Product.Price)
             .SetProperty(ci => ci.UpdatedAt, DateTime.UtcNow));

                if (affected == 0) return null;
                return await _appDbContext.CartItems
                    .Include(ci => ci.Product)
                    .FirstOrDefaultAsync(ci => ci.Id == existing.Id);
            }

            var product = await _appDbContext.Products.FindAsync(cartItem.ProductId);
            if (product is null || product.StockQuantity < cartItem.Quantity) return null;

            cartItem.Product = product;
            cartItem.UnitPrice = product.Price;
            _appDbContext.CartItems.Add(cartItem);
            await _appDbContext.SaveChangesAsync();
            return cartItem;

        }

        public async Task<Cart?> CreateCart(Cart cart,Guid userId)
        {
            if (await _appDbContext.Carts.AnyAsync(e => e.UserId == userId))
                return null;

            var merged = cart.Items
                .GroupBy(i => i.ProductId)
                .Select(g => new CartItem
                {
                    ProductId = g.Key,
                    Quantity = g.Sum(i => i.Quantity)
                })
                .ToList();

            var productIds = merged.Select(i => i.ProductId).ToList();
            var products = await _appDbContext.Products
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            foreach (var item in merged)
            {
                if (!products.TryGetValue(item.ProductId, out var product))
                    return null;

                if (product.StockQuantity < item.Quantity)
                    return null;

                item.Product = product;
                item.UnitPrice = product.Price;
            }

            cart.UserId = userId;
            cart.Items = merged;

            _appDbContext.Carts.Add(cart);
            await _appDbContext.SaveChangesAsync();
            return cart;
        }

        public async Task<bool> DeleteCart(Guid cartId,Guid userId)
        {
            var cart = await _appDbContext.Carts
          .FirstOrDefaultAsync(e => e.Id == cartId && e.UserId == userId);
            if (cart is null) return false;
            _appDbContext.Carts.Remove(cart);
            await _appDbContext.SaveChangesAsync();
            return true;
        }

        public async Task<IEnumerable<CartItemResponseDTO>> GetAllCartItems(Guid userId,int pageNumber = 1, int pageSize = 10)
        {
           return await _appDbContext.CartItems
        .AsNoTracking()
        .Where(e => e.Cart.UserId == userId)
        .OrderBy(e => e.CreatedAt)
        .ThenBy(e => e.Id)
        .Skip((pageNumber - 1) * pageSize)
        .Take(pageSize)
        .Select(MapToCartItemResponseDTO())
        .ToListAsync();

        }

        public async Task<CartItem?> GetCartItemById(Guid cartItemId,Guid userId)
        {
            var cartItem = await 
                _appDbContext.CartItems.Include(e=>e.Cart).Include(e=>e.Product).FirstOrDefaultAsync(e => e.Id == cartItemId &&e.Cart.UserId==userId);
            return cartItem;
        }

        public async Task<Cart?> GetUsersCart(Guid userId)
        {
            var cart = await _appDbContext.Carts
            .AsNoTracking()
            .Include(e => e.Items)
            .ThenInclude(e => e.Product)
            .FirstOrDefaultAsync(e => e.UserId == userId);
            return cart;
        }

        public async Task<bool> RemoveCartItemFromCart(Guid cartItemId,Guid userId)
        {
            var result = await _appDbContext.CartItems.Include(e=>e.Cart).FirstOrDefaultAsync(e=>e.Id==cartItemId && e.Cart.UserId==userId);
            if (result is null) return false ;
             _appDbContext.Remove(result);
            await _appDbContext.SaveChangesAsync();
            return true;
        }

        public async Task<CartItem?> UpdateCartItem(CartItem updatedCartItem, Guid cartItemId,Guid userId)
        {
            var affected = await _appDbContext.CartItems
    .Where(ci => ci.Id == cartItemId
              && ci.Cart.UserId == userId
              && updatedCartItem.Quantity > 0
              && ci.Product.StockQuantity >= updatedCartItem.Quantity)
    .ExecuteUpdateAsync(s => s
        .SetProperty(ci => ci.Quantity, updatedCartItem.Quantity)
        .SetProperty(ci => ci.UpdatedAt, DateTime.UtcNow));

            if (affected == 0) return null;

            return await _appDbContext.CartItems
                .Include(ci => ci.Product)
                .FirstOrDefaultAsync(ci => ci.Id == cartItemId);
        }
        private static Expression<Func<CartItem, CartItemResponseDTO>> MapToCartItemResponseDTO()
        {
            return i => new CartItemResponseDTO
            {
                Id = i.Id,
                ProductId = i.ProductId,
                ProductName = i.Product != null ? i.Product.Name : string.Empty,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                CreatedAt=i.CreatedAt,
                UpdatedAt=i.UpdatedAt

            };
        }
    }
}
