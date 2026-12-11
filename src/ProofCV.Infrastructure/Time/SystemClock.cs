namespace ProofCV.Infrastructure.Time;

// ======[ SystemClock ]=========
public sealed class SystemClock : IClock { public DateTime UtcNow => DateTime.UtcNow; }
