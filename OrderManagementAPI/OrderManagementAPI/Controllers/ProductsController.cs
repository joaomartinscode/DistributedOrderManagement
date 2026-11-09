using Microsoft.AspNetCore.Mvc;
using OrderManagementAPI.Data;
using OrderManagementAPI.Models;

namespace OrderManagementAPI.Controllers
{
    [ApiController]
    [Route("api/products")]
    public class ProductsController : ControllerBase
    {
        private readonly ProductsData _productsData;
        private readonly ILogger<ProductsController> _logger;

        public ProductsController(ProductsData productsData, ILogger<ProductsController> logger)
        {
            _productsData = productsData;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult GetProducts()
        {
            _logger.LogInformation("Recebido pedido para listar todos os produtos.");

            return Ok(_productsData.GetAll());
        }

        [HttpGet("{id:int}")]
        public IActionResult GetProduct(int id)
        {
            if (id <= 0)
            {
                return BadRequest("O ID do produto deve ser superior a zero.");
            }

            _logger.LogInformation("Recebido pedido para consultar o produto {ProductId}", id);

            Product? product = _productsData.GetById(id);

            if (product == null)
            {
                return NotFound("Produto não encontrado.");
            }

            return Ok(product);
        }
    }
}
