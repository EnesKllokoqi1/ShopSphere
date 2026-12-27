using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ShopService.Application.DTOs.CategoryDTOs;
using ShopService.Application.Interfaces;
using System.Security.Claims;

namespace ShopService.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CategoriesController : ControllerBase
    {
        private readonly ICategoryService _categoryService;

        public CategoriesController(ICategoryService categoryService)
        {
            _categoryService = categoryService;
        }

        private Guid? GetCurrentUserId() =>
            Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;

        private UnauthorizedObjectResult NotAuthenticated() => Unauthorized(new
        {
            Status = "Error",
            Message = "Authentication is required.",
            Timestamp = DateTime.UtcNow
        });

        [Authorize(Policy = "AdminOnly")]
        [HttpPost]
        public async Task<ActionResult<CategoryResponseDTO>> CreateCategory([FromBody] CreateCategoryDTO createCategoryDTO)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var category = await _categoryService.CreateCategory(createCategoryDTO);
            if (category is null)
            {
                return Conflict(new
                {
                    Status = "Error",
                    Message = "There already exists a category with that name.",
                    Timestamp = DateTime.UtcNow
                });
            }

            return CreatedAtAction(
                nameof(GetCategoryById),
                new { categoryId = category.Id },
                category);
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpPut("{categoryId:guid}")]
        public async Task<ActionResult<CategoryResponseDTO>> UpdateCategory([FromBody] UpdateCategoryDTO updateCategoryDTO, [FromRoute] Guid categoryId)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var updatedCategory = await _categoryService.UpdateCategory(updateCategoryDTO, categoryId);
            if (updatedCategory is null)
            {
                return NotFound(new
                {
                    Status = "Error",
                    Message = "Category with that Id has not been found.",
                    Timestamp = DateTime.UtcNow
                });
            }

            return Ok(updatedCategory);
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpDelete("{categoryId:guid}")]
        public async Task<ActionResult> DeleteCategory([FromRoute] Guid categoryId)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var check = await _categoryService.DeleteCategory(categoryId);
            if (!check)
            {
                return NotFound(new
                {
                    Status = "Error",
                    Message = "Category can't be deleted. It may not exist or has subcategories/products linked to it.",
                    Timestamp = DateTime.UtcNow
                });
            }

            return NoContent();
        }

        [Authorize]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<CategoryResponseDTO>>> GetAllCategories([FromQuery] int pageNumber, [FromQuery] int pageSize)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var categories = await _categoryService.GetAllCategories(pageNumber, pageSize);
            return Ok(categories);
        }

        [Authorize]
        [HttpGet("{categoryId:guid}")]
        public async Task<ActionResult<CategoryResponseDTO>> GetCategoryById([FromRoute] Guid categoryId)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var category = await _categoryService.GetCategoryById(categoryId);
            if (category is null)
            {
                return NotFound(new
                {
                    Status = "Error",
                    Message = "Category with that Id was not found.",
                    Timestamp = DateTime.UtcNow
                });
            }

            return Ok(category);
        }
    }
}