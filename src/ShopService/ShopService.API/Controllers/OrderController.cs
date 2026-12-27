using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopService.Application.DTOs.OrderDTOs;
using ShopService.Application.Interfaces;
using ShopService.Domain.Enums;
using System.Security.Claims;

namespace ShopService.API.Controllers
{
    [Route("api/orders")]
    [ApiController]
    public class OrderController : ControllerBase
    {
        private readonly IOrderService _orderService;

        public OrderController(IOrderService orderService)
        {
            _orderService = orderService;
        }

        private Guid? GetCurrentUserId() =>
            Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;

        private bool IsOwnerOrAdmin(Guid? ownerId) =>
            User.IsInRole(nameof(UserRole.Admin)) ||
            (ownerId is not null && GetCurrentUserId() == ownerId);

        private async Task<OrderResponseDTO?> GetAccessibleOrderAsync(Guid orderId)
        {
            var order = await _orderService.GetOrderByIdAsync(orderId);
            return order is not null && IsOwnerOrAdmin(order.UserId) ? order : null;
        }

        private NotFoundObjectResult OrderNotFound() => NotFound(new
        {
            Status = "Error",
            ErrorMessage = "Order not found.",
            Timestamp = DateTime.UtcNow
        });

        private UnauthorizedObjectResult NotAuthenticated() => Unauthorized(new
        {
            Status = "Error",
            ErrorMessage = "Authentication is required.",
            Timestamp = DateTime.UtcNow
        });

