using System;
using System.Threading;

namespace TXYDome.Realm
{
    // 一个世界只由一个主线程驱动。W 个常驻线程各负责连续 ID 区间；
    // 即使有数千个 NPC，也不会创建数千个任务或无限增长的待处理队列。
    public sealed class TickWorkers : IDisposable
    {
        readonly object gate = new object();
        readonly Thread[] threads;
        int epoch, remaining, size, active;
        bool stopping;
        Action<int, int> kernel;
        Exception failure;
        public int Count => threads.Length;
        public int Peak { get; private set; }
        public bool Stopped { get; private set; }

        public TickWorkers(int count)
        {
            if (count < 1 || count > 4) throw new ArgumentOutOfRangeException(nameof(count));
            threads = new Thread[count];
            try
            {
                for (int i = 0; i < count; i++)
                {
                    int slot = i;
                    var worker = new Thread(() => Work(slot)) { IsBackground = true, Name = "Realm shard " + i };
                    worker.Start(); threads[i] = worker;
                }
            }
            catch { Dispose(); throw; }
        }
        void Work(int slot)
        {
            int seen = 0;
            while (true)
            {
                Action<int, int> job; int count;
                lock (gate)
                {
                    while (!stopping && seen == epoch) Monitor.Wait(gate);
                    if (stopping) return;
                    seen = epoch; job = kernel; count = size;
                    Peak = Math.Max(Peak, ++active);
                }
                Exception error = null;
                try { job(count * slot / Count, count * (slot + 1) / Count); }
                catch (Exception ex) { error = ex; }
                finally
                {
                    lock (gate)
                    {
                        if (error != null && failure == null) failure = error;
                        active--;
                        if (--remaining == 0) Monitor.PulseAll(gate);
                    }
                }
            }
        }
        public void Run(int count, Action<int, int> job)
        {
            lock (gate)
            {
                if (stopping) throw new ObjectDisposedException(nameof(TickWorkers));
                if (remaining != 0) throw new InvalidOperationException("Tick already in progress");
                kernel = job ?? throw new ArgumentNullException(nameof(job));
                size = count; Peak = 0; failure = null; remaining = Count; epoch++;
                Monitor.PulseAll(gate);
                // 锁既是完成屏障，也是内存屏障。返回以后才可在主线程消费意图。
                while (remaining != 0) Monitor.Wait(gate);
                kernel = null;
                if (failure != null) throw new InvalidOperationException("Realm worker failed", failure);
            }
        }
        public void Dispose()
        {
            lock (gate) { stopping = true; Monitor.PulseAll(gate); }
            foreach (var t in threads) t?.Join();
            Stopped = true;
        }
    }
}
