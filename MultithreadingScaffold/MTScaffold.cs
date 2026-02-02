using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace MultithreadingScaffold
{
    /// <summary>
    /// Multi-threading work scaffolding, used to quickly create multi-threaded work code.
    /// 多线程工作脚手架，用于快速的创建多线程工作的代码
    /// </summary>
    public class MTScaffold : IDisposable
    {
        #region 参数设置

        /// <summary>
        /// The multi-threading delegate used.
        /// 用于多线程工作执行的委托
        /// </summary>
        public delegate void ThreadWorker(long counter);
        /// <summary>
        /// Final action after multi-threading work end.
        /// 用于多线程工作完毕后的最终操作，超时重试结束时也会触发此函数
        /// </summary>
        public delegate void ThreadFinal();

        /// <summary>
        /// Work thread
        /// 工作的线程
        /// </summary>
        public ThreadWorker Worker = null;
        /// <summary>
        /// Action after multi-threading work end.
        /// 工作结束时调用
        /// </summary>
        public ThreadFinal Final = null;
        /// <summary>
        /// Used to determine how many threads are counted as the end of the total task after work.
        /// 工作量，用于判断多少个线程工作完毕后算作总任务结束
        /// </summary>
        public int Workload = 0;

        /// <summary>
        /// If use a new thread to start work, or block the current thread.
        /// 是否开启新线程作为调度线程，若为false则会阻塞当前线程
        /// </summary>
        public bool InNewThread = false;
        /// <summary>
        /// Whether to enable the planning mode, slice up tasks and start a fixed number of threads to execute the task, reducing thread switching.
        /// 是否开启规划模式，即对任务进行分块，然后启动固定数量的线程来进行操作，减少线程切换
        /// </summary>
        public bool IsPlanningMode = false;
        /// <summary>
        /// Whether to print information related to thread work, closed by default.
        /// 是否打印和线程工作相关的信息，默认关闭
        /// </summary>
        public bool WriteConsole = false;
        /// <summary>
        /// Maximum number of threads, if not specified or specified as 0, it will be automatically adjusted according to the number of CPU cores in the system.
        /// 最大线程数，若不指定或指定为0则会根据系统CPU核心数自动调整
        /// </summary>
        public int ThreadLimit = 0;
        /// <summary>
        /// The sleep time of the startup thread, which affects the interval of starting a new thread each time, defaults to 10ms.
        /// 启动线程的睡眠时间，影响每次启动新线程的间隔，默认10ms
        /// </summary>
        public int SleepTime = 10;
        /// <summary>
        /// The survival time of the entire MTScaffold object, beyond this time will stop all threads, in seconds, the default value is -1 that does not open.
        /// 整个MTScaffold对象的存活时间，超出这个时间将停止所有线程，单位秒，默认值为-1即不开启
        /// </summary>
        public int TTL = -1;

        /// <summary>
        /// Thread counter, used to determine whether a new thread can be started.
        /// 线程计数器，用于判断是否可以启动新线程
        /// </summary>
        private long ThreadCount = 0;
        /// <summary>
        /// Thread counter of started threading, used to judge whether all tasks can be ended.
        /// 已启动线程计数器，用于判断是否可以结束全部任务
        /// </summary>
        public long Counter = 0;
        /// <summary>
        /// Stopwatch for TTL timing (replaces StartTime to fix time calculation bug).
        /// 用于TTL计时的秒表（替代StartTime以修复时间计算错误）
        /// </summary>
        private Stopwatch stopwatch = null;
        /// <summary>
        /// Store a list of all thread objects.
        /// 存储所有线程对象的List
        /// </summary>
        private List<Thread> ls_thread;
        /// <summary>
        /// Lock for thread-safe access to ls_thread.
        /// 用于线程安全访问 ls_thread 的锁
        /// </summary>
        private readonly object threadListLock = new object();
        /// <summary>
        /// Plan mode task counter (class-level field to fix SpinWait deadlock).
        /// 计划模式任务计数器（类级别字段以修复SpinWait死锁）
        /// </summary>
        private long PlanTaskCounter = 0;
        /// <summary>
        /// CancellationTokenSource for TTL task cancellation.
        /// 用于TTL任务取消的CancellationTokenSource
        /// </summary>
        private CancellationTokenSource cancellationTokenSource = null;
        /// <summary>
        /// TTL monitoring task.
        /// TTL 监控任务
        /// </summary>
        private Task ttlTask = null;
        /// <summary>
        /// Flag to track if the object has been disposed.
        /// 标记对象是否已被释放
        /// </summary>
        private bool isDisposed = false;
        /// <summary>
        /// Flag to track if Start() has been called.
        /// 标记是否已调用 Start()
        /// </summary>
        private bool isStarted = false;
        /// <summary>
        /// Lock for Start() method to prevent concurrent calls.
        /// 用于防止并发调用 Start() 的锁
        /// </summary>
        private readonly object startLock = new object();

        /// <summary>
        /// Gets whether the scaffold is currently running.
        /// 获取脚手架是否正在运行
        /// </summary>
        public bool IsRunning
        {
            get { return Interlocked.Read(ref ThreadCount) > 0; }
        }

        #endregion

        /// <summary>
        /// Actual working thread.
        /// 实际工作线程
        /// </summary>
        private void ThreadWorking()
        {
            if (TTL != -1)
            {
                stopwatch = Stopwatch.StartNew();
                lock (threadListLock)
                {
                    ls_thread = new List<Thread>();
                }
            }

            while (true)
            {
                long currentCounter = Interlocked.Read(ref Counter);
                long currentThreadCount = Interlocked.Read(ref ThreadCount);

                // Check if all work is done and all threads have finished
                if (currentCounter >= Workload && currentThreadCount == 0)
                    break;

                // If all work items are assigned, wait for threads to finish
                if (currentCounter >= Workload)
                {
                    Thread.Sleep(SleepTime);
                    continue;
                }

                // Check TTL timeout
                if (TTL != -1)
                    if (stopwatch.Elapsed.TotalSeconds >= TTL)
                        return;

                if (currentThreadCount < ThreadLimit)
                {
                    Thread thread = new Thread(() =>
                    {
                        if (WriteConsole)
                            LogOut($"Starting new Thread, Curr Thread Count:{Interlocked.Read(ref ThreadCount)}, " +
                                $"{Interlocked.Read(ref Counter) + 1} / {Workload}.");

                        try
                        {
                            Worker(Interlocked.Increment(ref Counter) - 1);
                        }
                        catch (ThreadInterruptedException)
                {
                            // Thread was interrupted by TTL timeout
                        }
                        catch (Exception ex)
                        {
                            if (WriteConsole)
                                LogOut($"Exception in worker thread: {ex.Message}");
                        }

                        Interlocked.Decrement(ref ThreadCount);
                    });

                    if (TTL != -1)
                    {
                        lock (threadListLock)
                        {
                            ls_thread?.Add(thread);
                        }
                    }

                    thread.IsBackground = true;
                    Interlocked.Increment(ref ThreadCount);
                    thread.Start();
                }

                Thread.Sleep(SleepTime);
            }

            Final?.Invoke();
        }

        /// <summary>
        /// Calling thread
        /// 调用线程
        /// </summary>
        private void CallThreadWorking()
        {
            if (InNewThread)
                Task.Run(new Action(() => { ThreadWorking(); }));
            else
                ThreadWorking();
        }

        /// <summary>
        /// Actual working thread in plan mode.
        /// 实际工作线程，计划模式
        /// </summary>
        private void ThreadWorkingInPlanMode(List<List<int>> plan)
        {
            PlanTaskCounter = 0;
            int planIndex = 0; // Track which plan segment to assign next

            if (TTL != -1)
            {
                stopwatch = Stopwatch.StartNew();
                lock (threadListLock)
                {
                    ls_thread = new List<Thread>();
                }
            }

            // Dynamically create threads as needed, similar to Normal Mode
            // 按需动态创建线程，类似普通模式
            while (true)
            {
                long currentPlanTaskCounter = Interlocked.Read(ref PlanTaskCounter);
                long currentThreadCount = Interlocked.Read(ref ThreadCount);

                // Check if all work is done and all threads have finished
                if (currentPlanTaskCounter >= Workload && currentThreadCount == 0)
                    break;

                // If all plan segments are assigned, wait for threads to finish
                if (planIndex >= ThreadLimit || planIndex >= plan.Count)
                {
                    Thread.Sleep(SleepTime);
                    continue;
                }

                // Check TTL timeout
                if (TTL != -1)
                    if (stopwatch.Elapsed.TotalSeconds >= TTL)
                        return;

                // Create new thread if under limit and there are plan segments to assign
                if (currentThreadCount < ThreadLimit && planIndex < plan.Count)
                {
                    // Get next plan segment (no lock needed as this is single-threaded scheduler)
                    int currentPlanIndex = planIndex;
                    List<int> indexArr = plan[planIndex];
                    planIndex++;

                    // Skip empty task lists
                    if (indexArr.Count == 0)
                        continue;

                    Debug.WriteLine($"PlanCounter: {currentPlanIndex}");

                    Thread thread = new Thread(() =>
                    {
                        if (WriteConsole)
                            LogOut($"Starting new Thread #{currentPlanIndex}, Curr Thread Count:{Interlocked.Read(ref ThreadCount)}, " +
                                $"Processing {indexArr.Count} tasks.");

                        try
                        {
                            // Execute all assigned tasks
                            foreach (int index in indexArr)
                            {
                                Worker(index);
                                Interlocked.Increment(ref PlanTaskCounter);
                            }
                        }
                        catch (ThreadInterruptedException)
                        {
                            // Thread was interrupted by TTL timeout
                        }
                        catch (Exception ex)
                        {
                            if (WriteConsole)
                                LogOut($"Exception in worker thread: {ex.Message}");
                        }

                        Interlocked.Decrement(ref ThreadCount);
                    });

                    if (TTL != -1)
                    {
                        lock (threadListLock)
                        {
                            ls_thread?.Add(thread);
                        }
                    }

                    thread.IsBackground = true;
                    Interlocked.Increment(ref ThreadCount);
                    thread.Start();
                }

                Thread.Sleep(SleepTime);
            }

            Final?.Invoke();
        }

        /// <summary>
        /// Calling thread in Plan mode
        /// 调用计划模式的线程
        /// </summary>
        private void CallPlanThreadWorking()
        {
            var plan = GetPlanArr(Workload);
            if (InNewThread)
                Task.Run(new Action(() => { ThreadWorkingInPlanMode(plan); }));
            else
                ThreadWorkingInPlanMode(plan);
        }

        /// <summary>
        /// 调用线程，启动所有的多线程工作
        /// </summary>
        public void Start()
        {
            lock (startLock)
            {
                if (isDisposed)
                    throw new ObjectDisposedException("MTScaffold", "Cannot start a disposed MTScaffold instance.");

                if (isStarted)
                    throw new InvalidOperationException("MTScaffold has already been started. Create a new instance to run again.");

                if (Worker == null)
                    throw new ArgumentNullException("Worker", "Worker delegate cannot be null.");

                if (Workload <= 0)
                    throw new ArgumentException("Workload must be greater than 0.", "Workload");

                if (ThreadLimit < 0 || ThreadLimit > 1000)
                    throw new ArgumentOutOfRangeException("ThreadLimit", "ThreadLimit must be between 0 and 1000.");

                if (SleepTime < 0)
                    throw new ArgumentOutOfRangeException("SleepTime", "SleepTime must be non-negative.");

                if (TTL != -1 && TTL <= 0)
                    throw new ArgumentOutOfRangeException("TTL", "TTL must be -1 (disabled) or greater than 0.");

                isStarted = true;

                if (TTL != -1)
                {
                    cancellationTokenSource = new CancellationTokenSource();
                    ttlTask = Task.Run(() =>
                    {
                        try
                        {
                            Task.Delay(TTL * 1000, cancellationTokenSource.Token).Wait();

                            List<Thread> threadsToInterrupt = null;
                            lock (threadListLock)
                            {
                                if (ls_thread != null)
                                    threadsToInterrupt = new List<Thread>(ls_thread);
                            }

                            if (threadsToInterrupt != null)
                            {
                                foreach (var t in threadsToInterrupt)
                                {
                                    try
                                    {
                                        if (t.IsAlive)
                                            t.Interrupt();
                                    }
                                    catch
                                    {
                                        // Ignore exceptions during interrupt
                                    }
                                }
                            }
                        }
                        catch (OperationCanceledException)
                        {
                            // TTL task was cancelled during disposal
                        }
                    }, cancellationTokenSource.Token);
                }

                if (ThreadLimit == 0)
                    ThreadLimit = Environment.ProcessorCount;

                if (!IsPlanningMode)
                    CallThreadWorking();
                else
                    CallPlanThreadWorking();
            }
        }

        /// <summary>
        /// Output log
        /// 输出LOG
        /// </summary>
        /// <param name="str">log string</param>
        private void LogOut(string str)
        {
            var time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            Console.WriteLine($@"{time} || {str}");
        }

        /// <summary>
        /// Get arr of task index.
        /// 获取包含任务索引的计划数组
        /// </summary>
        /// <param name="num"></param>
        /// <returns></returns>
        private List<List<int>> GetPlanArr(int num)
        {
            var list = new List<List<int>>();
            int avgTasksPerThread = (num + ThreadLimit - 1) / ThreadLimit; // Ceiling division

            for (int i = 0; i < ThreadLimit; i++)
                list.Add(new List<int>(avgTasksPerThread));

            var index = -1;
            for (int i = 0; i < num; i++)
            {
                if (++index >= ThreadLimit)
                    index = 0;

                var ls = list[index];
                ls.Add(i);
            }
            return list;
        }

        /// <summary>
        /// Disposes the MTScaffold instance and releases resources.
        /// 释放MTScaffold实例并释放资源
        /// </summary>
        public void Dispose()
        {
            if (isDisposed)
                return;

            isDisposed = true;

            // Cancel TTL task if running
            if (cancellationTokenSource != null)
            {
                cancellationTokenSource.Cancel();
                cancellationTokenSource.Dispose();
                cancellationTokenSource = null;
            }

            // Wait for TTL task to complete
            if (ttlTask != null)
            {
                try
                {
                    ttlTask.Wait(1000); // Wait up to 1 second
                }
                catch
                {
                    // Ignore exceptions during cleanup
                }
                ttlTask = null;
            }

            // Interrupt all threads
            lock (threadListLock)
            {
                if (ls_thread != null)
                {
                    foreach (var thread in ls_thread)
                    {
                        try
                        {
                            if (thread.IsAlive)
                                thread.Interrupt();
                        }
                        catch
                        {
                            // Ignore exceptions during cleanup
                        }
                    }
                    ls_thread.Clear();
                    ls_thread = null;
                }
            }

            // Stop stopwatch
            if (stopwatch != null)
            {
                stopwatch.Stop();
                stopwatch = null;
            }
        }
    }
}
