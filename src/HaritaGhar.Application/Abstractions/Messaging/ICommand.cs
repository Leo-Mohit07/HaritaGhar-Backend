using HaritaGhar.Domain.Common;
using MediatR;

namespace HaritaGhar.Application.Abstractions.Messaging;

// Commands change state and report only success or failure (or the id of what they created).
// Splitting commands from queries at the type level lets pipeline behaviours treat them differently,
// for example caching only queries, and makes a handler's intent obvious from its signature.
public interface ICommand : IRequest<Result>, IBaseCommand;

public interface ICommand<TResponse> : IRequest<Result<TResponse>>, IBaseCommand;

// Lets behaviours constrain themselves to commands of any shape.
public interface IBaseCommand;

public interface ICommandHandler<in TCommand> : IRequestHandler<TCommand, Result>
    where TCommand : ICommand;

public interface ICommandHandler<in TCommand, TResponse> : IRequestHandler<TCommand, Result<TResponse>>
    where TCommand : ICommand<TResponse>;
