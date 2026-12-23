using Notadesigner.Approximato.Windows;

namespace Notadesigner.Approximato.Tests;

public class SoundQueueTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task PlaysOneSoundAtATimeInOrder()
    {
        using var queue = new SoundQueue();
        var log = new List<string>();
        var done = new TaskCompletionSource();

        queue.Enqueue(() =>
        {
            log.Add("first starts");
            Thread.Sleep(100);
            log.Add("first ends");
        });
        queue.Enqueue(() => log.Add("second"));
        queue.Enqueue(done.SetResult);
        await done.Task.WaitAsync(Timeout);

        Assert.Equal(new[] { "first starts", "first ends", "second" }, log);
    }

    [Fact]
    public async Task KeepsPlayingAfterASoundFails()
    {
        using var queue = new SoundQueue();
        var done = new TaskCompletionSource();

        queue.Enqueue(() => throw new InvalidOperationException("No audio device"));
        queue.Enqueue(done.SetResult);

        await done.Task.WaitAsync(Timeout);
    }
}
