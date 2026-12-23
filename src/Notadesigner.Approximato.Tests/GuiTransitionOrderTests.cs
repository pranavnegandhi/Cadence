using Microsoft.Extensions.DependencyInjection;
using Notadesigner.Approximato.Core;
using Notadesigner.Approximato.Messaging.Contracts;
using Notadesigner.Approximato.Messaging.ServiceRegistration;
using Notadesigner.Approximato.Windows;
using System.Collections.Concurrent;

namespace Notadesigner.Approximato.Tests;

public class GuiTransitionOrderTests
{
    /// The original fault was intermittent, so the cycle is repeated many times
    private const int CycleCount = 300;

    [Fact]
    public async Task GuiFollowsTransitionsPublishedWithoutAPause()
    {
        TimerState[] cycle = [TimerState.Finished, TimerState.Relaxed, TimerState.Refreshed, TimerState.Focused];
        TimerState[] published = [TimerState.Focused, .. Enumerable.Repeat(cycle, CycleCount).SelectMany(states => states)];

        await using var provider = new ServiceCollection()
            .CreateEvent<TransitionEvent>()
            .AddEventHandler<TransitionEvent, GuiTransitionEventHandler>("guiTransition")
            .BuildServiceProvider();
        var shown = new ConcurrentQueue<TimerState>();
        var allShown = new TaskCompletionSource();
        var handler = (GuiTransitionEventHandler)provider.GetRequiredKeyedService<IEventHandler<TransitionEvent>>("guiTransition");
        handler.FocusedEntry += (_, _) => Show(TimerState.Focused);
        handler.Finished += (_, _) => Show(TimerState.Finished);
        handler.Relaxed += (_, _) => Show(TimerState.Relaxed);
        handler.Refreshed += (_, _) => Show(TimerState.Refreshed);

        await provider.StartConsumers();
        var producer = provider.GetRequiredService<IProducer<TransitionEvent>>();
        foreach (var state in published)
        {
            await producer.PublishAsync(new Event<TransitionEvent>(new TransitionEvent(state, 1)));
        }

        /// Dropped transitions are never shown, so a timeout is reported by the assertion below
        await Task.WhenAny(allShown.Task, Task.Delay(TimeSpan.FromSeconds(5)));

        Assert.Equal(published, shown.ToArray());

        void Show(TimerState state)
        {
            shown.Enqueue(state);
            if (shown.Count == published.Length)
            {
                allShown.TrySetResult();
            }
        }
    }
}
