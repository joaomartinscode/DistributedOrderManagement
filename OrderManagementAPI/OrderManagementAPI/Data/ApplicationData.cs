using OrderManagementAPI.Models;

namespace OrderManagementAPI.Data
{
    public class ApplicationData
    {
        public List<Product> Products { get; } = new();

        public List<Order> Orders { get; } = new();

        public Mutex Mutex { get; } = new();
    }
}