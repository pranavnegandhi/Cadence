using Serilog;
using System.Threading.Channels;

namespace Notadesigner.Approximato.Windows;

/// <summary>
/// Plays sounds one after the other in the background, so that they do not delay the caller.
/// </summary>
internal sealed class SoundQueue : IDisposable
{
    private readonly Channel<Action> _sounds = Channel.CreateUnbounded<Action>(new UnboundedChannelOptions { SingleReader = true });

    private readonly ILogger _logger = Log.ForContext<SoundQueue>();

    public SoundQueue()
    {
        _ = Task.Run(PlayAllAsync);
    }

    public void Enqueue(Action play) => _sounds.Writer.TryWrite(play);

    public void Dispose() => _sounds.Writer.TryComplete();

    private async Task PlayAllAsync()
    {
        await foreach (var play in _sounds.Reader.ReadAllAsync())
        {
            try
            {
                play();
            }
            catch (Exception exception)
            {
                _logger.Error(exception, "{Module} | Failed to play a sound", nameof(SoundQueue));
            }
        }
    }
}
