
namespace Juice.Locks
{
    public interface ILockInfo
    {
        public string? Issuer { get; }
        public DateTimeOffset ExpireTime { get; }
        public virtual bool IsExpired => ExpireTime <= DateTimeOffset.UtcNow;
    }
}
