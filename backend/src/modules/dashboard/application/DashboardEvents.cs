using MyBackend.Shared.Events;

namespace MyBackend.Modules.Dashboard.Application;

public sealed record DashboardViewedEvent(string UserId) : IntegrationEvent("dashboard.viewed");
