using Juice.Locks;
using Juice.Locks.ShareFile;

namespace Microsoft.Extensions.DependencyInjection
{
    public static class SharedFileLockServiceCollectionExtensions
    {
        /// <summary>
        /// Add SharedFile distributed lock service
        /// <para>NOTE: this is not really distributed locker and it can not be shared between applications</para>
        /// </summary>
        /// <param name="services"></param>
        /// <param name="configure"></param>
        /// <returns></returns>
        public static IServiceCollection AddShareFileLock(this IServiceCollection services, Action<FileLockerOptions> configure)
        {
            services.Configure(configure);
            return services.AddSingleton<IDistributedLock, FileLocker>();
        }
    }
}
