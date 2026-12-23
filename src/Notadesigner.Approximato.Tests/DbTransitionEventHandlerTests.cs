using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Notadesigner.Approximato.Core;
using Notadesigner.Approximato.Data;
using Notadesigner.Approximato.Data.Models;
using Notadesigner.Approximato.Messaging.Contracts;
using Notadesigner.Approximato.Messaging.ServiceRegistration;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Notadesigner.Approximato.Tests;

public sealed class DbTransitionEventHandlerTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db");

    private readonly ServiceProvider _provider;

    private readonly UnreliableScopeFactory _scopeFactory;

    private readonly CollectingSink _sink = new();

    private readonly ILogger _originalLogger = Log.Logger;

    private readonly DbTransitionEventHandler _handler;

    public DbTransitionEventHandlerTests()
    {
        Log.Logger = new LoggerConfiguration().WriteTo.Sink(_sink).CreateLogger();
        _provider = new ServiceCollection()
            .AddDbContext<ApproximatoDbContext>(options => options.UseSqlite($"Data Source={_path};Pooling=False"))
            .BuildServiceProvider();
        using var scope = _provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<ApproximatoDbContext>().Database.EnsureCreated();

        _scopeFactory = new UnreliableScopeFactory(_provider.GetRequiredService<IServiceScopeFactory>());
        _handler = new DbTransitionEventHandler(new TransitionStorageService(_scopeFactory));
    }

    [Fact]
    public async Task RecordsLaterTransitionsAfterAFailedSave()
    {
        await SendAsync(TimerState.Focused);
        await SendWithFailedSaveAsync(TimerState.Finished);
        await SendAsync(TimerState.Relaxed, TimerState.Refreshed);

        Assert.Equal(["Relaxed"], GetRecordedStates());
    }

    [Fact]
    public async Task LogsAFailedSave()
    {
        await SendWithFailedSaveAsync(TimerState.Focused);

        Assert.Contains(_sink.Events, e => e.Level == LogEventLevel.Error && e.Exception is IOException);
    }

    [Fact]
    public async Task DoesNotAddTransitionsToThePreviousPomodoroWhenANewOneCannotBeSaved()
    {
        await SendAsync(TimerState.Focused, TimerState.Abandoned, TimerState.Begin);
        await SendWithFailedSaveAsync(TimerState.Focused);
        await SendAsync(TimerState.Abandoned);

        Assert.Equal(["Focused"], GetRecordedStates());
    }

    [Fact]
    public async Task RecordsTransitionsPublishedWithoutAPauseInOrder()
    {
        const int cycleCount = 50;
        TimerState[] cycle = [TimerState.Finished, TimerState.Relaxed, TimerState.Refreshed, TimerState.Focused];
        TimerState[] published = [TimerState.Focused, .. Enumerable.Repeat(cycle, cycleCount).SelectMany(states => states)];
        string[] expected = [.. Enumerable.Repeat(new[] { "Focused", "Relaxed" }, cycleCount).SelectMany(states => states)];

        await using var bus = new ServiceCollection()
            .CreateEvent<TransitionEvent>()
            .AddSingleton<IEventHandler<TransitionEvent>>(_handler)
            .BuildServiceProvider();
        await bus.StartConsumers();
        var producer = bus.GetRequiredService<IProducer<TransitionEvent>>();
        foreach (var state in published)
        {
            await producer.PublishAsync(new Event<TransitionEvent>(new TransitionEvent(state, 1)));
        }

        /// Dropped transitions are never recorded, so a timeout is reported by the assertion below
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (GetRecordedStates().Length < expected.Length && DateTime.UtcNow < deadline)
        {
            await Task.Delay(50);
        }

        Assert.Equal(expected, GetRecordedStates());
    }

    public void Dispose()
    {
        Log.Logger = _originalLogger;
        _provider.Dispose();
        File.Delete(_path);
    }

    private async Task SendAsync(params TimerState[] states)
    {
        foreach (var state in states)
        {
            await _handler.HandleAsync(new TransitionEvent(state, 1)).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    private async Task SendWithFailedSaveAsync(TimerState state)
    {
        _scopeFactory.FailNext = true;
        try
        {
            await SendAsync(state);
        }
        catch (IOException)
        {
            /// The event bus does not pass failures on to later events either
        }

        Assert.False(_scopeFactory.FailNext, "The event was expected to be saved");
    }

    /// <summary>
    /// Returns every recorded transition except the one that is created along with each pomodoro.
    /// </summary>
    private string[] GetRecordedStates()
    {
        using var scope = _provider.CreateScope();

        return [.. scope.ServiceProvider.GetRequiredService<ApproximatoDbContext>()
            .Set<Transition>()
            .Where(t => t.SequenceNumber > 0)
            .OrderBy(t => t.Id)
            .Select(t => t.State!)];
    }

    private sealed class UnreliableScopeFactory(IServiceScopeFactory inner) : IServiceScopeFactory
    {
        public bool FailNext { get; set; }

        public IServiceScope CreateScope()
        {
            if (FailNext)
            {
                FailNext = false;
                throw new IOException("Simulated storage failure");
            }

            return inner.CreateScope();
        }
    }

    private sealed class CollectingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }
}
