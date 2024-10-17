using Juice.Locks.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Juice.Locks.Redis
{
    internal class RedLock : IDistributedLock
    {
        private static RedisOptions configuration;
        /// <summary>  
        /// The lazy connection.  
        /// </summary>  
        private Lazy<ConnectionMultiplexer> lazyConnection = new Lazy<ConnectionMultiplexer>(() =>
        {
            return ConnectionMultiplexer.Connect(configuration.ConnectionString);
        });

        /// <summary>  
        /// Gets the connection.  
        /// </summary>  
        /// <value>The connection.</value>  
        public ConnectionMultiplexer Connection => lazyConnection.Value;

        private readonly ILogger _logger;
        public RedLock(ILogger<RedLock> logger, IOptions<RedisOptions> options)
        {
            _logger = logger;
            configuration = options.Value;
        }

        public async Task<ILock?> AcquireLockAsync(string key, string? issuer, TimeSpan expiration)
        {
            try
            {
                if (key == null)
                {
                    throw new ArgumentNullException(nameof(key));
                }

                var flag = await Connection.GetDatabase().StringSetAsync(key, issuer ?? "", expiration, When.NotExists);
                if (flag || (issuer != "" && (await Connection.GetDatabase().StringGetAsync(key)).ToString() == issuer))
                {
                    if (!flag)
                    {
                        // renew lock expiration
                        await Connection.GetDatabase().KeyExpireAsync(key, expiration);
                    }
                    return new JLock(this, key, issuer, DateTimeOffset.Now.Add(expiration));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Acquire lock fail...{ex.Message}");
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
                var res = Connection.GetDatabase().ScriptEvaluate(lua_script,
                                                           new RedisKey[] { @lock.Key },
                                                           new RedisValue[] { @lock.Issuer ?? "" });
                var ok = (bool)res;
                if (ok)
                {
                    @lock.Dispose();
                    _logger.LogInformation($"ReleaseLock {@lock.Key} {@lock.Issuer}");
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError($"ReleaseLock lock fail...{ex.Message}");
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
                var res = await Connection.GetDatabase().ScriptEvaluateAsync(lua_script,
                                                           new RedisKey[] { @lock.Key },
                                                           new RedisValue[] { @lock.Issuer ?? "" });
                var ok = (bool)res;
                if (ok)
                {
                    @lock.Dispose();
                    _logger.LogInformation($"ReleaseLock {@lock.Key} {@lock.Issuer}");
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError($"ReleaseLock lock fail...{ex.Message}");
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
                var res = await Connection.GetDatabase().ScriptEvaluateAsync(lua_script,
                                                            new RedisKey[] { key });
                var ok = (bool)res;
                if (ok)
                {
                    _logger.LogInformation($"ReleaseLock {key}");
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError($"ReleaseLock lock fail...{ex.Message}");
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
                var res = await Connection.GetDatabase().ScriptEvaluateAsync(lua_script,
                                                            new RedisKey[] { key });
                var issuer = res.ToString();
                if (issuer == null)
                {
                    return null;
                }
                issuer = issuer == "" ? null : issuer;

                var expireTime = await Connection.GetDatabase().KeyTimeToLiveAsync(key);
                return new JLock(this, key, issuer, DateTimeOffset.Now.Add(expireTime ?? TimeSpan.Zero));
            }
            catch (Exception ex)
            {
                _logger.LogError($"GetLockInfo fail...{ex.Message}");
                return default;
            }
        }
    }
}
