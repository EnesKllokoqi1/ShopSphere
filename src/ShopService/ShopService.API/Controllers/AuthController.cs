using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ShopService.Application.DTOs;
using ShopService.Application.DTOs.UserDTOs;
using ShopService.Application.Interfaces;
using System.Security.Claims;

namespace ShopService.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        [HttpPost("register")]
        public async Task<ActionResult<UserResponseDTO?>> RegisterUser([FromBody] UserRegisterDTO userRegisterDTO)
        {
            var user = await _authService.RegisterAsync(userRegisterDTO);
            if (user is null)
            {
                return Conflict(new
                {
                    Status = "Error",
                    Message = "A user with this email address already exists.",
                    Timestamp = DateTime.UtcNow
                });
            }

            return StatusCode(StatusCodes.Status201Created, new
            {
                Status = "Success",
                Message = "User account created successfully.",
                User = user,
                Timestamp = DateTime.UtcNow
            });
        }

        [HttpPost("login")]
        public async Task<ActionResult> LoginUser([FromBody] UserLoginDTO userLoginDTO)
        {
            var tokens = await _authService.LogInAsync(userLoginDTO);
            if (tokens is null)
            {
                return Unauthorized(new
                {
                    Status = "Error",
                    Message = "Invalid email or password.",
                    Timestamp = DateTime.UtcNow
                });
            }

            CreateCookies(tokens);
            return Ok(new
            {
                Status = "Success",
                Message = "User has logged in successfully.",
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize]
        [HttpPost("logout")]
        public async Task<ActionResult> LogOutUser()
        {
            if (!TryGetUserId(out var userId))
            {
                return Unauthorized(new
                {
                    Status = "Error",
                    Message = "User is not authenticated.",
                    Timestamp = DateTime.UtcNow
                });
            }
            await _authService.LogoutAsync(userId);
            DeleteCookies();
            return Ok(new
            {
                Status = "Success",
                Message = "User has logged out successfully.",
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize]
        [HttpDelete("me")]
        public async Task<ActionResult> DeleteUser()
        {
            if (!TryGetUserId(out var userId))
            {
                return Unauthorized(new
                {
                    Status = "Error",
                    Message = "User is not authenticated.",
                    Timestamp = DateTime.UtcNow
                });
            }
            var success = await _authService.DeleteUserAsync(userId);
            if (!success)
            {
                return Conflict(new
                {
                    Status = "Error",
                    Message = "Cannot delete account with existing orders or reviews.",
                    Timestamp = DateTime.UtcNow
                });
            }
            DeleteCookies();
            return Ok(new
            {
                Status = "Success",
                Message = "User account deleted successfully.",
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize]
        [HttpPut("me")]
        public async Task<ActionResult<UserResponseDTO?>> UpdateUser([FromBody] UserUpdateDTO userUpdateDTO)
        {
            if (!TryGetUserId(out var userId))
            {
                return Unauthorized(new
                {
                    Status = "Error",
                    Message = "User is not authenticated.",
                    Timestamp = DateTime.UtcNow
                });
            }

            var user = await _authService.UpdateUserAsync(userUpdateDTO, userId);
            if (user is null)
            {
                return NotFound(new
                {
                    Status = "Error",
                    Message = "User was not found.",
                    Timestamp = DateTime.UtcNow
                });
            }

            return Ok(new
            {
                Status = "Success",
                Message = "User details updated successfully.",
                User = user,
                Timestamp = DateTime.UtcNow
            });
        }

        [HttpPost("verify-email")]
        public async Task<ActionResult<VerifyEmailResponseDTO>> VerifyEmail([FromBody] VerifyEmailRequestDTO verifyEmailRequestDTO)
        {
            var response = await _authService.VerifyEmail(verifyEmailRequestDTO.EmailVerificationToken);
            return Ok(response);
        }

        [HttpPost("resend-verification")]
        public async Task<ActionResult<ResendVerificationResponseDTO?>> ResendVerificationToken([FromBody] ResendVerificationRequestDTO resendVerificationRequestDTO)
        {
            var user = await _authService.ResendVerificationAsync(resendVerificationRequestDTO.EmailAddress);

            if (user is null)
            {
                return Ok(new
                {
                    Status = "Success",
                    Message = "If the email requires verification, a new token has been generated.",
                    Timestamp = DateTime.UtcNow
                });
            }

            return Ok(new
            {
                Status = "Success",
                Message = "New verification token generated.",
                Data = user,
                Timestamp = DateTime.UtcNow
            });
        }
        [Authorize]
        [HttpGet("me")]
        public async Task<ActionResult<UserResponseDTO?>> GetCurrentUser()
        {
            if (!TryGetUserId(out var userId))
            {
                return Unauthorized(new
                {
                    Status = "Error",
                    Message = "User is not authenticated.",
                    Timestamp = DateTime.UtcNow
                });
            }

            var user = await _authService.GetUserByIdAsync(userId);
            if (user is null)
            {
                return NotFound(new
                {
                    Status = "Error",
                    Message = "User was not found.",
                    Timestamp = DateTime.UtcNow
                });
            }

            return Ok(user);
        }

        [HttpPost("refresh")]
        public async Task<ActionResult> RefreshTokens()
        {
            var refreshToken = Request.Cookies["refresh_token"];
            if (string.IsNullOrWhiteSpace(refreshToken))
            {
                return Unauthorized(new
                {
                    Status = "Error",
                    Message = "A valid session cookie is required to refresh tokens.",
                    Timestamp = DateTime.UtcNow
                });
            }

            var tokens = await _authService.RefreshTokens(refreshToken);
            if (tokens is null)
            {
                DeleteCookies();
                return Unauthorized(new
                {
                    Status = "Error",
                    Message = "Invalid or expired refresh token.",
                    Timestamp = DateTime.UtcNow
                });
            }

            CreateCookies(tokens);
            return Ok(new
            {
                Status = "Success",
                Message = "Tokens generated successfully.",
                Timestamp = DateTime.UtcNow
            });
        }

        #region Helper Methods

        private bool TryGetUserId(out Guid userId)
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(userIdClaim, out userId);
        }

        private void CreateCookies(TokenResponseDTO tokenResponseDTO)
        {
            var accessCookieOptions = new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Expires = DateTime.UtcNow.AddMinutes(15),
                Secure = true
            };

            var refreshCookieOptions = new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Expires = DateTime.UtcNow.AddDays(7),
                Secure = true,
                Path = "/api/auth/refresh"
            };

            Response.Cookies.Append("access_token", tokenResponseDTO.AccessToken, accessCookieOptions);
            Response.Cookies.Append("refresh_token", tokenResponseDTO.RefreshToken, refreshCookieOptions);
        }

        private void DeleteCookies()
        {
            Response.Cookies.Delete("access_token");
            Response.Cookies.Delete("refresh_token", new CookieOptions
            {
                Path = "/api/auth/refresh",
                Secure = true,
                SameSite = SameSiteMode.Lax
            });
        }

        #endregion
    }
}