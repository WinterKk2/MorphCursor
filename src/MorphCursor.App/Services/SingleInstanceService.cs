using System.Threading;

namespace MorphCursor.App.Services;

/// <summary>
/// 通过命名互斥体与事件保证仅运行单一 MorphCursor 实例，并在重复启动时唤醒已有设置的窗口。
/// </summary>
internal sealed class SingleInstanceService : IDisposable
{
    private const string MutexName = @"Local\MorphCursor.SingleInstance.Mutex";
    private const string ActivateEventName = @"Local\MorphCursor.ActivateSettings.Event";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _activateEvent;
    private RegisteredWaitHandle? _registeredWait;
    private Action? _onActivateRequested;
    private bool _disposed;

    private SingleInstanceService(
        Mutex mutex,
        EventWaitHandle activateEvent,
        bool isPrimary)
    {
        _mutex = mutex;
        _activateEvent = activateEvent;
        IsPrimaryInstance = isPrimary;
    }

    internal bool IsPrimaryInstance { get; }

    internal static SingleInstanceService Acquire()
    {
        var mutex = new Mutex(
            initiallyOwned: true,
            MutexName,
            out var createdNew);
        var activateEvent = new EventWaitHandle(
            initialState: false,
            EventResetMode.AutoReset,
            ActivateEventName);

        return new SingleInstanceService(mutex, activateEvent, createdNew);
    }

    internal void SignalPrimaryInstance()
    {
        try
        {
            _activateEvent.Set();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    internal void ListenForActivation(Action onActivateRequested)
    {
        if (!IsPrimaryInstance || _disposed)
        {
            return;
        }

        _onActivateRequested = onActivateRequested;
        _registeredWait ??= ThreadPool.RegisterWaitForSingleObject(
            _activateEvent,
            static (state, _) =>
            {
                var service = (SingleInstanceService)state!;
                service._onActivateRequested?.Invoke();
            },
            this,
            Timeout.Infinite,
            executeOnlyOnce: false);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _registeredWait?.Unregister(null);
        _registeredWait = null;
        _activateEvent.Dispose();

        if (IsPrimaryInstance)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
            }
        }

        _mutex.Dispose();
    }
}
