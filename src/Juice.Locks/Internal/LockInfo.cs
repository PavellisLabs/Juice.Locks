
namespace Juice.Locks.Internal
{
    public record LockInfo: ILockInfo
    {
        public string? Issuer { get; init; }
        public DateTimeOffset ExpireTime { get; init; }
    }
}
