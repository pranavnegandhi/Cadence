using Notadesigner.Approximato.Core;
using System.Diagnostics;

namespace Notadesigner.Approximato.Tests;

public class FocusSoundTests
{
    private static readonly TimeSpan SoundDuration = TimeSpan.FromSeconds(2);

    [Fact]
    public async Task DoNotDelayTheNextStateWhenAFocusPeriodEnds()
    {
        using var gui = new GuiFixture(lenientMode: false, SoundDuration);
        await gui.SendAsync(TimerState.Focused);

        var elapsed = await MeasureAsync(() => gui.SendAsync(TimerState.Finished, TimerState.Relaxed));

        Assert.Equal(TimerState.Relaxed, gui.Context.TimerState);
        Assert.True(elapsed < SoundDuration / 2, $"The next state took {elapsed.TotalSeconds:0.0} s to appear");
    }

    [Fact]
    public async Task DoNotDelayAnInterruptionWhenAFocusPeriodStarts()
    {
        using var gui = new GuiFixture(lenientMode: false, SoundDuration);

        var elapsed = await MeasureAsync(() => gui.SendAsync(TimerState.Focused, TimerState.Interrupted));

        Assert.Equal(TimerState.Interrupted, gui.Context.TimerState);
        Assert.True(elapsed < SoundDuration / 2, $"The interruption took {elapsed.TotalSeconds:0.0} s to appear");
    }

    private static async Task<TimeSpan> MeasureAsync(Func<Task> action)
    {
        var stopwatch = Stopwatch.StartNew();
        await action();

        return stopwatch.Elapsed;
    }
}
