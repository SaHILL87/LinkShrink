namespace LinkShrink.Infrastructure.IdGeneration;

public interface IWorkerIdLease
{
    long WorkerId { get; }

    bool IsActive { get; }
}
