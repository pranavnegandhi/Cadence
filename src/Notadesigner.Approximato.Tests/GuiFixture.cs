using Notadesigner.Approximato.Core;
using Notadesigner.Approximato.Messaging.Contracts;
using Notadesigner.Approximato.Windows;
using Notadesigner.Approximato.Windows.Properties;
using System.Media;
using System.Reflection;

/// GUI tests share the process-wide user settings, so tests must not run in parallel
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Notadesigner.Approximato.Tests;

/// <summary>
/// Hosts a real <see cref="GuiRunnerContext"/> with silent sounds and a hidden tray icon,
/// and drives it with transition events the way the event bus does.
/// </summary>
internal sealed class GuiFixture : IDisposable
{
    private readonly bool _originalLenientMode = GuiRunnerSettings.Default.LenientMode;

    private readonly IEventHandler<TransitionEvent> _handler = new GuiTransitionEventHandler();

    public GuiFixture(bool lenientMode, TimeSpan soundDuration = default)
    {
        /// There is no message loop to run continuations posted to a WinForms context
        WindowsFormsSynchronizationContext.AutoInstall = false;
        GuiRunnerSettings.Default.LenientMode = lenientMode;

        Context = new GuiRunnerContext(new NullProducer(), _handler, new NullTimerHandler(), new MainForm(), new SettingsForm());

        GetField<NotifyIcon>("_notifyIcon").Visible = false;
        foreach (var name in new[] { "_tickPlayer", "_enterSound", "_exitSound" })
        {
            Field(name).SetValue(Context, new SoundPlayer(CreateSilence(soundDuration)));
        }
    }

    public GuiRunnerContext Context { get; }

    public bool IsMenuEnabled(string fieldName) => GetField<ToolStripMenuItem>(fieldName).Enabled;

    public async Task SendAsync(params TimerState[] states)
    {
        foreach (var state in states)
        {
            await _handler.HandleAsync(new TransitionEvent(state, 1));
        }
    }

    public void Dispose()
    {
        GuiRunnerSettings.Default.LenientMode = _originalLenientMode;
        Context.Dispose();
    }

    private static FieldInfo Field(string name) =>
        typeof(GuiRunnerContext).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(nameof(GuiRunnerContext), name);

    private T GetField<T>(string name) => (T)Field(name).GetValue(Context)!;

    /// <summary>
    /// Creates an 8 kHz, 8-bit mono WAV file containing only silence.
    /// </summary>
    private static MemoryStream CreateSilence(TimeSpan duration)
    {
        const int sampleRate = 8000;
        var sampleCount = Math.Max(80, (int)(duration.TotalSeconds * sampleRate));
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            writer.Write("RIFF"u8);
            writer.Write(36 + sampleCount);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(sampleRate);
            writer.Write(sampleRate);
            writer.Write((short)1);
            writer.Write((short)8);
            writer.Write("data"u8);
            writer.Write(sampleCount);
            writer.Write(Enumerable.Repeat((byte)128, sampleCount).ToArray());
        }

        stream.Position = 0;
        return stream;
    }

    private sealed class NullProducer : IProducer<UIEvent>
    {
        public ValueTask PublishAsync(Event<UIEvent> @event, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class NullTimerHandler : IEventHandler<TimerEvent>
    {
        public event EventHandler<TimerEvent>? EventReceived { add { } remove { } }

        public ValueTask HandleAsync(TimerEvent @event, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
    }
}
