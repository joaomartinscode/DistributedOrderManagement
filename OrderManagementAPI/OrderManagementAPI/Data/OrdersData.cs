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
                foreach (Order order in Orders)
                {
                    if (order.Id == id)
                    {
                        return order;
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
                order.CreatedAt = DateTime.Now;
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
                foreach (Order existingOrder in Orders)
                {
                    if (existingOrder.Id == updatedOrder.Id)
                    {
                        existingOrder.CustomerName = updatedOrder.CustomerName;
                        existingOrder.Items = updatedOrder.Items;
                        existingOrder.Subtotal = updatedOrder.Subtotal;
                        existingOrder.Discount = updatedOrder.Discount;
                        existingOrder.Total = updatedOrder.Total;
                        existingOrder.UpdatedAt = DateTime.Now;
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
                foreach (Order existingOrder in Orders)
                {
                    if (existingOrder.Id == id)
                    {
                        return Orders.Remove(existingOrder);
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
