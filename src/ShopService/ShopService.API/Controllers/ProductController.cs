using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopService.Application.DTOs.ProductDTOs;
using ShopService.Application.Interfaces;
using System.Security.Claims;

namespace ShopService.API.Controllers
{
    [Route("api/products")]
    [ApiController]
    public class ProductController : ControllerBase
    {
        private readonly IProductService _productService;

        public ProductController(IProductService productService)
        {
            _productService = productService;
        }

        private Guid? GetCurrentUserId() =>
            Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;

        private UnauthorizedObjectResult NotAuthenticated() => Unauthorized(new
        {
            Status = "Error",
            ErrorMessage = "Authentication is required.",
            Timestamp = DateTime.UtcNow
        });

        private NotFoundObjectResult ProductNotFound() => NotFound(new
        {
            Status = "Error",
            ErrorMessage = "Product not found.",
            Timestamp = DateTime.UtcNow
        });

        [Authorize]
        [HttpGet]
        public async Task<ActionResult> GetAllProducts([FromQuery] int pageNumber, [FromQuery] int pageSize)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var products = await _productService.GetAllProducts(pageNumber, pageSize);

            return Ok(new
            {
                Status = "Success",
                Message = $"Retrieved {products.Count()} products.",
                Data = products,
                Pagination = new { PageNumber = pageNumber, PageSize = pageSize },
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize]
        [HttpGet("{productId:guid}")]
        public async Task<ActionResult> GetProductById([FromRoute] Guid productId)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var product = await _productService.GetSpecificProduct(productId);
            if (product is null) return ProductNotFound();

            return Ok(new
            {
                Status = "Success",
                Message = "Product has been found.",
                Data = product,
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize]
        [HttpGet("categories")]
        public async Task<ActionResult> GetProductCategories([FromQuery] int pageNumber, [FromQuery] int pageSize)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var categories = await _productService.GetProductCategories(pageNumber, pageSize);

            return Ok(new
            {
                Status = "Success",
                Message = $"Retrieved {categories.Count()} product categories.",
                Data = categories,
                Pagination = new { PageNumber = pageNumber, PageSize = pageSize },
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpPost]
        public async Task<ActionResult> CreateProduct([FromBody] CreateProductDTO createProductDTO)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var createdProduct = await _productService.CreateProduct(createProductDTO);
            if (createdProduct is null)
            {
                return Conflict(new
                {
                    Status = "Error",
                    ErrorMessage = "Product could not be created. A product with this name/SKU/slug already exists.",
                    Timestamp = DateTime.UtcNow
                });
            }

            return CreatedAtAction(
                nameof(GetProductById),
                new { productId = createdProduct.Id },
                new
                {
                    Status = "Success",
                    Message = "Product created successfully.",
                    Data = createdProduct,
                    Timestamp = DateTime.UtcNow
                }
            );
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpPut("{productId:guid}")]
        public async Task<ActionResult> UpdateProduct([FromRoute] Guid productId, [FromBody] UpdateProductDTO updateProductDTO)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var updatedProduct = await _productService.UpdateProductDto(updateProductDTO, productId);
            if (updatedProduct is null) return ProductNotFound();

            return Ok(new
            {
                Status = "Success",
                Message = "Product updated successfully.",
                Data = updatedProduct,
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpDelete("{productId:guid}")]
        public async Task<ActionResult> DeleteProduct([FromRoute] Guid productId)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var success = await _productService.DeleteProduct(productId);
            if (!success) return ProductNotFound();

            return NoContent();
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpPut("{productId:guid}/stock")]
        public async Task<ActionResult> AdjustStock([FromRoute] Guid productId, [FromBody] AdjustStockDTO adjustStockDto)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var success = await _productService.AdjustStockAsync(productId, adjustStockDto.QuantityChange);
            if (!success)
            {
                return NotFound(new
                {
                    Status = "Error",
                    ErrorMessage = "Unable to adjust stock. Product may not exist, or the adjustment would result in negative stock.",
                    Timestamp = DateTime.UtcNow
                });
            }

            return Ok(new
            {
                Status = "Success",
                Message = "Stock successfully adjusted.",
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpGet("low-stock")]
        public async Task<ActionResult> GetLowStockProducts([FromQuery] int pageNumber, [FromQuery] int pageSize)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var lowStockProducts = await _productService.GetLowStockProductsAsync(pageNumber, pageSize);

            return Ok(new
            {
                Status = "Success",
                Message = $"Retrieved {lowStockProducts.Count()} low-stock products.",
                Data = lowStockProducts,
                Pagination = new { PageNumber = pageNumber, PageSize = pageSize },
                Timestamp = DateTime.UtcNow
            });
        }

        [AllowAnonymous]
        [HttpGet("featured")]
        public async Task<ActionResult> GetFeaturedProducts([FromQuery] int pageNumber, [FromQuery] int pageSize)
        {
            var featuredProducts = await _productService.GetFeaturedProducts(pageNumber, pageSize);

            return Ok(new
            {
                Status = "Success",
                Message = $"Retrieved {featuredProducts.Count()} featured products.",
                Data = featuredProducts,
                Pagination = new { PageNumber = pageNumber, PageSize = pageSize },
                Timestamp = DateTime.UtcNow
            });
        }

        [AllowAnonymous]
        [HttpGet("{productId:guid}/reviews")]
        public async Task<ActionResult> GetProductReviews([FromRoute] Guid productId, [FromQuery] int pageNumber, [FromQuery] int pageSize)
        {
            var productReviews = await _productService.GetProductReviews(productId, pageNumber, pageSize);

            return Ok(new
            {
                Status = "Success",
                Message = $"Retrieved {productReviews.Count()} reviews for this product.",
                Data = productReviews,
                Pagination = new { PageNumber = pageNumber, PageSize = pageSize },
                Timestamp = DateTime.UtcNow
            });
        }
    }

    public record AdjustStockDTO(int QuantityChange);
}