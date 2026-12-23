using Notadesigner.Approximato.Core;

namespace Notadesigner.Approximato.Tests;

public class ContinueMenuTests
{
    [Fact]
    public async Task IsDisabledDuringTheLongBreakInLenientMode()
    {
        using var gui = new GuiFixture(lenientMode: true);

        await gui.SendAsync(TimerState.Focused, TimerState.Finished, TimerState.Stopped);

        Assert.False(gui.IsMenuEnabled("_continueMenu"));
    }

    [Fact]
    public async Task IsEnabledWhenAFocusPeriodFinishesInLenientMode()
    {
        using var gui = new GuiFixture(lenientMode: true);

        await gui.SendAsync(TimerState.Focused, TimerState.Finished);

        Assert.True(gui.IsMenuEnabled("_continueMenu"));
    }
}
