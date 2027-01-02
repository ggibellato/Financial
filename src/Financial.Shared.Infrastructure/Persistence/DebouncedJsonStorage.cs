using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Persistence;
using Financial.Shared.Abstractions.Sync;
using Financial.Shared.Infrastructure.Resilience;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.Shared.Infrastructure.Persistence;

public sealed class DebouncedJsonStorage : IJsonStorage
{
    private const int DefaultMaxRetries = 5;
    private const string LoadOperation = "JsonStorage.Load";
    private const string SaveOperation = "JsonStorage.Save";
    private static readonly TimeSpan DefaultFlushTimeout = TimeSpan.FromSeconds(8);

    private readonly IJsonStorage _inner;
    private readonly TimeSpan _debounceWindow;
    private readonly TimeProvider _timeProvider;
    private readonly int _maxRetries;
    private readonly TimeSpan _flushTimeout;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger _logger;
    private readonly object _lock = new();

    private string? _pendingJson;
    private ExecutionContext? _pendingWriteContext;
    private bool _isDirty;
    private bool _isSaveInFlight;
    private long _generation;
    private Task _currentCycleTask = Task.CompletedTask;
    private SyncState _state = SyncState.Idle;
    private string? _lastError;
    private DateTime? _lastSuccessfulSaveUtc;
    private DateTime? _oldestQueuedChangeUtc;
    private DateTime? _oldestChangeBeingSavedUtc;

    public DebouncedJsonStorage(
        IJsonStorage inner,
        TimeSpan debounceWindow,
        TimeProvider? timeProvider = null,
        ITelemetryTracer? tracer = null,
        ILogger? logger = null)
        : this(inner, debounceWindow, timeProvider, DefaultMaxRetries, DefaultFlushTimeout, tracer, logger)
    {
    }

