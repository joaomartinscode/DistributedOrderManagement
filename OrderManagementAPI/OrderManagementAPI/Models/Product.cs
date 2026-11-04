namespace OrderManagementAPI.Models
{
    public class Product
    {
        public int Id { get; set; }
        public string Designation { get; set; } = "";
        public decimal UnitPrice { get; set; }
    }
}