using Reconmap.Api.Common.Messaging;

/// <summary>An <see cref="IMessageQueue"/> that only records what is published.</summary>
public sealed class RecordingQueue : IMessageQueue
{
    public List<(string Queue, object? Message)> Published { get; } = [];

    public Task PublishAsync<T>(string queueName, T message)
    {
        Published.Add((queueName, message));
        return Task.CompletedTask;
    }

    public Task SubscribeAsync<T>(string queueName, Func<T, Task> handler, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
