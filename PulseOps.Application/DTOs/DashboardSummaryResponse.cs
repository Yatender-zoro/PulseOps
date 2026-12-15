namespace PulseOps.Application.DTOs;

public sealed record DashboardSummaryResponse(
    long TotalEvents,
    long ProcessedEvents,
    long PendingEvents,
    long FailedEvents,
    double SuccessRatePercent,
    IReadOnlyList<EventResponse> RecentEvents);
