using System;

namespace Juice.Locks.Redis
{
    /// <summary>
    /// Obsolete: Use Juice.Extensions.Redis.RedisOptions instead.
    /// This class will be removed in a future version.
    /// </summary>
    [Obsolete("Use Juice.Extensions.Redis.RedisOptions instead. This class will be removed in a future version.", false)]
    public class RedisOptions
    {
        public string ConnectionString { get; set; }
    }
}
