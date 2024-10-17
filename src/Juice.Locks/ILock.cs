namespace Juice.Locks
{
    public interface ILock : ILockInfo, IDisposable
    {
        public event EventHandler<LockEventArgs>? Released;
        public string Key { get; }
        public bool IsReleased { get; }
    }

}
