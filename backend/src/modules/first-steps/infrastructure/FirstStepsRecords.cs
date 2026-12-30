namespace MyBackend.Modules.FirstSteps.Infrastructure;

public sealed class FirstStepsProgressRecord
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string StepId { get; set; } = string.Empty;
    public DateTime CompletedAtUtc { get; set; }
}