        [Authorize]
        [HttpPost]
        public async Task<ActionResult<OrderResponseDTO>> MakeOrderAsync([FromBody] PlaceOrderDTO placeOrderDTO)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            try
            {
                var result = await _orderService.MakeOrderAsync(placeOrderDTO, userId.Value);
                if (result is null)
                {
                    return StatusCode(500, new
                    {
                        Status = "Error",
                        ErrorMessage = "Order could not be created.",
                        Timestamp = DateTime.UtcNow
                    });
                }

                return CreatedAtAction(
                    nameof(GetOrderById),
                    new { orderId = result.Id },
                    result);
            }
            catch (InvalidOperationException ex)
            {
                Console.WriteLine(ex.ToString());
                return BadRequest(new
                {
                    Status = "Error",
                    ErrorMessage = ex.Message,
                    Timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
                return StatusCode(500, new
                {
                    Status = "Error",
                    ErrorMessage = "An unexpected error occurred.",
                    Timestamp = DateTime.UtcNow
                });
            }
        }

        [Authorize]
        [HttpGet("{orderId:guid}")]
        public async Task<ActionResult<OrderResponseDTO>> GetOrderById([FromRoute] Guid orderId)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var result = await GetAccessibleOrderAsync(orderId);
            if (result is null) return OrderNotFound();

            return Ok(new
            {
                Status = "Success",
                Message = "Order has been found.",
                Order = result,
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize]
        [HttpPut("{orderId:guid}")]
        public async Task<ActionResult<OrderResponseDTO>> UpdateOrder([FromBody] UpdateOrderDTO updateOrderDTO, [FromRoute] Guid orderId)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var existing = await GetAccessibleOrderAsync(orderId);
            if (existing is null) return OrderNotFound();

            if (existing.OrderStatus != OrderStatus.Pending && !User.IsInRole(nameof(UserRole.Admin)))
            {
                return Conflict(new
                {
                    Status = "Error",
                    ErrorMessage = "Only pending orders can be edited.",
                    Timestamp = DateTime.UtcNow
                });
            }

            var order = await _orderService.UpdateOrderAsync(updateOrderDTO, orderId);
            if (order is null) return OrderNotFound();

            return Ok(new
            {
                Status = "Success",
                Message = "Order updated successfully.",
                Data = order,
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize]
        [HttpPost("{orderId:guid}/cancel")]
        public async Task<ActionResult<OrderResponseDTO>> CancelOrder([FromRoute] Guid orderId, [FromBody] OrderNotesDTO? reason = null)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            if (await GetAccessibleOrderAsync(orderId) is null) return OrderNotFound();

            var order = await _orderService.CancelOrderAsync(orderId, reason?.Notes);
            if (order is null) return OrderNotFound();

            return Ok(new
            {
                Status = "Success",
                Message = "Order cancelled successfully.",
                Order = order,
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize]
        [HttpGet("me/orders")]
        public async Task<ActionResult> GetMyOrders([FromQuery] int pageNumber, [FromQuery] int pageSize)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var userOrders = await _orderService.GetOrdersByUserIdAsync(userId.Value, pageNumber, pageSize);

            return Ok(new
            {
                Status = "Success",
                Message = $"Retrieved {userOrders.Count()} orders for the user.",
                Data = userOrders,
                Pagination = new { PageNumber = pageNumber, PageSize = pageSize },
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize]
        [HttpGet("me/total-spent")]
        public async Task<ActionResult> GetMyTotalSpent()
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var result = await _orderService.GetTotalSpentByUserAsync(userId.Value);

            return Ok(new
            {
                Status = "Success",
                Total = result,
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize]
        [HttpGet("me/count")]
        public async Task<ActionResult> GetMyOrderCount()
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var result = await _orderService.GetOrderCountByUserAsync(userId.Value);

            return Ok(new
            {
                Status = "Success",
                Data = result,
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpGet]
        public async Task<ActionResult> GetAllAsync([FromQuery] int pageNumber, [FromQuery] int pageSize)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var orders = await _orderService.GetAllAsync(pageNumber, pageSize);

            return Ok(new
            {
                Status = "Success",
                Message = $"Retrieved {orders.Count()} orders.",
                Data = orders,
                Pagination = new { PageNumber = pageNumber, PageSize = pageSize },
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpDelete("{orderId:guid}")]
        public async Task<ActionResult> DeleteOrder([FromRoute] Guid orderId)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var order = await _orderService.GetOrderByIdAsync(orderId);
            if (order is null) return OrderNotFound();

            await _orderService.DeleteOrderAsync(orderId);
            return NoContent();
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpGet("{orderId:guid}/status")]
        public async Task<ActionResult> GetOrderStatus([FromRoute] Guid orderId)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var status = await _orderService.GetOrderStatusAsync(orderId);
            if (status is null) return OrderNotFound();

            return Ok(new
            {
                Status = "Success",
                OrderStatus = status.ToString(),
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpPost("{orderId:guid}/confirm")]
        public async Task<ActionResult<OrderResponseDTO>> ConfirmOrder([FromRoute] Guid orderId)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var order = await _orderService.ConfirmOrderAsync(orderId);
            if (order is null) return OrderNotFound();

            return Ok(new
            {
                Status = "Success",
                Message = "Order confirmed successfully.",
                Order = order,
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpPost("{orderId:guid}/process")]
        public async Task<ActionResult<OrderResponseDTO>> ProcessOrder([FromRoute] Guid orderId, [FromBody] OrderNotesDTO? notes = null)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var order = await _orderService.ProcessOrderAsync(orderId, notes);
            if (order is null) return OrderNotFound();

            return Ok(new
            {
                Status = "Success",
                Message = "Order processed successfully.",
                Order = order,
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpPost("{orderId:guid}/ship")]
        public async Task<ActionResult<OrderResponseDTO>> ShipOrder([FromRoute] Guid orderId, [FromBody] ShipOrderDTO shipOrderDTO)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var order = await _orderService.ShipOrderAsync(orderId, shipOrderDTO);
            if (order is null) return OrderNotFound();

            return Ok(new
            {
                Status = "Success",
                Message = "Order shipped successfully.",
                Order = order,
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpPost("{orderId:guid}/deliver")]
        public async Task<ActionResult<OrderResponseDTO>> DeliverOrder([FromRoute] Guid orderId, [FromBody] OrderNotesDTO? deliveryNotes = null)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var order = await _orderService.DeliverOrderAsync(orderId, deliveryNotes);
            if (order is null) return OrderNotFound();

            return Ok(new
            {
                Status = "Success",
                Message = "Order delivered successfully.",
                Order = order,
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpPost("{orderId:guid}/return")]
        public async Task<ActionResult<OrderResponseDTO>> ReturnOrder([FromRoute] Guid orderId, [FromBody] ReturnOrderDTO returnOrderDTO)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var order = await _orderService.ReturnOrderAsync(orderId, returnOrderDTO);
            if (order is null) return OrderNotFound();

            return Ok(new
            {
                Status = "Success",
                Message = "Order returned successfully.",
                Order = order,
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpPut("{orderId:guid}/payment-status")]
        public async Task<ActionResult> UpdatePaymentStatus([FromRoute] Guid orderId, [FromBody] UpdatePaymentStatusDTO paymentStatus)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var result = await _orderService.UpdatePaymentStatusAsync(orderId, paymentStatus);
            if (!result) return OrderNotFound();

            return Ok(new
            {
                Status = "Success",
                Message = "Payment status updated successfully.",
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpGet("status")]
        public async Task<ActionResult> GetOrdersByStatus([FromQuery] OrderStatus orderStatus, [FromQuery] int pageNumber, [FromQuery] int pageSize)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var ordersByStatus = await _orderService.GetOrdersByStatusAsync(orderStatus, pageNumber, pageSize);

            return Ok(new
            {
                Status = "Success",
                Message = $"Retrieved {ordersByStatus.Count()} orders by status.",
                Data = ordersByStatus,
                Pagination = new { PageNumber = pageNumber, PageSize = pageSize },
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpGet("date-range")]
        public async Task<ActionResult> GetOrdersByDateRange([FromQuery] DateTime startDate, [FromQuery] DateTime endDate)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var orders = await _orderService.GetOrdersByDateRangeAsync(startDate, endDate);

            return Ok(new
            {
                Status = "Success",
                Message = $"Retrieved {orders.Count()} orders by date range.",
                Data = orders,
                StartDate = startDate,
                EndDate = endDate,
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpGet("count")]
        public async Task<ActionResult> GetTotalOrderCount()
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var result = await _orderService.GetTotalOrderCountAsync();

            return Ok(new
            {
                Status = "Success",
                Data = result,
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpGet("status/count")]
        public async Task<ActionResult> GetOrderCountByStatus([FromQuery] OrderStatus orderStatus)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var result = await _orderService.GetOrderCountByStatusAsync(orderStatus);

            return Ok(new
            {
                Status = "Success",
                Data = result,
                OrderStatus = orderStatus.ToString(),
                Timestamp = DateTime.UtcNow
            });
        }

        [Authorize(Policy = "AdminOnly")]
        [HttpGet("date-range/count")]
        public async Task<ActionResult> GetOrderCountByDateRange([FromQuery] DateTime startDate, [FromQuery] DateTime endDate)
        {
            var userId = GetCurrentUserId();
            if (userId is null) return NotAuthenticated();

            var result = await _orderService.GetOrderCountByDateRangeAsync(startDate, endDate);

            return Ok(new
            {
                Status = "Success",
                Data = result,
                StartDate = startDate,
                EndDate = endDate,
                Timestamp = DateTime.UtcNow
            });
        }
    }
}