    internal DebouncedJsonStorage(
        IJsonStorage inner,
        TimeSpan debounceWindow,
        TimeProvider? timeProvider,
        int maxRetries,
        TimeSpan flushTimeout,
        ITelemetryTracer? tracer = null,
        ILogger? logger = null)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _debounceWindow = debounceWindow;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _maxRetries = maxRetries;
        _flushTimeout = flushTimeout;
        _tracer = tracer ?? NoOpTelemetryTracer.Instance;
        _logger = logger ?? NullLogger.Instance;
    }

    public async Task<string> ReadAsync()
    {
        using var span = _tracer.StartSpan(LoadOperation);
        try
        {
            var json = await RetryTransientFailuresAsync(LoadOperation, _inner.ReadAsync).ConfigureAwait(false);
            span.MarkSuccess();
            return json;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public Task WriteAsync(string json)
    {
        lock (_lock)
        {
            _pendingJson = json;
            _pendingWriteContext = ExecutionContext.Capture();
            _isDirty = true;
            _oldestQueuedChangeUtc ??= _timeProvider.GetUtcNow().UtcDateTime;
            var myGeneration = ++_generation;

            if (!_isSaveInFlight)
            {
                _state = SyncState.Pending;
                _currentCycleTask = Task.Run(() => RunDebounceThenSaveAsync(myGeneration));
            }
        }

        return Task.CompletedTask;
    }

    public SyncStatus GetStatus()
    {
        lock (_lock)
        {
            return new SyncStatus(
                _state, _lastError, _lastSuccessfulSaveUtc, _oldestChangeBeingSavedUtc ?? _oldestQueuedChangeUtc);
        }
    }

    public async Task FlushAsync()
    {
        Task cycleToAwait;
        lock (_lock)
        {
            if (!_isDirty && !_isSaveInFlight)
            {
                return;
            }

            if (_isDirty && !_isSaveInFlight)
            {
                // Invalidate any outstanding debounce wait so it no-ops instead of double-saving.
                _generation++;
                _currentCycleTask = StartCycleInPendingWriteContext(SaveNowAsync);
            }

            cycleToAwait = _currentCycleTask;
        }

        var timeoutTask = Task.Delay(_flushTimeout, _timeProvider);
        var completed = await Task.WhenAny(cycleToAwait, timeoutTask).ConfigureAwait(false);

        if (completed == cycleToAwait)
        {
            await cycleToAwait.ConfigureAwait(false);
        }
    }

    // A cycle can be started by a flush at shutdown or by the end of an earlier save, and the save
    // span would then join whichever trace happened to be current there. Running it in the context
    // captured with the JSON it saves puts the save in the trace of the request that wrote it.
    private Task StartCycleInPendingWriteContext(Func<Task> cycle)
    {
        if (_pendingWriteContext is null)
        {
            return Task.Run(cycle);
        }

        Task? started = null;
        ExecutionContext.Run(_pendingWriteContext, _ => started = Task.Run(cycle), null);
        return started!;
    }

    private async Task RunDebounceThenSaveAsync(long generation)
    {
        // The wait runs on the injected provider, which is TimeProvider.System everywhere in
        // production. Tests substitute a controllable clock so they can step the window instead of
        // sleeping against it - racing a real timer is what made these tests flaky in CI.
        await Task.Delay(_debounceWindow, _timeProvider).ConfigureAwait(false);

        lock (_lock)
        {
            if (generation != _generation || _isSaveInFlight)
            {
                return;
            }
        }

        await SaveNowAsync().ConfigureAwait(false);
    }

    private async Task SaveNowAsync()
    {
        string jsonToSave;
        lock (_lock)
        {
            _isSaveInFlight = true;
            _isDirty = false;
            _oldestChangeBeingSavedUtc = _oldestQueuedChangeUtc;
            _oldestQueuedChangeUtc = null;
            jsonToSave = _pendingJson!;
            _state = SyncState.Saving;
        }

        using var span = _tracer.StartSpan(SaveOperation);
        try
        {
            await RetryTransientFailuresAsync(
                SaveOperation,
                async () =>
                {
                    await _inner.WriteAsync(jsonToSave).ConfigureAwait(false);
                    return true;
                }).ConfigureAwait(false);

            span.MarkSuccess();
            HandleSaveSuccess();
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            // Exception type only - storage exception messages may embed file paths/identifiers,
            // and the document content itself must never reach the log stream.
            _logger.LogError("{Operation} failed after retries with {ErrorType}", SaveOperation, ex.GetType().Name);
            HandleSaveFailure(ex);
        }
    }

    private Task<T> RetryTransientFailuresAsync<T>(string operation, Func<Task<T>> action) =>
        TransientRetryPolicy.ExecuteWithRetryAsync(
            action,
            _maxRetries,
            // The retry policy's message carries only the exception type and retry counters,
            // never document content - safe to log verbatim (logging-audit.md priority 3:
            // a retry firing must be visible in the log stream).
            message => _logger.LogWarning("{Operation} {RetryDetail}", operation, message),
            (wait, cancellationToken) => Task.Delay(wait, _timeProvider, cancellationToken));

    private void HandleSaveSuccess()
    {
        lock (_lock)
        {
            _isSaveInFlight = false;
            _lastSuccessfulSaveUtc = _timeProvider.GetUtcNow().UtcDateTime;
            _oldestChangeBeingSavedUtc = null;

            if (_isDirty)
            {
                // A write arrived while this save was in flight - start a fresh cycle for it
                // instead of going idle.
                _state = SyncState.Pending;
                var myGeneration = ++_generation;
                _currentCycleTask = StartCycleInPendingWriteContext(() => RunDebounceThenSaveAsync(myGeneration));
            }
            else
            {
                _state = SyncState.Idle;
                _pendingWriteContext = null;
            }
        }
    }

    private void HandleSaveFailure(Exception ex)
    {
        lock (_lock)
        {
            _isSaveInFlight = false;
            _state = SyncState.Failed;
            _lastError = ex.Message;
            _isDirty = true;
            _oldestQueuedChangeUtc = _oldestChangeBeingSavedUtc;
            _oldestChangeBeingSavedUtc = null;

            // Deliberately does not auto-start a follow-up cycle - only a subsequent WriteAsync or
            // an explicit FlushAsync re-arms it, avoiding a retry storm against a persistently
            // failing Drive. Staying dirty is what lets the shutdown flush still save the document.
        }
    }
}
