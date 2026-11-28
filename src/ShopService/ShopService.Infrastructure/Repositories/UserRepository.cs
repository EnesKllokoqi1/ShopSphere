using Microsoft.EntityFrameworkCore;
using ShopService.Application.DTOs.UserDTOs;
using ShopService.Application.Interfaces;
using ShopService.Domain.Entities;
using ShopService.Infrastructure.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace ShopService.Infrastructure.Repositories
{
    public class UserRepository : IUserRepository
    {
        private readonly AppDbContext _appDbContext;
        public UserRepository(AppDbContext appDbContext)
        {
            _appDbContext = appDbContext;
        }
        public async Task<User> CreateUser(User user)
        {
            await _appDbContext.Users.AddAsync(user);
            await _appDbContext.SaveChangesAsync();
            return user;
        }

        public async Task<bool> DeleteUser(Guid guid)
        {
            var user = await _appDbContext.Users
           .FirstOrDefaultAsync(u => u.Id == guid);
            if (user is null) return false;

            bool hasOrders = await _appDbContext.Orders.AnyAsync(o => o.UserId == guid);
            bool hasReviews = await _appDbContext.Reviews.AnyAsync(r => r.UserId == guid);
            if (hasOrders || hasReviews) return false;

            _appDbContext.Users.Remove(user);
            await _appDbContext.SaveChangesAsync();
            return true;
        }

        public async Task<bool> EmailExistsAsync(string email)
        {
            var normalizedEmail = email.Trim().ToLower();
            var check = await _appDbContext.Users.AnyAsync(e=>e.EmailAddress.ToLower()==normalizedEmail);
            if (check) { return true; }
            return false;
        }
        public async Task<User?> GetByEmailAsync(string email)
        {
            var normalizedEmail = email.Trim().ToLower();
            var user = await _appDbContext.Users.FirstOrDefaultAsync(e => e.EmailAddress.ToLower() == normalizedEmail);
            if (user is not null)
            {
                return user;
            }
            return null;
        }

        public async Task<User?> GetUser(Guid guid)
        {
            return await _appDbContext.Users.FindAsync(guid);
        }

        public async Task<User?> UpdateUser(User updatedUser, Guid guid)
        {
            var user = await GetUser(guid);
            if (user is null) return null;

            var newEmail = updatedUser.EmailAddress?.Trim().ToLower();
            if (!string.IsNullOrWhiteSpace(newEmail) &&
                !string.Equals(user.EmailAddress, newEmail, StringComparison.OrdinalIgnoreCase))
            {
                bool exists = await _appDbContext.Users
                    .AnyAsync(u => u.Id != guid && u.EmailAddress.ToLower() == newEmail);
                if (exists) return null;

                user.EmailAddress = newEmail;
                user.IsEmailVerified = false;
                user.EmailVerificationToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
                user.EmailVerificationTokenExpiry = DateTime.UtcNow.AddHours(24);
            }

            if (!string.IsNullOrWhiteSpace(updatedUser.FirstName))
                user.FirstName = updatedUser.FirstName.Trim();
            if (!string.IsNullOrWhiteSpace(updatedUser.LastName))
                user.LastName = updatedUser.LastName.Trim();
            if (updatedUser.Age > 0)
                user.Age = updatedUser.Age;
            if (!string.IsNullOrWhiteSpace(updatedUser.PhoneNumber))
                user.PhoneNumber = updatedUser.PhoneNumber.Trim();
            if (updatedUser.Gender.HasValue)
                user.Gender = updatedUser.Gender.Value;

            await _appDbContext.SaveChangesAsync();
            return user;
        }
        public async Task SaveChanges()
        {
            await _appDbContext.SaveChangesAsync();
        }

        public async Task<User?> CheckUserRefreshToken(string refreshToken)
        {
            var checkedUser = await _appDbContext.Users.FirstOrDefaultAsync(e => e.RefreshToken == refreshToken);
            if (checkedUser == null)
            {
                return null;
            }
            if (checkedUser.RefreshTokenExpiryTime <= DateTime.UtcNow)
            {
                checkedUser.RefreshToken = null;
                checkedUser.RefreshTokenExpiryTime = null;
                await _appDbContext.SaveChangesAsync();
                return null;
            }
            return checkedUser;
        }

        public async Task<User?> CheckEmailVerificationToken(string emailVerificationToken)
        {
            var user = await _appDbContext.Users.FirstOrDefaultAsync(e => e.EmailVerificationToken == emailVerificationToken);
            if (user is null)
            {
                return null;
            }
            return user;
        }

        public async Task<User?> GetUserById(Guid userId)
        {
            return await _appDbContext.Users.FindAsync(userId);
        }
    }
}
