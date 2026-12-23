using Microsoft.Extensions.DependencyInjection;
using Notadesigner.Approximato.Messaging.Contracts;
using Notadesigner.Approximato.Messaging.ServiceRegistration;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using System.Collections.Concurrent;

namespace Notadesigner.Approximato.Tests;

public class TransientEventBusConsumerTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task HandlesEventsInPublishedOrderWhenAnEarlierEventIsSlower()
    {
        var handler = new RecordingHandler(value => value == 1 ? Task.Delay(200) : Task.CompletedTask);

        await PublishAsync([handler], 1, 2, 3);

        var handled = await handler.WaitForAsync(3, Timeout);
        Assert.Equal([1, 2, 3], handled);
    }

    [Fact]
    public async Task KeepsHandlingEventsAfterAHandlerThrows()
    {
        var handler = new RecordingHandler(value => value == 1 ? throw new InvalidOperationException("boom") : Task.CompletedTask);

        await PublishAsync([handler], 1, 2);

        var handled = await handler.WaitForAsync(1, Timeout);
        Assert.Equal([2], handled);
    }

    [Fact]
    public async Task LogsHandlerFailures()
    {
        var sink = new CollectingSink();
        var originalLogger = Log.Logger;
        Log.Logger = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();
        try
        {
            var exception = new InvalidOperationException("boom");
            var handler = new RecordingHandler(value => value == 1 ? throw exception : Task.CompletedTask);

            await PublishAsync([handler], 1, 2);
            await handler.WaitForAsync(1, Timeout);

            Assert.Contains(sink.Events, e => e.Level == LogEventLevel.Error && e.Exception == exception);
        }
        finally
        {
            Log.Logger = originalLogger;
        }
    }

    [Fact]
    public async Task ABlockedHandlerDoesNotDelayOtherHandlers()
    {
        var blocked = new RecordingHandler(_ => Task.Delay(System.Threading.Timeout.Infinite));
        var other = new RecordingHandler(_ => Task.CompletedTask);

        await PublishAsync([blocked, other], 1, 2);

        var handled = await other.WaitForAsync(2, Timeout);
        Assert.Equal([1, 2], handled);
    }

    private static async Task PublishAsync(IEventHandler<int>[] handlers, params int[] values)
    {
        var services = new ServiceCollection().CreateEvent<int>();
        foreach (var handler in handlers)
        {
            services.AddSingleton(handler);
        }

        var provider = services.BuildServiceProvider();
        await provider.StartConsumers();
        foreach (var value in values)
        {
            await provider.GetRequiredService<IProducer<int>>().PublishAsync(new Event<int>(value));
        }
    }

    private sealed class RecordingHandler(Func<int, Task> work) : IEventHandler<int>
    {
        private readonly ConcurrentQueue<int> _completed = new();

        private readonly SemaphoreSlim _signal = new(0);

        public event EventHandler<int>? EventReceived { add { } remove { } }

        public async ValueTask HandleAsync(int value, CancellationToken cancellationToken = default)
        {
            await work(value);
            _completed.Enqueue(value);
            _signal.Release();
        }

        public async Task<int[]> WaitForAsync(int count, TimeSpan timeout)
        {
            for (var i = 0; i < count; i++)
            {
                Assert.True(await _signal.WaitAsync(timeout), $"Only {_completed.Count} of {count} events were handled");
            }

            return [.. _completed];
        }
    }

    private sealed class CollectingSink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Events { get; } = new();

        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
    }
}
