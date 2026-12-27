using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ShopService.Application.DTOs.ReviewDTOs;
using ShopService.Application.Interfaces;
using ShopService.Domain.Entities;
using System.Security.Claims;

namespace ShopService.API.Controllers
{
    [Route("api/reviews")]
    [ApiController]
    public class ReviewController : ControllerBase
    {
        private readonly IReviewService _reviewService;
        public ReviewController(IReviewService reviewService)
        {
            _reviewService = reviewService;
        }
        private Guid? GetCurrentUserId() =>
        Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;
        [Authorize]
        [HttpPost]
        public async Task<ActionResult<ReviewResponseDTO>> MakeReview([FromBody] MakeReviewDTO makeReviewDTO)
        {
            var userId = GetCurrentUserId();
            if (userId is null)
                return Unauthorized(new { Status = "Error", Message = "Authentication is required.", Timestamp = DateTime.UtcNow });

            var review = await _reviewService.CreateReviewAsync(makeReviewDTO, userId.Value);
            if (review is null)
            {
                return BadRequest(new
                {
                    Status = "Error",
                    Message = "Review could not be created. You may have already reviewed this product, or the product does not exist.",
                    Timestamp = DateTime.UtcNow
                });
            }

            return CreatedAtAction(
                nameof(GetReviewById),
                new { reviewId = review.Id },
                new
                {
                    Status = "Success",
                    Message = "Review created successfully.",
                    Data = review,
                    Timestamp = DateTime.UtcNow
                });
        }

        [Authorize]
        [HttpDelete("{reviewId:guid}")]
        public async Task<ActionResult> DeleteReview([FromRoute] Guid reviewId)
        {

            var userId = GetCurrentUserId();
            if (userId is null)
                return Unauthorized(new { Status = "Error", Message = "Authentication is required.", Timestamp = DateTime.UtcNow });

            var existing = await _reviewService.GetReviewByIdAsync(reviewId);
            if (existing is null)
                return NotFound(new { Status = "Error", Message = $"Review with ID '{reviewId}' was not found.", Timestamp = DateTime.UtcNow });

            if (existing.UserId != userId.Value)
                return StatusCode(403, new { Status = "Error", Message = "You can only delete your own reviews.", Timestamp = DateTime.UtcNow });

            var isDeleted = await _reviewService.DeleteReviewAsync(reviewId);
            if (!isDeleted)
                return NotFound(new { Status = "Error", Message = $"Review with ID '{reviewId}' was not found.", Timestamp = DateTime.UtcNow });

            return NoContent();
        }
        [Authorize]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ReviewResponseDTO>>> GetAllReviews([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10)
        {
            var userId = GetCurrentUserId();
            if (userId is null)
            {
                return Unauthorized(new { Status = "Error", Message = "Authentication is required.", Timestamp = DateTime.UtcNow });
            }
            var reviews = await _reviewService.GetAllReviewsAsync(pageNumber, pageSize);
            return Ok(new
            {
                Status = "Success",
                Message = $"Retrieved {reviews.Count()} reviews.",
                Data = reviews,
                Pagination = new
                {
                    PageNumber = pageNumber,
                    PageSize = pageSize
                },
                Timestamp = DateTime.UtcNow
            });
        }
        [Authorize]
        [HttpGet("{reviewId:guid}")]
        public async Task<ActionResult<ReviewResponseDTO>> GetReviewById([FromRoute] Guid reviewId)
        {
            var userId = GetCurrentUserId();
            if (userId is null)
            {
                return Unauthorized(new { Status = "Error", Message = "Authentication is required.", Timestamp = DateTime.UtcNow });
            }
            var review = await _reviewService.GetReviewByIdAsync(reviewId);
            if (review is null)
            {
                return NotFound(new
                {
                    Status = "Error",
                    Message = $"Review with ID '{reviewId}' was not found.",
                    Timestamp = DateTime.UtcNow
                });
            }
            return Ok(new
            {
                Status = "Success",
                Message = "Review retrieved successfully.",
                Data = review,
                Timestamp = DateTime.UtcNow
            });
        }
        [Authorize]
        [HttpGet("me")]
        public async Task<ActionResult<IEnumerable<ReviewResponseDTO>>> GetMyReviews([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10)
        {
            var userID = GetCurrentUserId();
            if (userID is null)
            {
                return Unauthorized(new
                {
                    Status = "Error",
                    Message = "Authentication is required.",
                    Timestamp = DateTime.UtcNow
                });
            }
            var reviews = await _reviewService.GetReviewsByUserIdAsync(userID.Value, pageNumber, pageSize);
            return Ok(new
            {
                Status = "Success",
                Message = reviews.Any()
                    ? $"Retrieved {reviews.Count()} reviews for user ID '{userID}'."
                    : $"No reviews found for user ID '{userID}'.",
                Data = reviews,
                Pagination = new
                {
                    PageNumber = pageNumber,
                    PageSize = pageSize
                },
                Timestamp = DateTime.UtcNow
            });
        }
        [Authorize(Policy = "AdminOnly")]
        [HttpGet("user/{userId:guid}")]
        public async Task<ActionResult<IEnumerable<ReviewResponseDTO>>> GetReviewsByUserId([FromRoute] Guid userId, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10)
        {
            var reviews = await _reviewService.GetReviewsByUserIdAsync(userId, pageNumber, pageSize);
            return Ok(new
            {
                Status = "Success",
                Message = reviews.Any()
                    ? $"Retrieved {reviews.Count()} reviews for user ID '{userId}'."
                    : $"No reviews found for user ID '{userId}'.",
                Data = reviews,
                Pagination = new
                {
                    PageNumber = pageNumber,
                    PageSize = pageSize
                },
                Timestamp = DateTime.UtcNow
            });
        }
        [Authorize]
        [HttpPut("{reviewId:guid}")]
        public async Task<ActionResult<ReviewResponseDTO>> UpdateReview([FromBody] UpdateReviewDTO updateReviewDTO, [FromRoute] Guid reviewId)
        {
            var userId = GetCurrentUserId();
            if (userId is null)
                return Unauthorized(new { Status = "Error", Message = "Authentication is required.", Timestamp = DateTime.UtcNow });

            var existing = await _reviewService.GetReviewByIdAsync(reviewId);
            if (existing is null)
                return NotFound(new { Status = "Error", Message = $"Review with ID '{reviewId}' was not found.", Timestamp = DateTime.UtcNow });

            if (existing.UserId != userId.Value)
                return StatusCode(403, new { Status = "Error", Message = "You can only edit your own reviews.", Timestamp = DateTime.UtcNow });

            var review = await _reviewService.UpdateReviewAsync(updateReviewDTO, reviewId);
            if (review is null)
                return NotFound(new { Status = "Error", Message = $"Review with ID '{reviewId}' was not found. Update failed.", Timestamp = DateTime.UtcNow });

            return Ok(new { Status = "Success", Message = "Review updated successfully.", Data = review, Timestamp = DateTime.UtcNow });
        }
    }
}