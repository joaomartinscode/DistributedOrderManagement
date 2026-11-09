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
            _logger.LogInformation("Recebido pedido para listar todas as encomendas.");

            return Ok(_ordersData.GetAll());
        }

        [HttpGet("{id:int}")]
        public IActionResult GetOrder(int id)
        {
            if (id <= 0)
            {
                return BadRequest("O ID da encomenda deve ser superior a zero.");
            }

            _logger.LogInformation("Recebido pedido para consultar a encomenda {OrderId}.", id);

            Order? order = _ordersData.GetById(id);

            if (order == null)
            {
                return NotFound("Encomenda não encontrada.");
            }

            return Ok(order);
        }

        [HttpPost]
        public async Task<IActionResult> CreateOrder([FromBody] Order order)
        {
            _logger.LogInformation("Recebido pedido para criar nova encomenda.");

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
                _logger.LogError(ex, "Erro gRPC ao calcular valores da encomenda.");

                if (ex.StatusCode == Grpc.Core.StatusCode.Unavailable)
                {
                    return StatusCode(503, "Serviço de cálculo indisponível.");
                }

                return BadRequest($"Erro no cálculo da encomenda: {ex.Status.Detail}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro inesperado ao contactar o serviço gRPC.");

                return StatusCode(503, "Serviço de cálculo indisponível.");
            }

            Order savedOrder = _ordersData.Add(order);

            _logger.LogInformation("Encomenda {OrderId} criada com sucesso. Total: {Total:F2} €", savedOrder.Id, savedOrder.Total);

            return CreatedAtAction(nameof(GetOrder), new { id = savedOrder.Id }, savedOrder);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateOrder(int id, [FromBody] Order order)
        {
            if (id <= 0)
            {
                return BadRequest("O ID da encomenda deve ser superior a zero.");
            }

            _logger.LogInformation("Recebido pedido para alterar a encomenda {OrderId}.", id);

            Order? existingOrder = _ordersData.GetById(id);
            if (existingOrder == null)
            {
                return NotFound("Encomenda não encontrada.");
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
                _logger.LogError(ex, "Erro gRPC ao recalcular encomenda {OrderId}.", id);

                if (ex.StatusCode == Grpc.Core.StatusCode.Unavailable)
                {
                    return StatusCode(503, "Serviço de cálculo indisponível.");
                }

                return BadRequest($"Erro no cálculo da encomenda: {ex.Status.Detail}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro inesperado ao contactar o serviço gRPC.");

                return StatusCode(503, "Serviço de cálculo indisponível.");
            }

            order.Id = id;
            order.Subtotal = subtotal;
            order.Discount = discount;
            order.Total = total;

            bool updated = _ordersData.Update(order);
            if (!updated)
            {
                return NotFound("Encomenda não encontrada para atualização.");
            }

            Order? updatedOrder = _ordersData.GetById(id);

            _logger.LogInformation("Encomenda {OrderId} alterada com sucesso. Novo Total: {Total:F2} €", id, updatedOrder?.Total);

            return Ok(updatedOrder);
        }

        [HttpDelete("{id:int}")]
        public IActionResult DeleteOrder(int id)
        {
            if (id <= 0)
            {
                return BadRequest("O ID da encomenda deve ser superior a zero.");
            }

            _logger.LogInformation("Recebido pedido para eliminar a encomenda {OrderId}.", id);

            Order? existing = _ordersData.GetById(id);
            if (existing == null)
            {
                return NotFound("Encomenda não encontrada.");
            }

            _ordersData.Delete(id);

            _logger.LogInformation("Encomenda {OrderId} eliminada com sucesso.", id);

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
                return BadRequest("Os dados da encomenda são obrigatórios.");
            }

            if (string.IsNullOrWhiteSpace(order.CustomerName))
            {
                return BadRequest("O nome do cliente é obrigatório.");
            }

            if (order.Items == null || order.Items.Count == 0)
            {
                return BadRequest("A encomenda deve conter pelo menos um produto.");
            }

            List<int> seenProductIds = [];

            foreach (OrderItem item in order.Items)
            {
                if (item.ProductId <= 0)
                {
                    return BadRequest("O ID do produto deve ser superior a zero.");
                }

                if (item.Quantity <= 0)
                {
                    return BadRequest("A quantidade do produto deve ser superior a zero.");
                }

                if (seenProductIds.Contains(item.ProductId))
                {
                    return StatusCode(409, "Não é permitido adicionar o mesmo produto mais de uma vez na mesma encomenda.");
                }
                seenProductIds.Add(item.ProductId);

                Product? product = _productsData.GetById(item.ProductId);
                if (product == null)
                {
                    return BadRequest($"O produto com ID {item.ProductId} não existe no catálogo.");
                }

                item.UnitPrice = product.UnitPrice;
            }

            return null;
        }
    }
}
