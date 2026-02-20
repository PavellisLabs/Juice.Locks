using Juice.Extensions.Redis;
using Juice.Locks.Internal;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Juice.Locks.Redis
{
    internal class RedLock : IDistributedLock
    {
        private readonly IRedisConnectionProvider _connectionProvider;
        private readonly ILogger _logger;

        public RedLock(IRedisConnectionProvider connectionProvider, ILogger<RedLock> logger)
        {
            _connectionProvider = connectionProvider;
            _logger = logger;
        }

        public async Task<ILock?> AcquireLockAsync(string key, string? issuer, TimeSpan expiration)
        {
            try
            {
                if (key == null)
                {
                    throw new ArgumentNullException(nameof(key));
                }

                var connection = await _connectionProvider.GetConnectionAsync();
                var db = connection.GetDatabase();
                
                var flag = await db.StringSetAsync(key, issuer ?? "", expiration, When.NotExists);
                if (flag || (issuer != "" && (await db.StringGetAsync(key)).ToString() == issuer))
                {
                    if (!flag)
                    {
                        // renew lock expiration
                        await db.KeyExpireAsync(key, expiration);
                    }
                    return new JLock(this, key, issuer, DateTimeOffset.Now.Add(expiration));
                }
            }
            catch (RedisConnectionException ex)
            {
                _logger.LogError(ex, "Failed to acquire lock for key '{Key}': Redis connection error", key);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to acquire lock for key '{Key}'", key);
            }
            return default;
        }

        public bool ReleaseLock(ILock @lock)
        {
            string lua_script = @"  
                if (redis.call('GET', KEYS[1]) == ARGV[1]) then  
                    redis.call('DEL', KEYS[1])  
                    return true  
                else  
                    return false  
                end  
                ";

            try
            {
                var connection = _connectionProvider.GetConnectionAsync().GetAwaiter().GetResult();
                var db = connection.GetDatabase();
                
                var res = db.ScriptEvaluate(lua_script,
                                           new RedisKey[] { @lock.Key },
                                           new RedisValue[] { @lock.Issuer ?? "" });
                var ok = (bool)res;
                if (ok)
                {
                    @lock.Dispose();
                    _logger.LogInformation("Released lock for key '{Key}' with issuer '{Issuer}'", @lock.Key, @lock.Issuer);
                    return true;
                }
                return false;
            }
            catch (RedisConnectionException ex)
            {
                _logger.LogError(ex, "Failed to release lock for key '{Key}': Redis connection error", @lock.Key);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to release lock for key '{Key}'", @lock.Key);
                return false;
            }
        }

        public async Task<bool> ReleaseLockAsync(ILock @lock)
        {
            string lua_script = @"  
                if (redis.call('GET', KEYS[1]) == ARGV[1]) then  
                    redis.call('DEL', KEYS[1])  
                    return true  
                else  
                    return false  
                end  
                ";

            try
            {
                var connection = await _connectionProvider.GetConnectionAsync();
                var db = connection.GetDatabase();
                
                var res = await db.ScriptEvaluateAsync(lua_script,
                                                           new RedisKey[] { @lock.Key },
                                                           new RedisValue[] { @lock.Issuer ?? "" });
                var ok = (bool)res;
                if (ok)
                {
                    @lock.Dispose();
                    _logger.LogInformation("Released lock for key '{Key}' with issuer '{Issuer}'", @lock.Key, @lock.Issuer);
                    return true;
                }
                return false;
            }
            catch (RedisConnectionException ex)
            {
                _logger.LogError(ex, "Failed to release lock for key '{Key}': Redis connection error", @lock.Key);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to release lock for key '{Key}'", @lock.Key);
                return false;
            }
        }

        public async Task<bool> ReleaseLockAsync(string key)
        {
            string lua_script = @"  
                if (redis.call('GET', KEYS[1])) then  
                    redis.call('DEL', KEYS[1])  
                    return true  
                else  
                    return false  
                end  
                ";

            try
            {
                var connection = await _connectionProvider.GetConnectionAsync();
                var db = connection.GetDatabase();
                
                var res = await db.ScriptEvaluateAsync(lua_script,
                                                            new RedisKey[] { key });
                var ok = (bool)res;
                if (ok)
                {
                    _logger.LogInformation("Released lock for key '{Key}'", key);
                    return true;
                }
                return false;
            }
            catch (RedisConnectionException ex)
            {
                _logger.LogError(ex, "Failed to release lock for key '{Key}': Redis connection error", key);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to release lock for key '{Key}'", key);
                return false;
            }
        }

        public async Task<ILockInfo?> GetLockInfoAsync(string key)
        {
            var lua_script = @"
                local lock = redis.call('GET', KEYS[1])
                if lock then
                    return lock
                else
                    return nil
                end
                ";
            try
            {
                var connection = await _connectionProvider.GetConnectionAsync();
                var db = connection.GetDatabase();
                
                var res = await db.ScriptEvaluateAsync(lua_script,
                                                            new RedisKey[] { key });
                var issuer = res.ToString();
                if (issuer == null)
                {
                    return null;
                }
                issuer = issuer == "" ? null : issuer;

                var expireTime = await db.KeyTimeToLiveAsync(key);
                return new JLock(this, key, issuer, DateTimeOffset.Now.Add(expireTime ?? TimeSpan.Zero));
            }
            catch (RedisConnectionException ex)
            {
                _logger.LogError(ex, "Failed to get lock info for key '{Key}': Redis connection error", key);
                return default;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get lock info for key '{Key}'", key);
                return default;
            }
        }
    }
}
