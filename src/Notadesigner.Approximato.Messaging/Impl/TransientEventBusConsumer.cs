using Notadesigner.Approximato.Messaging.Contracts;
using Serilog;
using System.Threading.Channels;

namespace Notadesigner.Approximato.Messaging.Impl
{
    internal sealed class TransientBusEventConsumer<T>(ChannelReader<Event<T>> bus, IEnumerable<IEventHandler<T>>? handlers, IEventContextAccessor<T>? contextAccessor) : IConsumer<T>
    {
        private readonly ChannelReader<Event<T>> _bus = bus;

        private readonly ILogger _logger = Log.ForContext<TransientBusEventConsumer<T>>();

        private readonly IEnumerable<IEventHandler<T>> _handlers = handlers ?? [];

        private CancellationTokenSource? _stoppingCts;

        public ValueTask DisposeAsync()
        {
            _stoppingCts?.Cancel();

            return ValueTask.CompletedTask;
        }

        public ValueTask StartAsync(CancellationToken cancellationToken = default)
        {
            EnsureStoppingTokenCreated();

            if (!_handlers.Any())
            {
                _logger.Debug("No handlers defined for {@EventType}", typeof(T).Name);

                return ValueTask.CompletedTask;
            }

            _ = Task.Factory.StartNew(StartProcessingAsync, TaskCreationOptions.LongRunning).ConfigureAwait(false);

            return ValueTask.CompletedTask;
        }

        public async ValueTask StopAsync(CancellationToken cancellationToken = default)
        {
            await DisposeAsync().ConfigureAwait(false);
        }

        private void EnsureStoppingTokenCreated()
        {
            if (_stoppingCts is not null && !_stoppingCts.IsCancellationRequested)
            {
                _stoppingCts.Cancel();
            }

            _stoppingCts?.Dispose();
            _stoppingCts = new();
        }

        private async Task StartProcessingAsync()
        {
            var cancellationToken = _stoppingCts!.Token;
            var queues = _handlers
                .Select(handler => StartHandler(handler, cancellationToken))
                .ToArray();

            await foreach (var task in _bus.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                _logger.Debug("{Module} | Received {@Event}",
                    nameof(TransientBusEventConsumer<T>),
                    task.Data);

                foreach (var queue in queues)
                {
                    await queue.WriteAsync(task, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        /// <summary>
        /// Gives the handler its own queue, so that it receives events one at a time in the order
        /// they were published, without being delayed by the other handlers.
        /// </summary>
        private ChannelWriter<Event<T>> StartHandler(IEventHandler<T> handler, CancellationToken cancellationToken)
        {
            var queue = Channel.CreateUnbounded<Event<T>>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = true });
            _ = Task.Run(() => ProcessQueueAsync(handler, queue.Reader, cancellationToken), cancellationToken);

            return queue.Writer;
        }

        private async Task ProcessQueueAsync(IEventHandler<T> handler, ChannelReader<Event<T>> queue, CancellationToken cancellationToken)
        {
            await foreach (var task in queue.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                _logger.Debug("{Module} | Dispatching {@Event}",
                    nameof(TransientBusEventConsumer<T>),
                    task.Data);

                contextAccessor?.Set(task); // set metadata and begin scope

                try
                {
                    await handler.HandleAsync(task.Data, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    /// A failed event must not prevent the handler from receiving later events
                    _logger.Error(exception, "{Module} | {Handler} failed to handle {@Event}",
                        nameof(TransientBusEventConsumer<T>),
                        handler.GetType().Name,
                        task.Data);
                }
            }
        }
    }
}