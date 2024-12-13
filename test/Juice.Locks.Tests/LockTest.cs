using System;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Juice.Extensions.DependencyInjection;
using Juice.XUnit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using Xunit.Abstractions;
using System.Collections.Generic;
using System.IO;

namespace Juice.Locks.Tests
{
    public class LockTest
    {
        private readonly ITestOutputHelper _output;

        public LockTest(ITestOutputHelper testOutput)
        {
            _output = testOutput;
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
        }

        [IgnoreOnCITheory(DisplayName = "Should lock single instance"), TestPriority(999)]
        [InlineData(3, "redis")]
        [InlineData(4, "redis")]
        [InlineData(5, "redis")]
        [InlineData(6, "redis")]
        [InlineData(3, "inmemory")]
        [InlineData(4, "inmemory")]
        [InlineData(5, "inmemory")]
        [InlineData(6, "inmemory")]
        [InlineData(3, "sharedfile")]
        [InlineData(4, "sharedfile")]
        [InlineData(5, "sharedfile")]
        [InlineData(6, "sharedfile")]
        public void Object_should_lock(int parallelInstances, string lockType)
        {
            var resolver = new DependencyResolver
            {
                CurrentDirectory = AppContext.BaseDirectory
            };

            resolver.ConfigureServices(services =>
            {
                var configService = services.BuildServiceProvider().GetRequiredService<IConfigurationService>();
                var configuration = configService.GetConfiguration();

                services.AddSingleton(provider => _output);

                services.AddLogging(builder =>
                {
                    builder.ClearProviders()
                    .AddTestOutputLogger()
                    .AddConfiguration(configuration.GetSection("Logging"));
                });
                if (lockType == "redis")
                {
                    services.AddRedLock(options => options.ConnectionString = configuration.GetConnectionString("Redis")
                        ?? throw new ArgumentNullException("Redis connection string"));
                }
                else if (lockType == "inmemory")
                {
                    services.AddInMemoryLock();
                }
                else if (lockType == "sharedfile")
                {
                    services.AddShareFileLock(options => options.Path = "C:\\Workspace\\Locks");
                }

            });

            using var scope = resolver.ServiceProvider.CreateScope();
            var locker = scope.ServiceProvider.GetRequiredService<IDistributedLock>();

            var lockCounts = new int[4];
            var lockTypes = new string[] { "food", "orange", "apple", "chiken" };
            Parallel.For(0, 3, async x =>
            {
                var voucher = new Voucher();
                var food = lockTypes[x];
                var timeout = TimeSpan.FromSeconds(3);
                var expireAt = DateTimeOffset.Now.Add(timeout);
                var result = Parallel.For(0, parallelInstances, y =>
                {
                    var person = $"person {y}";
                    TryEatWithVoucher(person, food, voucher, locker, ref lockCounts[x]);
                });

                while (!result.IsCompleted || DateTimeOffset.Now > expireAt)
                {
                    await Task.Delay(50);
                }
                _output.WriteLine(voucher.ToString());
                lockCounts[x].Should().Be(result.IsCompleted ? 0 : 1);
                voucher.Applied.Should().BeTrue();
                voucher.Invalid.Should().BeFalse();
            });

        }

