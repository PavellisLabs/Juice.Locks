using System.Collections.Concurrent;
using Juice.Locks.Internal;
using Microsoft.Extensions.Logging;

namespace Juice.Locks.InMemory
{
    internal class InMemoryLocker : IDistributedLock
    {
        private readonly ILogger _logger;
        private readonly ConcurrentDictionary<string, JLock> _locks = new();
        public InMemoryLocker(ILogger<InMemoryLocker> logger)
        {
            _logger = logger;
        }
        private ILock? AcquireLock(string key, string? issuer, TimeSpan expiration)
        {
            try
            {
                if (key == null)
                {
                    throw new ArgumentNullException(nameof(key));
                }
                var flag = _locks.TryAdd(key, new JLock(this, key, issuer, DateTimeOffset.Now.Add(expiration)));
                if (flag || (!string.IsNullOrWhiteSpace(_locks[key].Issuer) && _locks[key].Issuer==issuer))
                {
                    return _locks[key];
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Acquire lock fail...{ex.Message}");
            }
            return default;
        }
        public Task<ILock?> AcquireLockAsync(string key, string? issuer, TimeSpan expiration)
        {
            return Task.FromResult(AcquireLock(key, issuer, expiration));
        }
        public bool ReleaseLock(ILock @lock)
        {
            try
            {
                if (@lock == null)
                {
                    throw new ArgumentNullException(nameof(@lock));
                }
                if (_locks.TryGetValue(@lock.Key, out var lockItem)
                    && (lockItem.Issuer ?? "") == (@lock.Issuer ?? "")
                    && _locks.TryRemove(@lock.Key, out var _))
                {
                    @lock.Dispose();
                    return true;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Release lock fail...{ex.Message}");
            }
            return false;
        }
        public Task<bool> ReleaseLockAsync(ILock @lock)
        {
            return Task.FromResult(ReleaseLock(@lock));
        }
        public Task<bool> ReleaseLockAsync(string key)
        {
            if (_locks.TryRemove(key, out var lockItem))
            {
                lockItem.Dispose();
                return Task.FromResult(true);
            }
            return Task.FromResult(false);
        }

        public Task<ILockInfo?> GetLockInfoAsync(string key)
            => Task.FromResult(_locks.TryGetValue(key, out var l)
                ? (ILockInfo?)new LockInfo { Issuer = l.Issuer, ExpireTime = l.ExpireTime } : default);
    }
}
