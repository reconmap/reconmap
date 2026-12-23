using System.Net.WebSockets;
using System.Threading.Channels;
using Google.Protobuf;
using Reconmap.Api.Infrastructure.Runners.Protocol;

namespace Reconmap.Api.Infrastructure.Runners;

/// <summary>
/// Serves the WebSocket connection of one runner. The messages are defined in
/// <c>src/proto/reconmap/runner/v1/channel.proto</c>.
/// </summary>
public sealed class RunnerChannel(IServiceScopeFactory scopeFactory, IJobQueuedSignal jobQueuedSignal,
    IHostApplicationLifetime lifetime, ILogger<RunnerChannel> logger)
{
    private const int MaxMessageBytes = 1024 * 1024;

    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Answers the runner until it disconnects, its access token expires or the API stops. After either of the
    /// last two no further request is carried out, so a runner can safely repeat what was not answered.
    /// </summary>
    public async Task RunAsync(WebSocket socket, int runnerId, DateTimeOffset expiresAt)
    {
        // Everything is sent from this loop, because a WebSocket only allows one send at a time.
        var signals = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
        await using var subscription = await jobQueuedSignal.SubscribeAsync(() => signals.Writer.TryWrite(true));

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(lifetime.ApplicationStopping);
        var remaining = expiresAt - DateTimeOffset.UtcNow;
        stop.CancelAfter(TimeSpan.FromMilliseconds(Math.Clamp(remaining.TotalMilliseconds, 0, int.MaxValue)));
        var stopped = Task.Delay(Timeout.Infinite, stop.Token);

        logger.LogInformation("Runner {RunnerId} connected", runnerId);
        try
        {
            var received = ReceiveAsync(socket);
            var signalled = signals.Reader.WaitToReadAsync().AsTask();
            while (true)
            {
                await Task.WhenAny(received, signalled, stopped);

                if (stopped.IsCompleted)
                {
                    var reason = lifetime.ApplicationStopping.IsCancellationRequested ? "API stopping" : "access token expired";
                    await CloseAsync(socket, WebSocketCloseStatus.EndpointUnavailable, reason, received);
                    return;
                }

                if (signalled.IsCompleted)
                {
                    signals.Reader.TryRead(out _);
                    signalled = signals.Reader.WaitToReadAsync().AsTask();
                    await SendAsync(socket, new ServerMessage { JobAvailable = new JobAvailable() });
                }

                if (received.IsCompleted)
                {
                    var request = await received;
                    if (request == null)
                    {
                        await CloseAsync(socket, WebSocketCloseStatus.NormalClosure, null, received);
                        return;
                    }

                    var reply = await HandleAsync(runnerId, request);
                    received = ReceiveAsync(socket);
                    if (reply == null)
                    {
                        await CloseAsync(socket, WebSocketCloseStatus.PolicyViolation, "runner deleted", received);
                        return;
                    }

                    await SendAsync(socket, reply);
                }
            }
        }
        catch (InvalidMessageException exception)
        {
            logger.LogWarning("Disconnecting runner {RunnerId}: {Reason}", runnerId, exception.Message);
            await CloseAsync(socket, exception.Status, exception.Message, null);
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
        {
            logger.LogInformation("The connection of runner {RunnerId} was lost: {Reason}", runnerId, exception.Message);
        }
        finally
        {
            logger.LogInformation("Runner {RunnerId} disconnected", runnerId);
        }
    }

    private async Task<ServerMessage?> HandleAsync(int runnerId, RunnerMessage request)
    {
        try
        {
            // The connection can last for long, but a database context should not.
            await using var scope = scopeFactory.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<RunnerMessageHandler>().HandleAsync(runnerId, request);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unable to handle a {MessageType} message of runner {RunnerId}", request.PayloadCase, runnerId);
            var reply = RunnerMessageHandler.Failure("Internal error. See the API log.");
            reply.RequestId = request.RequestId;
            return reply;
        }
    }

    /// <summary>Reads one message, or returns null when the runner closes the connection.</summary>
    private static async Task<RunnerMessage?> ReceiveAsync(WebSocket socket)
    {
        var buffer = new byte[4 * 1024];
        using var message = new MemoryStream();
        ValueWebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(buffer.AsMemory(), CancellationToken.None);
            if (result.MessageType == WebSocketMessageType.Close) return null;
            if (result.MessageType != WebSocketMessageType.Binary)
                throw new InvalidMessageException(WebSocketCloseStatus.InvalidMessageType, "expected a binary message");
            if (message.Length + result.Count > MaxMessageBytes)
                throw new InvalidMessageException(WebSocketCloseStatus.MessageTooBig, "message too big");
            message.Write(buffer, 0, result.Count);
        } while (!result.EndOfMessage);

        try
        {
            return RunnerMessage.Parser.ParseFrom(message.GetBuffer(), 0, (int)message.Length);
        }
        catch (InvalidProtocolBufferException)
        {
            throw new InvalidMessageException(WebSocketCloseStatus.InvalidPayloadData, "malformed message");
        }
    }

    private static async Task SendAsync(WebSocket socket, ServerMessage message)
    {
        using var timeout = new CancellationTokenSource(SendTimeout);
        await socket.SendAsync(message.ToByteArray(), WebSocketMessageType.Binary, true, timeout.Token);
    }

    /// <summary>Closes the connection, discarding what the runner sends until it closes its side.</summary>
    private static async Task CloseAsync(WebSocket socket, WebSocketCloseStatus status, string? reason, Task<RunnerMessage?>? received)
    {
        try
        {
            using var timeout = new CancellationTokenSource(CloseTimeout);
            await socket.CloseOutputAsync(status, reason, timeout.Token);
            received ??= ReceiveAsync(socket);
            while (await received.WaitAsync(timeout.Token) != null) received = ReceiveAsync(socket);
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException or InvalidMessageException)
        {
            socket.Abort();
        }
    }

    private sealed class InvalidMessageException(WebSocketCloseStatus status, string message) : Exception(message)
    {
        public WebSocketCloseStatus Status { get; } = status;
    }
}