        [IgnoreOnCITheory(DisplayName = "Should lock async")]
        [InlineData("redis")]
        [InlineData("inmemory")]
        [InlineData("sharedfile")]
        public async Task Object_should_lock_Async(string lockType)
        {
            var resolver = new DependencyResolver
            {
                CurrentDirectory = AppContext.BaseDirectory
            };

            resolver.ConfigureServices(services =>
            {
                var configService = services.BuildServiceProvider().GetRequiredService<IConfigurationService>();
                var configuration = configService.GetConfiguration();

                services.AddSingleton(provider => _output);

                services.AddLogging(builder =>
                {
                    builder.ClearProviders()
                    .AddTestOutputLogger()
                    .AddConfiguration(configuration.GetSection("Logging"));
                });

                if (lockType == "redis")
                {
                    services.AddRedLock(options => options.ConnectionString = configuration.GetConnectionString("Redis")
                        ?? throw new ArgumentNullException("Redis connection string"));
                }
                else if (lockType == "inmemory")
                {
                    services.AddInMemoryLock();
                }
                else if (lockType == "sharedfile")
                {
                    services.AddShareFileLock(options => options.Path = "C:\\Workspace\\Locks");
                }
            });

            var locker = resolver.ServiceProvider.GetRequiredService<IDistributedLock>();


            int lockCount = 0;

            var voucher = new Voucher();
            var timeout = TimeSpan.FromSeconds(3);
            var expireAt = DateTimeOffset.Now.Add(timeout);

            var result = Parallel.For(0, 5, y =>
            {
                string person = $"person {y}";
                string food = "food";
                TryEatWithVoucher(person, food, voucher, locker, ref lockCount);

            });
            while (!result.IsCompleted || DateTimeOffset.Now > expireAt)
            {
                await Task.Delay(50);
            }

            lockCount.Should().Be(result.IsCompleted ? 0 : 1);
            _output.WriteLine(voucher.ToString());

            voucher.Applied.Should().BeTrue();
            voucher.Invalid.Should().BeFalse();
        }

        [IgnoreOnCITheory(DisplayName = "Should release lock by key")]
        [InlineData("redis")]
        [InlineData("inmemory")]
        [InlineData("sharedfile")]
        public async Task Lock_should_release_Async(string lockType)
        {
            var resolver = new DependencyResolver
            {
                CurrentDirectory = AppContext.BaseDirectory
            };

            resolver.ConfigureServices(services =>
            {
                var configService = services.BuildServiceProvider().GetRequiredService<IConfigurationService>();
                var configuration = configService.GetConfiguration();

                services.AddSingleton(provider => _output);

                services.AddLogging(builder =>
                {
                    builder.ClearProviders()
                    .AddTestOutputLogger()
                    .AddConfiguration(configuration.GetSection("Logging"));
                });

                if (lockType == "redis")
                {
                    services.AddRedLock(options => options.ConnectionString = configuration.GetConnectionString("Redis")
                        ?? throw new ArgumentNullException("Redis connection string"));
                }
                else if (lockType == "inmemory")
                {
                    services.AddInMemoryLock();
                }
                else if (lockType == "sharedfile")
                {
                    services.AddShareFileLock(options => options.Path = "C:\\Workspace\\Locks");
                }
            });

            var locker = resolver.ServiceProvider.GetRequiredService<IDistributedLock>();

            var lockObj = new Voucher();
            var @lock = await locker.AcquireLockAsync(lockObj.Id.ToString(), "A", TimeSpan.FromSeconds(5));
            @lock.Should().NotBeNull();
            var @lock2 = await locker.AcquireLockAsync(lockObj.Id.ToString(), "B", TimeSpan.FromSeconds(5));
            @lock2.Should().BeNull();
            var released = await locker.ReleaseLockAsync(lockObj.Id.ToString());
            released.Should().BeTrue();
            using (var @lock3 = await locker.AcquireLockAsync(lockObj.Id.ToString(), "C", TimeSpan.FromSeconds(5)))
            {
                @lock3.Should().NotBeNull();
                using var @lock31 = await locker.AcquireLockAsync(lockObj.Id.ToString(), "C", TimeSpan.FromSeconds(5));
                @lock31.Should().NotBeNull();

                using var @lock32 = await locker.AcquireLockAsync(lockObj.Id.ToString(), TimeSpan.FromSeconds(5));
                @lock32.Should().BeNull();

                var lockInfo = await locker.GetLockInfoAsync(lockObj.Id.ToString());
                lockInfo.Should().NotBeNull();
                lockInfo!.Issuer.Should().Be("C");
            }

            using var @lock4 = await locker.AcquireLockAsync(lockObj.Id.ToString(), null, TimeSpan.FromSeconds(5));
            @lock4.Should().NotBeNull();

            using var @lock5 = await locker.AcquireLockAsync(lockObj.Id.ToString(), "", TimeSpan.FromSeconds(5));
            @lock5.Should().BeNull();

            using var @lock6 = await locker.AcquireLockAsync(lockObj.Id.ToString(), TimeSpan.FromSeconds(5));
            @lock6.Should().BeNull();
        }

