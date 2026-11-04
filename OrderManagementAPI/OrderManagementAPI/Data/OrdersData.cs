using OrderManagementAPI.Models;

namespace OrderManagementAPI.Data
{
    public class OrdersData
    {
        public List<Order> Orders { get; } = new();
        public Mutex OrdersMutex { get; } = new Mutex();
        public int NextOrderId { get; set; } = 1;

        public List<Order> GetAll()
        {
            OrdersMutex.WaitOne();
            try
            {
                return Orders.ToList();
            }
            finally
            {
                OrdersMutex.ReleaseMutex();
            }
        }

        public Order? GetById(int id)
        {
            OrdersMutex.WaitOne();
            try
            {
                foreach (var o in Orders)
                {
                    if (o.Id == id)
                    {
                        return o;
                    }
                }
                return null;
            }
            finally
            {
                OrdersMutex.ReleaseMutex();
            }
        }

        public Order Add(Order order)
        {
            OrdersMutex.WaitOne();
            try
            {
                order.Id = NextOrderId++;
                order.Date = DateTime.Now;
                Orders.Add(order);
                return order;
            }
            finally
            {
                OrdersMutex.ReleaseMutex();
            }
        }

        public bool Update(Order updatedOrder)
        {
            OrdersMutex.WaitOne();
            try
            {
                foreach (var existing in Orders)
                {
                    if (existing.Id == updatedOrder.Id)
                    {
                        existing.CustomerName = updatedOrder.CustomerName;
                        existing.Items = updatedOrder.Items;
                        existing.Subtotal = updatedOrder.Subtotal;
                        existing.Discount = updatedOrder.Discount;
                        existing.Total = updatedOrder.Total;
                        return true;
                    }
                }
                return false;
            }
            finally
            {
                OrdersMutex.ReleaseMutex();
            }
        }

        public bool Delete(int id)
        {
            OrdersMutex.WaitOne();
            try
            {
                foreach (var existing in Orders)
                {
                    if (existing.Id == id)
                    {
                        return Orders.Remove(existing);
                    }
                }
                return false;
            }
            finally
            {
                OrdersMutex.ReleaseMutex();
            }
        }
    }
}
