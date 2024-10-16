using Juice.Locks;
using Juice.Locks.Redis;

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
        public static IServiceCollection AddRedLock(this IServiceCollection services, Action<RedisOptions> configure)
        {
            services.Configure(configure);
            return services.AddSingleton<IDistributedLock, RedLock>();
        }
    }
}
