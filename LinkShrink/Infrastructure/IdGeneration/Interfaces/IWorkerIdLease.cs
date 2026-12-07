namespace LinkShrink.Infrastructure.IdGeneration.Interfaces;

public interface IWorkerIdLease
{
    long WorkerId { get; }

    bool IsActive { get; }
}
