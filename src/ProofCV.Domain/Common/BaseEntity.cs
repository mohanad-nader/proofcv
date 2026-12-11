namespace ProofCV.Domain.Common;

// ======[ Base types ]=========
public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public DateTime CreatedAt { get; set; }
}

public interface IHasUpdatedAt { DateTime UpdatedAt { get; set; } }
