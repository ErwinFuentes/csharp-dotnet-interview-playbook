using Microsoft.EntityFrameworkCore;

namespace DesignPatterns.RepositoryUnitOfWork.Before;

/// <summary>
/// The code smell: data access is scattered through business logic and committed
/// piece by piece. Each SaveChanges is its own transaction, so if a later item
/// fails, the stock already taken for earlier items stays taken: the database
/// is left inconsistent, with stock reserved for an order that doesn't exist.
/// </summary>
public class PlaceOrderServiceBefore(OrdersDbContext db)
{
    public async Task<Order> PlaceOrderAsync(string customerEmail, IReadOnlyList<OrderItemRequest> items)
    {
        var order = new Order { CustomerEmail = customerEmail, CreatedAt = DateTimeOffset.UtcNow };

        foreach (var item in items)
        {
            var product = await db.Products.SingleOrDefaultAsync(p => p.Sku == item.Sku)
                ?? throw new UnknownProductException(item.Sku);

            product.ReserveStock(item.Quantity);
            await db.SaveChangesAsync(); // commits this item's stock change immediately

            order.Lines.Add(new OrderLine { Sku = product.Sku, Quantity = item.Quantity, UnitPrice = product.Price });
        }

        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order;
    }
}
