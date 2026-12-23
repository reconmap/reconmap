using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using Google.Protobuf;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Common.Messaging;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Reconmap.Api.Infrastructure.Runners;
using Reconmap.Api.Infrastructure.Runners.Protocol;
using Job = Reconmap.Api.Domain.Entities.Job;
using Reply = Reconmap.Api.Infrastructure.Runners.Protocol.ServerMessage.PayloadOneofCase;

namespace tests.Infrastructure.Runners;

public sealed class RunnerChannelTests : IAsyncLifetime
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly LocalSignal _signal = new();
    private readonly FakeLifetime _lifetime = new();
    private readonly CancellationTokenSource _timeout = new(Patience);
    private ServiceProvider _services = null!;
    private WebSocket _runner = null!;
    private WebSocket _api = null!;

    public async Task InitializeAsync()
    {
        var database = Guid.NewGuid().ToString();
        _services = new ServiceCollection()
            .AddSingleton<IJobQueuedSignal>(_signal)
            .AddSingleton<IMessageQueue>(new RecordingQueue())
            .AddScoped<JobQueuedInterceptor>()
            .AddDbContext<AppDbContext>((provider, options) => options.UseInMemoryDatabase(database)
                .AddInterceptors(provider.GetRequiredService<JobQueuedInterceptor>()))
            .AddScoped<JobService>()
            .AddScoped<RunnerMessageHandler>()
            .BuildServiceProvider();
        await SaveAsync(db => db.Runners.Add(new Runner { Id = 1, Name = "A" }));

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var client = new TcpClient();
        var accepted = listener.AcceptTcpClientAsync();
        await client.ConnectAsync((IPEndPoint)listener.LocalEndpoint);
        _runner = WebSocket.CreateFromStream(client.GetStream(), new WebSocketCreationOptions());
        _api = WebSocket.CreateFromStream((await accepted).GetStream(), new WebSocketCreationOptions { IsServer = true });
    }

    public async Task DisposeAsync()
    {
        _runner.Dispose();
        _api.Dispose();
        _timeout.Dispose();
        await _services.DisposeAsync();
    }

    private Task Serve(TimeSpan? tokenLifetime = null) =>
        new RunnerChannel(_services.GetRequiredService<IServiceScopeFactory>(), _signal, _lifetime,
                NullLogger<RunnerChannel>.Instance)
            .RunAsync(_api, 1, DateTimeOffset.UtcNow + (tokenLifetime ?? TimeSpan.FromHours(1))).WaitAsync(Patience);

    private async Task SaveAsync(Action<AppDbContext> change)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        change(db);
        await db.SaveChangesAsync();
    }

    private Task SendAsync(RunnerMessage message) =>
        _runner.SendAsync(message.ToByteArray(), WebSocketMessageType.Binary, true, _timeout.Token);

    private async Task<ServerMessage> ReceiveAsync()
    {
        var buffer = new byte[4096];
        var result = await _runner.ReceiveAsync(buffer, _timeout.Token);
        Assert.Equal((WebSocketMessageType.Binary, true), (result.MessageType, result.EndOfMessage));
        return ServerMessage.Parser.ParseFrom(buffer, 0, result.Count);
    }

    private async Task ExpectCloseAsync(WebSocketCloseStatus status, Task served)
    {
        var result = await _runner.ReceiveAsync(new byte[4096], _timeout.Token);
        Assert.Equal((WebSocketMessageType.Close, status), (result.MessageType, result.CloseStatus));
        if (_runner.State == WebSocketState.CloseReceived)
            await _runner.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, _timeout.Token);
        await served;
    }

    [Fact]
    public async Task AQueuedJobIsAnnouncedAndCanBeClaimed()
    {
        var served = Serve();
        await SendAsync(new RunnerMessage { RequestId = 1, ClaimJob = new ClaimJob() });
        var empty = await ReceiveAsync();
        Assert.Equal((1ul, Reply.NoJob), (empty.RequestId, empty.PayloadCase));

        await SaveAsync(db => db.Jobs.Add(new Job { Id = 10, CommandLine = "echo hi" }));
        var announcement = await ReceiveAsync();
        Assert.Equal((0ul, Reply.JobAvailable), (announcement.RequestId, announcement.PayloadCase));

        await SendAsync(new RunnerMessage { RequestId = 2, ClaimJob = new ClaimJob() });
        var claimed = await ReceiveAsync();
        Assert.Equal((2ul, 10), (claimed.RequestId, claimed.Job.Id));

        await _runner.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, _timeout.Token);
        await ExpectCloseAsync(WebSocketCloseStatus.NormalClosure, served);
        Assert.Equal(0, _signal.Handlers);
    }

    [Fact]
    public async Task TheConnectionEndsWithTheAccessToken() =>
        await ExpectCloseAsync(WebSocketCloseStatus.EndpointUnavailable, Serve(TimeSpan.FromMilliseconds(100)));

    [Fact]
    public async Task TheConnectionEndsWhenTheApiStops()
    {
        var served = Serve();
        _lifetime.StopApplication();
        await ExpectCloseAsync(WebSocketCloseStatus.EndpointUnavailable, served);
    }

    [Fact]
    public async Task ADeletedRunnerIsDisconnected()
    {
        var served = Serve();
        await SaveAsync(db => db.Runners.Remove(db.Runners.Single()));
        await SendAsync(new RunnerMessage { RequestId = 1, Ping = new Ping() });
        await ExpectCloseAsync(WebSocketCloseStatus.PolicyViolation, served);
    }

    [Theory]
    [InlineData(WebSocketMessageType.Text, 4, WebSocketCloseStatus.InvalidMessageType)]
    [InlineData(WebSocketMessageType.Binary, 4, WebSocketCloseStatus.InvalidPayloadData)]
    [InlineData(WebSocketMessageType.Binary, 1024 * 1024 + 1, WebSocketCloseStatus.MessageTooBig)]
    public async Task InvalidMessagesCloseTheConnection(WebSocketMessageType type, int size, WebSocketCloseStatus expected)
    {
        var served = Serve();
        await _runner.SendAsync(Enumerable.Repeat((byte)0x7f, size).ToArray(), type, true, _timeout.Token);
        await ExpectCloseAsync(expected, served);
    }

    [Fact]
    public async Task OnlyNewQueuedJobsAreSignalled()
    {
        await SaveAsync(db => db.Jobs.Add(new Job { Id = 1, Status = JobStatus.Cancelled }));
        await SaveAsync(db => db.Jobs.Add(new Job { Id = 2 }));
        await SaveAsync(db => db.Jobs.Single(j => j.Id == 2).CommandLine = "changed");

        Assert.Equal(1, _signal.Published);
    }

    private sealed class LocalSignal : IJobQueuedSignal
    {
        private Action? _handlers;

        public int Published { get; private set; }
        public int Handlers => _handlers?.GetInvocationList().Length ?? 0;

        public Task PublishAsync()
        {
            Published++;
            _handlers?.Invoke();
            return Task.CompletedTask;
        }

        public Task<IAsyncDisposable> SubscribeAsync(Action handler)
        {
            _handlers += handler;
            return Task.FromResult<IAsyncDisposable>(new Subscription(() => _handlers -= handler));
        }

        private sealed class Subscription(Action remove) : IAsyncDisposable
        {
            public ValueTask DisposeAsync()
            {
                remove();
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class FakeLifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _stopping = new();

        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopping => _stopping.Token;
        public CancellationToken ApplicationStopped => CancellationToken.None;
        public void StopApplication() => _stopping.Cancel();
    }
}
