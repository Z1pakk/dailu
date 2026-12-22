using SharedKernel.Event;
using StrictId;

namespace Dailu.Events.IntegrationEvents;

public record InsightRequestedIntegrationEvent(Id InsightId) : IIntegrationEvent;
