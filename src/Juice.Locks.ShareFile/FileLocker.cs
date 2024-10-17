using System.Text;
using Juice.Locks.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using Polly;
using Polly.Retry;

namespace Juice.Locks.ShareFile
{
    internal class FileLocker : IDistributedLock
    {
        private readonly ILogger _logger;
        private readonly IOptionsSnapshot<FileLockerOptions> _options;

        public FileLocker(ILogger<FileLocker> logger, IOptionsSnapshot<FileLockerOptions> options)
        {
            _logger = logger;
            _options = options;
        }

        private async Task<string> ReadAllTextAsync(FileStream file)
        {
            var buffer = new byte[file.Length];
#if NET6_0
            await file.ReadAsync(buffer);
#endif
#if NET8_0_OR_GREATER
            await file.ReadExactlyAsync(buffer);
#endif
            return Encoding.UTF8.GetString(buffer);
        }
        private string GetFilePath(string key)
        {
            if (string.IsNullOrEmpty(_options.Value.Path))
            {
                throw new ArgumentNullException(nameof(_options.Value.Path));
            }
            return Path.Combine(_options.Value.Path, $"{key}.lock");
        }

        public async Task<ILock?> AcquireLockAsync(string key, string? issuer, TimeSpan expiration)
        {
            if (string.IsNullOrEmpty(_options.Value.Path))
            {
                throw new ArgumentNullException(nameof(_options.Value.Path));
            }

            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentNullException(nameof(key));
            }
            var filePath = GetFilePath(key);
            var dir = Path.GetDirectoryName(filePath);
            if (dir != null && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            _logger.LogDebug($"Acquire lock {key} by {issuer} with expiration {expiration}. {filePath}");

            try
            {
                using var file = File.Open(filePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);

                var content = await ReadAllTextAsync(file);
                if (_logger.IsEnabled(LogLevel.Debug))
                {
                    _logger.LogDebug($"Read lock info: {key} by {issuer} {content}");
                }

                var lockInfo = !string.IsNullOrEmpty(content) ?
                    JsonConvert.DeserializeObject<LockRecord>(content) : default;
                if (lockInfo != null && (string.IsNullOrWhiteSpace(lockInfo.Issuer) || lockInfo.Issuer != issuer)
                    && lockInfo.ExpireTime > DateTimeOffset.Now)
                {
                    _logger.LogDebug($"Locked by another. {key} {issuer}");
                    return default;
                }
                if (lockInfo == null || lockInfo.ExpireTime <= DateTimeOffset.Now)
                {
                    if (_logger.IsEnabled(LogLevel.Debug))
                    {
                        var reason = lockInfo == null ? "new" : "expired";
                        _logger.LogDebug($"Write lock info... {key} by {issuer}. Reason: {reason}");
                    }
                    lockInfo = new LockRecord
                    {
                        Issuer = issuer,
                        ExpireTime = DateTimeOffset.Now.Add(expiration)
                    };
                    await file.WriteAsync(Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(lockInfo)));
                    await file.FlushAsync();
                }
                return new JLock(this, key, issuer, lockInfo.ExpireTime);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Acquire lock {key} by {issuer} fail...{ex.Message}");
            }
            return default;
        }

        public bool ReleaseLock(ILock @lock)
            => ReleaseLockAsync(@lock).GetAwaiter().GetResult();

        public async Task<bool> ReleaseLockAsync(ILock @lock)
        {
            if (string.IsNullOrEmpty(_options.Value.Path))
            {
                throw new ArgumentNullException(nameof(_options.Value.Path));
            }

            try
            {
                var filePath = GetFilePath(@lock.Key);

                var pipeline = new ResiliencePipelineBuilder()
                    .AddRetry(new RetryStrategyOptions
                    {
                        DelayGenerator = async (arg) => { await Task.Yield(); return TimeSpan.FromMilliseconds(Math.Pow(2, arg.AttemptNumber) * 17); },
                        MaxRetryAttempts = 5,
                        OnRetry = async (arg) => { await Task.Yield(); _logger.LogWarning($"Release lock {@lock.Key} by {@lock.Issuer} fail... Attempt #{arg.AttemptNumber}"); }
                    }) // Add retry using the default options
                    .AddTimeout(TimeSpan.FromSeconds(3)) // Add 3 seconds timeout
                    .Build(); // Builds the resilience pipeline


                await pipeline.ExecuteAsync(async token =>
                {
                    try
                    {
                        if (!File.Exists(filePath))
                        {
                            return;
                        }
                        using (var file = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.None))
                        {
                            var content = await ReadAllTextAsync(file);
                            var lockInfo = JsonConvert.DeserializeObject<LockRecord>(content);
                            if (lockInfo == null)
                            {
                                return;
                            }
                            if (lockInfo.Issuer != @lock.Issuer)
                            {
                                throw new InvalidOperationException($"Lock file {filePath} is locked by another process.");
                            }
                        }
                        File.Delete(filePath);

                        return;
                    }
                    catch
                    {
                        throw new InvalidOperationException($"Lock file {filePath} is locked by another process.");
                    }

                });
                @lock.Dispose();
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError($"Release lock {@lock.Key} by {@lock.Issuer} fail...{ex.Message}");
            }
            return false;
        }

        public Task<bool> ReleaseLockAsync(string key)
        {
            if (string.IsNullOrEmpty(_options.Value.Path))
            {
                throw new ArgumentNullException(nameof(_options.Value.Path));
            }
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentNullException(nameof(key));
            }
            try
            {
                var filePath = GetFilePath(key);

                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
                return Task.FromResult(true);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Release lock {key} fail...{ex.Message}");
            }
            return Task.FromResult(false);
        }

        public async Task<ILockInfo?> GetLockInfoAsync(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentNullException(nameof(key));
            }
            var filePath = GetFilePath(key);
            if (!File.Exists(filePath))
            {
                return default;
            }
            try
            {
                using var file = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                var content = await ReadAllTextAsync(file);
                return JsonConvert.DeserializeObject<LockInfo>(content);
            }
            catch (Exception ex)
            {
                _logger.LogError($"Get lock info {key} fail...{ex.Message}");
                return default;
            }
        }
    }
}
