using HaritaGhar.Domain.Customers;
using Microsoft.EntityFrameworkCore;

namespace HaritaGhar.Infrastructure.Persistence.Repositories;

internal sealed class CustomerRepository(ApplicationDbContext dbContext) : ICustomerRepository
{
    public Task<Customer?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        dbContext.Set<Customer>().Include(customer => customer.Addresses).FirstOrDefaultAsync(customer => customer.UserId == userId, cancellationToken);

    public Task<bool> ExistsForUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        dbContext.Set<Customer>().AnyAsync(customer => customer.UserId == userId, cancellationToken);

    public void Add(Customer customer) => dbContext.Set<Customer>().Add(customer);
}
