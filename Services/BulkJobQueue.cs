using System.Threading.Channels;

namespace PricingSystem.Services;

public interface IBulkJobQueue
{
    ValueTask EnqueueAsync(Guid jobId);
    ValueTask<Guid> DequeueAsync(CancellationToken cancellationToken);
}

public class BulkJobQueue : IBulkJobQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>();

    public ValueTask EnqueueAsync(Guid jobId) => _channel.Writer.WriteAsync(jobId);

    public ValueTask<Guid> DequeueAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAsync(cancellationToken);
}
