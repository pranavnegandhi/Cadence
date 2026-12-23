using Notadesigner.Approximato.Core;

namespace Notadesigner.Approximato.Tests;

public class LongBreakTests
{
    [Fact]
    public async Task IsDisplayedAsStopped()
    {
        using var gui = new GuiFixture(lenientMode: false);

        await gui.SendAsync(TimerState.Focused, TimerState.Finished, TimerState.Stopped);

        Assert.Equal(TimerState.Stopped, gui.Context.TimerState);
    }
}