        private void TryEatWithVoucher(string person, string food, Voucher voucher, IDistributedLock locker, ref int lockCount)
        {
            var @lock = locker.AcquireLockAsync(voucher, TimeSpan.FromMinutes(1), obj => obj.Id, person).GetAwaiter().GetResult();

            if (@lock == null)
            {
                _output.WriteLine($"{person} begin eat {food} at {DateTimeOffset.Now.Ticks}. Locking voucher {voucher.Id} failure");
                return;
            }
            @lock.Released += (sender, e) =>
            {
                _output.WriteLine($"lock released {e.Key} {e.Issuer} {DateTimeOffset.Now.Ticks}");
            };
            using (@lock)
            {
                Interlocked.Increment(ref lockCount);
                if (voucher.Apply(person, food))
                {
                    _output.WriteLine($"{person} begin eat {food} (with voucher {voucher.Id}) at {DateTimeOffset.Now.Ticks}.");
                }
                else
                {
                    _output.WriteLine($"{person} begin eat {food} at {DateTimeOffset.Now.Ticks}. Applying voucher {voucher.Id} failure");
                }

                if (new Random().NextDouble() < 0.6)
                {
                    var released = locker.ReleaseLock(@lock);

                    _output.WriteLine($"{person} released lock manually. Released: {released}  {DateTimeOffset.Now.Ticks}");
                }
                else
                {
                    _output.WriteLine($"{person} do not release lock ....");
                }
            }
            if (@lock.IsReleased)
            {
                Interlocked.Decrement(ref lockCount);
            }

        }

        [IgnoreOnCITheory(DisplayName = "Lock file should")]
        [InlineData("folder/file.mxf")]
        [InlineData("C:\\Workspace\\Locks\\folder1\\file.mxf")]
        public async Task Lock_file_should_Async(string fileName)
        {
            var resolver = new DependencyResolver
            {
                CurrentDirectory = AppContext.BaseDirectory
            };
            var path = "C:\\Workspace\\Locks";

            resolver.ConfigureServices(services =>
            {
                var configService = services.BuildServiceProvider().GetRequiredService<IConfigurationService>();
                var configuration = configService.GetConfiguration();

                services.AddSingleton(provider => _output);

                services.AddLogging(builder =>
                {
                    builder.ClearProviders()
                    .AddTestOutputLogger()
                    .AddConfiguration(configuration.GetSection("Logging"));
                });

                services.AddShareFileLock(options => options.Path = path);
            });

            var locker = resolver.ServiceProvider.GetRequiredService<IDistributedLock>();
            var lockfile = Path.Combine(path, fileName + ".lock");
            using (var @lock = await locker.AcquireLockAsync(fileName, "A", TimeSpan.FromSeconds(5)))
            {
                @lock.Should().NotBeNull();

                _output.WriteLine($"Lock file: {lockfile}");
                await Task.Delay(200);
                File.Exists(lockfile).Should().BeTrue();
            }

            File.Exists(lockfile).Should().BeFalse();

        }
    }

    internal class Voucher
    {
        private static int _instance = 0;
        public Voucher()
        {
            Id = $"v-{Interlocked.Increment(ref _instance)}";
        }
        public string Id { get; init; }
        public HashSet<string> Appliers { get; private set; } = new();
        public List<string> Dishes { get; private set; } = new();
        public int Amount { get; private set; }
        public int MaxAmount { get; init; } = 1;
        public bool Applied => Amount > 0;
        public bool Invalid => Amount > MaxAmount;
        public bool IsFull => Amount >= MaxAmount;

        public bool Apply(string applier, string dishes)
        {
            if (!IsFull && Appliers.Add(applier))
            {
                Amount++;
                Dishes.Add(dishes);
                return true;
            }
            return false;
        }

        public override string ToString() => $"{Id} Appliers:{string.Join(',', Appliers)} Dishes:{string.Join(',', Dishes)} Amount:{Amount}";
    }
}
