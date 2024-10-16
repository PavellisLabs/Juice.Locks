namespace Juice.Locks.ShareFile
{
    internal class LockInfo
    {
        public string? Issuer { get; set; }
        public DateTimeOffset ExpireTime { get; set; }
    }
}
