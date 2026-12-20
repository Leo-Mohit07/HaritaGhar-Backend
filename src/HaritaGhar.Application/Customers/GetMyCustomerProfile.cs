using HaritaGhar.Application.Abstractions.Authentication;
using HaritaGhar.Application.Abstractions.Messaging;
using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;

namespace HaritaGhar.Application.Customers;

public sealed record GetMyCustomerProfileQuery : IQuery<CustomerProfileResponse>;

internal sealed class GetMyCustomerProfileQueryHandler(ICustomerRepository customerRepository, ICurrentUser currentUser)
    : IQueryHandler<GetMyCustomerProfileQuery, CustomerProfileResponse>
{
    public async Task<Result<CustomerProfileResponse>> Handle(GetMyCustomerProfileQuery query, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByUserIdAsync(currentUser.UserId, cancellationToken);
        return customer is null ? CustomerErrors.NotFound : CustomerProfileResponse.From(customer);
    }
}
