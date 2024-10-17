using System.Diagnostics;

namespace Juice.Locks.Internal
{
    public class JLock : ILock
    {
        protected static int globalCounter = 0;
        private IDistributedLock _locker;
        public JLock(IDistributedLock locker, string key, string? issuer, DateTimeOffset expireTime)
        {
            _locker = locker;
            Key = key;
            Issuer = issuer;
            ExpireTime = expireTime;
            Interlocked.Increment(ref globalCounter);
        }
        public string Key { get; init; }
        public string? Issuer { get; init; }

        public DateTimeOffset ExpireTime { get; init; }

        public bool IsReleased { get; private set; }

        public event EventHandler<LockEventArgs>? Released;


        #region IDisposable Support


        private bool disposedValue = false; // To detect redundant calls
        private bool _isReleasing;
        protected virtual void Dispose(bool callFromLocker)
        {
            if (!disposedValue)
            {

                //  dispose managed state (managed objects).
                try
                {
                    if (_isReleasing)
                    {
                        return;
                    }
                    if (!callFromLocker)
                    {
                        _isReleasing = true;
                        if (_locker.ReleaseLock(this))
                        {
                            IsReleased = true;
                        }
                        _isReleasing = false;
                    }
                    else
                    {
                        IsReleased = true;
                    }
                }
                catch { }
                try
                {
                    var handler = Released;
                    if (handler != null && IsReleased)
                    {
                        handler(this, new LockEventArgs { Key = Key, Issuer = Issuer });
                    }
                    Released = null;
                }
                catch { }
                Interlocked.Decrement(ref globalCounter);
                disposedValue = true;
            }
        }

        // This code added to correctly implement the disposable pattern.
        public void Dispose()
        {
            // Do not change this code. Put cleanup code in Dispose(bool callFromLocker) above.
            var callFromLocker = new StackFrame(1, false).GetMethod()?.DeclaringType?.IsAssignableTo(typeof(IDistributedLock)) ?? false;
            Dispose(callFromLocker);
            GC.SuppressFinalize(this);
        }

        #endregion
    }
}
