using Juice.Locks;
using Juice.Locks.Redis;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection
{
    public static class RedisLockServiceCollectionExtensions
    {
        /// <summary>
        /// Add Redis distributed lock service
        /// </summary>
        /// <param name="services"></param>
        /// <param name="configure"></param>
        /// <returns></returns>
        public static IServiceCollection AddRedLock(this IServiceCollection services, Action<Juice.Extensions.Redis.RedisOptions> configure)
        {
            services.TryAddRedisConnectionProvider(configure);
            services.TryAddSingleton<IDistributedLock, RedLock>();
            return services;
        }       
    }
}
