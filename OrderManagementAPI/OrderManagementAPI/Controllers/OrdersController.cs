using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Mvc;
using OrderManagementAPI.Data;
using OrderManagementAPI.Models;

namespace OrderManagementAPI.Controllers
{
    [ApiController]
    [Route("api/orders")]
    public class OrdersController : ControllerBase
    {
        private readonly OrdersData _ordersData;
        private readonly ProductsData _productsData;
        private readonly string _grpcUrl;
        private readonly ILogger<OrdersController> _logger;

        public OrdersController(
            OrdersData ordersData,
            ProductsData productsData,
            IConfiguration configuration,
            ILogger<OrdersController> logger)
        {
            _ordersData = ordersData;
            _productsData = productsData;
            _grpcUrl = configuration["GrpcServices:OrderCalculatorUrl"] ??
                throw new InvalidOperationException("");
            _logger = logger;
        }

        [HttpGet]
        public IActionResult GetOrders()
        {
            _logger.LogInformation("Received request to list all orders.");

            return Ok(_ordersData.GetAll());
        }

        [HttpGet("{id:int}")]
        public IActionResult GetOrder(int id)
        {
            if (id <= 0)
            {
                return BadRequest("Order ID must be greater than zero.");
            }

            _logger.LogInformation("Received request to get order {OrderId}.", id);

            Order? order = _ordersData.GetById(id);

            if (order == null)
            {
                return NotFound("Order not found.");
            }

            return Ok(order);
        }

        [HttpPost]
        public async Task<IActionResult> CreateOrder([FromBody] Order order)
        {
            _logger.LogInformation("Received request to create a new order.");

            IActionResult? validationError = ValidateAndSetPrices(order);

            if (validationError != null)
            {
                return validationError;
            }

            try
            {
                OrderCalculationResponse calc = await CalculateOrderWithGrpc(order.Items);
                order.Subtotal = (decimal)calc.Subtotal;
                order.Discount = (decimal)calc.Discount;
                order.Total = (decimal)calc.Total;
            }
            catch (RpcException ex)
            {
                _logger.LogError(ex, "gRPC error calculating order totals.");

                if (ex.StatusCode == Grpc.Core.StatusCode.Unavailable)
                {
                    return StatusCode(503, "Calculation service (gRPC) is currently unavailable.");
                }

                return BadRequest($"Order calculation failed: {ex.Status.Detail}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error communicating with gRPC service.");

                return StatusCode(503, "Calculation service (gRPC) is currently unavailable.");
            }

            Order savedOrder = _ordersData.Add(order);

            _logger.LogInformation("Order {OrderId} created successfully. Total: {Total:F2} €", savedOrder.Id, savedOrder.Total);

            return CreatedAtAction(nameof(GetOrder), new { id = savedOrder.Id }, savedOrder);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateOrder(int id, [FromBody] Order order)
        {
            if (id <= 0)
            {
                return BadRequest("Order ID must be greater than zero.");
            }

            _logger.LogInformation("Received request to update order {OrderId}.", id);

            Order? existingOrder = _ordersData.GetById(id);
            if (existingOrder == null)
            {
                return NotFound("Order not found.");
            }

            IActionResult? validationError = ValidateAndSetPrices(order);
            if (validationError != null)
            {
                return validationError;
            }

            decimal subtotal, discount, total;
            try
            {
                OrderCalculationResponse calc = await CalculateOrderWithGrpc(order.Items);
                subtotal = (decimal)calc.Subtotal;
                discount = (decimal)calc.Discount;
                total = (decimal)calc.Total;
            }
            catch (RpcException ex)
            {
                _logger.LogError(ex, "gRPC error recalculating order {OrderId}.", id);

                if (ex.StatusCode == Grpc.Core.StatusCode.Unavailable)
                {
                    return StatusCode(503, "Calculation service (gRPC) is currently unavailable.");
                }

                return BadRequest($"Order calculation failed: {ex.Status.Detail}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error communicating with gRPC service.");

                return StatusCode(503, "Calculation service (gRPC) is currently unavailable.");
            }

            order.Id = id;
            order.Subtotal = subtotal;
            order.Discount = discount;
            order.Total = total;

            bool updated = _ordersData.Update(order);
            if (!updated)
            {
                return NotFound("Order not found for update.");
            }

            Order? updatedOrder = _ordersData.GetById(id);

            _logger.LogInformation("Order {OrderId} updated successfully. New total: {Total:F2} €", id, updatedOrder?.Total);

            return Ok(updatedOrder);
        }

        [HttpDelete("{id:int}")]
        public IActionResult DeleteOrder(int id)
        {
            if (id <= 0)
            {
                return BadRequest("Order ID must be greater than zero.");
            }

            _logger.LogInformation("Received request to delete order {OrderId}.", id);

            Order? existing = _ordersData.GetById(id);
            if (existing == null)
            {
                return NotFound("Order not found.");
            }

            _ordersData.Delete(id);

            _logger.LogInformation("Order {OrderId} deleted successfully.", id);

            return NoContent();
        }

        private async Task<OrderCalculationResponse> CalculateOrderWithGrpc(List<OrderItem> items)
        {
            using GrpcChannel channel = GrpcChannel.ForAddress(_grpcUrl);
            OrderCalculator.OrderCalculatorClient client = new(channel);

            OrderCalculationRequest request = new();
            foreach (OrderItem item in items)
            {
                request.Items.Add(new CalculationItem
                {
                    UnitPrice = (double)item.UnitPrice,
                    Quantity = item.Quantity
                });
            }

            return await client.CalculateOrderAsync(request);
        }

        private IActionResult? ValidateAndSetPrices(Order order)
        {
            if (order == null)
            {
                return BadRequest("Order data is required.");
            }

            if (string.IsNullOrWhiteSpace(order.CustomerName))
            {
                return BadRequest("Customer name cannot be empty.");
            }

            if (order.Items == null || order.Items.Count == 0)
            {
                return BadRequest("The order must contain at least one item.");
            }

            List<int> seenProductIds = [];

            foreach (OrderItem item in order.Items)
            {
                if (item.ProductId <= 0)
                {
                    return BadRequest("Product ID must be greater than zero.");
                }

                if (item.Quantity <= 0)
                {
                    return BadRequest("Product quantity must be greater than zero.");
                }

                if (seenProductIds.Contains(item.ProductId))
                {
                    return StatusCode(409, $"Duplicate product (ID {item.ProductId}): You cannot add the same product multiple times in the same order. Please combine the quantities into a single item.");
                }
                seenProductIds.Add(item.ProductId);

                Product? product = _productsData.GetById(item.ProductId);
                if (product == null)
                {
                    return BadRequest($"Product with ID {item.ProductId} does not exist in the catalog.");
                }

                item.UnitPrice = product.UnitPrice;
            }

            return null;
        }
    }
}
