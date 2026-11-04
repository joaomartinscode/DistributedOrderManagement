using OrderManagementAPI.Models;

namespace OrderManagementAPI.Data
{
    public class ProductsData
    {
        public List<Product> Products { get; } = new();
        public Mutex ProductsMutex { get; } = new Mutex();

        public ProductsData()
        {
            Products.Add(new Product { Id = 1, Designation = "Portátil Gaming", UnitPrice = 850.00m });
            Products.Add(new Product { Id = 2, Designation = "Monitor 4K", UnitPrice = 400.00m });
            Products.Add(new Product { Id = 3, Designation = "Teclado Mecânico", UnitPrice = 120.00m });
            Products.Add(new Product { Id = 4, Designation = "Rato Sem Fios", UnitPrice = 80.00m });
            Products.Add(new Product { Id = 5, Designation = "Headset Gaming", UnitPrice = 150.00m });
        }

        public List<Product> GetAll()
        {
            ProductsMutex.WaitOne();
            try
            {
                return Products.ToList();
            }
            finally
            {
                ProductsMutex.ReleaseMutex();
            }
        }

        public Product? GetById(int id)
        {
            ProductsMutex.WaitOne();
            try
            {
                foreach (Product product in Products)
                {
                    if (product.Id == id)
                    {
                        return product;
                    }
                }
                return null;
            }
            finally
            {
                ProductsMutex.ReleaseMutex();
            }
        }
    }
}
