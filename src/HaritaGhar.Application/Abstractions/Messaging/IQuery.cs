using HaritaGhar.Domain.Common;
using MediatR;

namespace HaritaGhar.Application.Abstractions.Messaging;

// Queries must never change state. Keeping them on their own interface makes a write inside a query
// handler stand out in review.
public interface IQuery<TResponse> : IRequest<Result<TResponse>>;

public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, Result<TResponse>>
    where TQuery : IQuery<TResponse>;
