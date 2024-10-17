
namespace Juice.Locks.ShareFile
{
    internal record LockRecord
    {
        public string? Issuer { get; init; }
        public DateTimeOffset ExpireTime { get; init; }
    }
}
