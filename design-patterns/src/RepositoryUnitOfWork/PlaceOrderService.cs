namespace DesignPatterns.RepositoryUnitOfWork;

/// <summary>
/// Application service: uses repositories to load and stage changes, then commits
/// everything with ONE call to the Unit of Work. Either the order is saved AND the
/// stock is reserved, or nothing changes.
/// </summary>
public class PlaceOrderService(
    IProductRepository products,
    IOrderRepository orders,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Order> PlaceOrderAsync(
        string customerEmail, IReadOnlyList<OrderItemRequest> items, CancellationToken ct = default)
    {
        if (items.Count == 0)
            throw new ArgumentException("An order needs at least one item.", nameof(items));

        var skus =items.Select(i => i.Sku).Distinct().ToList();
        var productsBySku = (await products.GetBySkusAsync(skus, ct)).ToDictionary(p => p.Sku);

        var order = new Order { CustomerEmail = customerEmail, CreatedAt = timeProvider.GetUtcNow() };

        foreach (var item in items)
        {
            if (!productsBySku.TryGetValue(item.Sku, out var product))
                throw new UnknownProductException(item.Sku);

            product.ReserveStock(item.Quantity); // tracked change, not saved yet
            order.Lines.Add(new OrderLine { Sku = product.Sku, Quantity = item.Quantity, UnitPrice = product.Price });
        }

        orders.Add(order);                        // staged, not saved yet
        await unitOfWork.SaveChangesAsync(ct);   // one transaction: stock + order + lines

        return order;
    }
}
