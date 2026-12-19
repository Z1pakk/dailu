using SharedKernel.Event;
using StrictId;

namespace Dailu.Events.IntegrationEvents;

public record AiCoachTurnCompletedIntegrationEvent(Id ConversationId) : IIntegrationEvent;
