using AiCoach.Application.Persistence;
using Mediator;
using Microsoft.Extensions.Logging;
using SharedInfrastructure.Pipeline;
using SharedKernel.Event;

namespace AiCoach.Infrastructure.Pipeline;

public sealed class AiCoachEventDispatchingBehavior<TMessage, TResponse>(
    IEventDispatcher eventDispatcher,
    IAiCoachDbContext dbContext,
    ILogger<AiCoachEventDispatchingBehavior<TMessage, TResponse>> logger
)
    : EventDispatchingBehavior<TMessage, TResponse, IAiCoachDbContext>(
        eventDispatcher,
        dbContext,
        logger
    )
    where TMessage : notnull, IMessage;
