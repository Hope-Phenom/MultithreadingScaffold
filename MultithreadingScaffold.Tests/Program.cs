using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using MultithreadingScaffold;

namespace MultithreadingScaffold.Tests
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("=".PadRight(80, '='));
            Console.WriteLine("MultithreadingScaffold Comprehensive Test Suite");
            Console.WriteLine("=".PadRight(80, '='));
            Console.WriteLine();

            var tests = new List<TestCase>
            {
                new TestCase("1. Basic Normal Mode", Test_BasicNormalMode),
                new TestCase("2. Basic Plan Mode", Test_BasicPlanMode),
                new TestCase("3. Large Workload Normal Mode", Test_LargeWorkloadNormalMode),
                new TestCase("4. Large Workload Plan Mode", Test_LargeWorkloadPlanMode),
                new TestCase("5. Thread Safety Test", Test_ThreadSafety),
                new TestCase("6. Exception Handling", Test_ExceptionHandling),
                new TestCase("7. TTL Timeout Test", Test_TTLTimeout),
                new TestCase("8. Dispose Pattern Test", Test_DisposePattern),
                new TestCase("9. Multiple Start Prevention", Test_MultipleStartPrevention),
                new TestCase("10. Empty Workload Test", Test_EmptyWorkload),
                new TestCase("11. Single Task Test", Test_SingleTask),
                new TestCase("12. Thread Limit Test", Test_ThreadLimit),
                new TestCase("13. Non-Blocking Mode Test", Test_NonBlockingMode),
                new TestCase("14. Final Callback Test", Test_FinalCallback),
                new TestCase("15. IsRunning Property Test", Test_IsRunningProperty),
                new TestCase("16. Workload Less Than ThreadLimit", Test_WorkloadLessThanThreadLimit),
                new TestCase("17. Concurrent Data Processing", Test_ConcurrentDataProcessing),
                new TestCase("18. Performance Comparison", Test_PerformanceComparison),
                new TestCase("19. Stress Test", Test_StressTest),
                new TestCase("20. Edge Cases", Test_EdgeCases)
            };

            int passed = 0;
            int failed = 0;

            foreach (var test in tests)
            {
                Console.WriteLine($"\n[TEST] {test.Name}");
                Console.WriteLine("-".PadRight(80, '-'));

                try
                {
                    var sw = Stopwatch.StartNew();
                    test.Action();
                    sw.Stop();

                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"✓ PASSED ({sw.ElapsedMilliseconds}ms)");
                    Console.ResetColor();
                    passed++;
                }
                catch (Exception ex)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"✗ FAILED: {ex.Message}");
                    Console.WriteLine($"  Stack: {ex.StackTrace}");
                    Console.ResetColor();
                    failed++;
                }
            }

            Console.WriteLine("\n" + "=".PadRight(80, '='));
            Console.WriteLine($"Test Results: {passed} passed, {failed} failed out of {tests.Count} total");
            Console.WriteLine("=".PadRight(80, '='));

            if (failed == 0)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("\n🎉 All tests passed!");
                Console.ResetColor();
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"\n⚠ {failed} test(s) failed");
                Console.ResetColor();
            }

            Console.WriteLine("\nPress any key to exit...");
            Console.ReadKey();
        }

        #region Test Cases

        static void Test_BasicNormalMode()
        {
            var results = new List<int>();
            var lockObj = new object();

            using (var scaffold = new MTScaffold())
            {
                scaffold.Workload = 10;
                scaffold.ThreadLimit = 4;
                scaffold.Worker = (i) =>
                {
                    lock (lockObj)
                    {
                        results.Add((int)i);
                    }
                    Thread.Sleep(10);
                };

                scaffold.Start();
            }

            Assert(results.Count == 10, $"Expected 10 results, got {results.Count}");
            Console.WriteLine($"  Processed {results.Count} tasks");
        }

        static void Test_BasicPlanMode()
        {
            var results = new List<int>();
            var lockObj = new object();

            using (var scaffold = new MTScaffold())
            {
                scaffold.IsPlanningMode = true;
                scaffold.Workload = 10;
                scaffold.ThreadLimit = 4;
                scaffold.Worker = (i) =>
                {
                    lock (lockObj)
                    {
                        results.Add((int)i);
                    }
                    Thread.Sleep(10);
                };

                scaffold.Start();
            }

            Assert(results.Count == 10, $"Expected 10 results, got {results.Count}");
            Console.WriteLine($"  Processed {results.Count} tasks in Plan Mode");
        }

        static void Test_LargeWorkloadNormalMode()
        {
            int completed = 0;

            using (var scaffold = new MTScaffold())
            {
                scaffold.Workload = 1000;
                scaffold.ThreadLimit = 8;
                scaffold.Worker = (i) =>
                {
                    Interlocked.Increment(ref completed);
                };

                scaffold.Start();
            }

            Assert(completed == 1000, $"Expected 1000 completed, got {completed}");
            Console.WriteLine($"  Completed {completed} tasks");
        }

        static void Test_LargeWorkloadPlanMode()
        {
            int completed = 0;

            using (var scaffold = new MTScaffold())
            {
                scaffold.IsPlanningMode = true;
                scaffold.Workload = 1000;
                scaffold.ThreadLimit = 8;
                scaffold.Worker = (i) =>
                {
                    Interlocked.Increment(ref completed);
                };

                scaffold.Start();
            }

            Assert(completed == 1000, $"Expected 1000 completed, got {completed}");
            Console.WriteLine($"  Completed {completed} tasks in Plan Mode");
        }

        static void Test_ThreadSafety()
        {
            int counter = 0;
            var results = new int[1000];

            using (var scaffold = new MTScaffold())
            {
                scaffold.Workload = 1000;
                scaffold.ThreadLimit = 10;
                scaffold.Worker = (i) =>
                {
                    int value = Interlocked.Increment(ref counter);
                    results[i] = value;
                };

                scaffold.Start();
            }

            Assert(counter == 1000, $"Counter should be 1000, got {counter}");
            Assert(results.All(r => r > 0), "All results should be positive");
            Console.WriteLine($"  Thread-safe counter: {counter}");
        }

        static void Test_ExceptionHandling()
        {
            int completed = 0;
            int exceptions = 0;

            using (var scaffold = new MTScaffold())
            {
                scaffold.Workload = 20;
                scaffold.ThreadLimit = 4;
                scaffold.WriteConsole = false; // Suppress error logs for this test
                scaffold.Worker = (i) =>
                {
                    if (i % 3 == 0)
                    {
                        Interlocked.Increment(ref exceptions);
                        throw new Exception($"Intentional exception for task {i}");
                    }
                    Interlocked.Increment(ref completed);
                };

                scaffold.Start();
            }

            Console.WriteLine($"  Completed: {completed}, Exceptions: {exceptions}");
            Assert(completed + exceptions == 20, "All tasks should be attempted");
        }

        static void Test_TTLTimeout()
        {
            int completed = 0;
            var sw = Stopwatch.StartNew();

            using (var scaffold = new MTScaffold())
            {
                scaffold.Workload = 100;
                scaffold.ThreadLimit = 4;
                scaffold.TTL = 1; // 1 second timeout
                scaffold.Worker = (i) =>
                {
                    Thread.Sleep(50); // Each task takes 50ms
                    Interlocked.Increment(ref completed);
                };

                scaffold.Start();
            }

            sw.Stop();

            Console.WriteLine($"  Completed {completed}/100 tasks before timeout");
            Console.WriteLine($"  Elapsed: {sw.ElapsedMilliseconds}ms");
            Assert(completed < 100, "Should not complete all tasks due to TTL");
            Assert(sw.ElapsedMilliseconds >= 1000 && sw.ElapsedMilliseconds < 2000,
                "Should timeout around 1 second");
        }

        static void Test_DisposePattern()
        {
            var scaffold = new MTScaffold();
            scaffold.Workload = 10;
            scaffold.ThreadLimit = 2;
            scaffold.Worker = (i) => Thread.Sleep(10);

            scaffold.Dispose();

            try
            {
                scaffold.Start();
                throw new Exception("Should not be able to start after dispose");
            }
            catch (ObjectDisposedException)
            {
                Console.WriteLine("  Correctly prevented start after dispose");
            }

            // Multiple dispose should be safe
            scaffold.Dispose();
            scaffold.Dispose();
            Console.WriteLine("  Multiple dispose calls handled safely");
        }

        static void Test_MultipleStartPrevention()
        {
            using (var scaffold = new MTScaffold())
            {
                scaffold.Workload = 5;
                scaffold.InNewThread = true;
                scaffold.Worker = (i) => Thread.Sleep(100);

                scaffold.Start();
                Thread.Sleep(50); // Let it start

                try
                {
                    scaffold.Start();
                    throw new Exception("Should not allow multiple Start() calls");
                }
                catch (InvalidOperationException ex)
                {
                    Console.WriteLine($"  Correctly prevented multiple starts: {ex.Message}");
                }

                Thread.Sleep(600); // Wait for completion
            }
        }

        static void Test_EmptyWorkload()
        {
            try
            {
                using (var scaffold = new MTScaffold())
                {
                    scaffold.Workload = 0;
                    scaffold.Worker = (i) => { };
                    scaffold.Start();
                }
                throw new Exception("Should not allow zero workload");
            }
            catch (ArgumentException ex)
            {
                Console.WriteLine($"  Correctly rejected zero workload: {ex.Message}");
            }
        }

        static void Test_SingleTask()
        {
            int executed = 0;

            using (var scaffold = new MTScaffold())
            {
                scaffold.Workload = 1;
                scaffold.Worker = (i) =>
                {
                    Assert(i == 0, "Single task should have index 0");
                    Interlocked.Increment(ref executed);
                };

                scaffold.Start();
            }

            Assert(executed == 1, "Single task should execute exactly once");
            Console.WriteLine("  Single task executed correctly");
        }

        static void Test_ThreadLimit()
        {
            int maxConcurrent = 0;
            int currentConcurrent = 0;
            var lockObj = new object();

            using (var scaffold = new MTScaffold())
            {
                scaffold.Workload = 50;
                scaffold.ThreadLimit = 5;
                scaffold.Worker = (i) =>
                {
                    lock (lockObj)
                    {
                        currentConcurrent++;
                        if (currentConcurrent > maxConcurrent)
                            maxConcurrent = currentConcurrent;
                    }

                    Thread.Sleep(20);

                    lock (lockObj)
                    {
                        currentConcurrent--;
                    }
                };

                scaffold.Start();
            }

            Console.WriteLine($"  Max concurrent threads: {maxConcurrent}");
            Assert(maxConcurrent <= 5, $"Should not exceed ThreadLimit of 5, got {maxConcurrent}");
        }

        static void Test_NonBlockingMode()
        {
            int completed = 0;

            var scaffold = new MTScaffold();
            scaffold.InNewThread = true;
            scaffold.Workload = 20;
            scaffold.ThreadLimit = 4;
            scaffold.Worker = (i) =>
            {
                Thread.Sleep(50);
                Interlocked.Increment(ref completed);
            };

            scaffold.Start(); // Should return immediately

            Console.WriteLine("  Start() returned immediately (non-blocking)");

            // Check IsRunning
            Thread.Sleep(100);
            bool wasRunning = scaffold.IsRunning;
            Console.WriteLine($"  IsRunning during execution: {wasRunning}");

            // Wait for completion
            while (scaffold.IsRunning)
            {
                Thread.Sleep(100);
            }

            Assert(completed == 20, $"Expected 20 completed, got {completed}");
            Assert(!scaffold.IsRunning, "IsRunning should be false after completion");
            Console.WriteLine($"  Completed {completed} tasks in background");

            scaffold.Dispose();
        }

        static void Test_FinalCallback()
        {
            bool finalCalled = false;
            int tasksCompleted = 0;

            using (var scaffold = new MTScaffold())
            {
                scaffold.Workload = 10;
                scaffold.Worker = (i) =>
                {
                    Interlocked.Increment(ref tasksCompleted);
                };
                scaffold.Final = () =>
                {
                    finalCalled = true;
                    Console.WriteLine($"  Final callback invoked after {tasksCompleted} tasks");
                };

                scaffold.Start();
            }

            Assert(finalCalled, "Final callback should be invoked");
            Assert(tasksCompleted == 10, "All tasks should complete before Final");
        }

        static void Test_IsRunningProperty()
        {
            var scaffold = new MTScaffold();
            scaffold.InNewThread = true;
            scaffold.Workload = 10;
            scaffold.Worker = (i) => Thread.Sleep(100);

            Assert(!scaffold.IsRunning, "IsRunning should be false before start");

            scaffold.Start();
            Thread.Sleep(50);

            Assert(scaffold.IsRunning, "IsRunning should be true during execution");

            while (scaffold.IsRunning)
            {
                Thread.Sleep(50);
            }

            Assert(!scaffold.IsRunning, "IsRunning should be false after completion");
            Console.WriteLine("  IsRunning property works correctly");

            scaffold.Dispose();
        }

        static void Test_WorkloadLessThanThreadLimit()
        {
            int completed = 0;

            using (var scaffold = new MTScaffold())
            {
                scaffold.IsPlanningMode = true;
                scaffold.Workload = 3;
                scaffold.ThreadLimit = 10; // More threads than tasks
                scaffold.Worker = (i) =>
                {
                    Interlocked.Increment(ref completed);
                };

                scaffold.Start();
            }

            Assert(completed == 3, $"Expected 3 completed, got {completed}");
            Console.WriteLine($"  Handled workload < ThreadLimit correctly");
        }

        static void Test_ConcurrentDataProcessing()
        {
            var numbers = Enumerable.Range(1, 100).ToArray();
            var results = new int[100];

            using (var scaffold = new MTScaffold())
            {
                scaffold.IsPlanningMode = true;
                scaffold.Workload = numbers.Length;
                scaffold.ThreadLimit = Environment.ProcessorCount;
                scaffold.Worker = (i) =>
                {
                    results[i] = numbers[i] * numbers[i]; // Square each number
                };

                scaffold.Start();
            }

            // Verify all results
            for (int i = 0; i < numbers.Length; i++)
            {
                Assert(results[i] == numbers[i] * numbers[i],
                    $"Result mismatch at index {i}");
            }

            Console.WriteLine($"  Successfully processed {numbers.Length} items concurrently");
        }

        static void Test_PerformanceComparison()
        {
            const int workload = 1000;
            int completed = 0;

            // Normal Mode
            completed = 0;
            var sw1 = Stopwatch.StartNew();
            using (var scaffold = new MTScaffold())
            {
                scaffold.Workload = workload;
                scaffold.ThreadLimit = Environment.ProcessorCount;
                scaffold.Worker = (i) =>
                {
                    Interlocked.Increment(ref completed);
                    // Simulate light work
                    for (int j = 0; j < 1000; j++) { }
                };
                scaffold.Start();
            }
            sw1.Stop();

            // Plan Mode
            completed = 0;
            var sw2 = Stopwatch.StartNew();
            using (var scaffold = new MTScaffold())
            {
                scaffold.IsPlanningMode = true;
                scaffold.Workload = workload;
                scaffold.ThreadLimit = Environment.ProcessorCount;
                scaffold.Worker = (i) =>
                {
                    Interlocked.Increment(ref completed);
                    // Simulate light work
                    for (int j = 0; j < 1000; j++) { }
                };
                scaffold.Start();
            }
            sw2.Stop();

            Console.WriteLine($"  Normal Mode: {sw1.ElapsedMilliseconds}ms");
            Console.WriteLine($"  Plan Mode: {sw2.ElapsedMilliseconds}ms");
            Console.WriteLine($"  Speedup: {(double)sw1.ElapsedMilliseconds / sw2.ElapsedMilliseconds:F2}x");
        }

        static void Test_StressTest()
        {
            const int iterations = 5;
            const int workloadPerIteration = 500;
            int totalCompleted = 0;

            var sw = Stopwatch.StartNew();

            for (int iter = 0; iter < iterations; iter++)
            {
                using (var scaffold = new MTScaffold())
                {
                    scaffold.IsPlanningMode = iter % 2 == 0; // Alternate modes
                    scaffold.Workload = workloadPerIteration;
                    scaffold.ThreadLimit = 8;
                    scaffold.Worker = (i) =>
                    {
                        Interlocked.Increment(ref totalCompleted);
                        Thread.Sleep(1);
                    };

                    scaffold.Start();
                }
            }

            sw.Stop();

            Assert(totalCompleted == iterations * workloadPerIteration,
                $"Expected {iterations * workloadPerIteration}, got {totalCompleted}");
            Console.WriteLine($"  Completed {totalCompleted} tasks in {iterations} iterations");
            Console.WriteLine($"  Total time: {sw.ElapsedMilliseconds}ms");
            Console.WriteLine($"  Avg per iteration: {sw.ElapsedMilliseconds / iterations}ms");
        }

        static void Test_EdgeCases()
        {
            // Test 1: Very small SleepTime
            using (var scaffold = new MTScaffold())
            {
                scaffold.Workload = 10;
                scaffold.SleepTime = 0;
                scaffold.Worker = (i) => { };
                scaffold.Start();
            }
            Console.WriteLine("  ✓ SleepTime = 0 handled");

            // Test 2: ThreadLimit = 1 (sequential)
            int completed = 0;
            using (var scaffold = new MTScaffold())
            {
                scaffold.Workload = 10;
                scaffold.ThreadLimit = 1;
                scaffold.Worker = (i) => Interlocked.Increment(ref completed);
                scaffold.Start();
            }
            Assert(completed == 10, "Sequential execution should complete all tasks");
            Console.WriteLine("  ✓ ThreadLimit = 1 (sequential) handled");

            // Test 3: Large ThreadLimit
            completed = 0;
            using (var scaffold = new MTScaffold())
            {
                scaffold.Workload = 10;
                scaffold.ThreadLimit = 100; // Much larger than workload
                scaffold.Worker = (i) => Interlocked.Increment(ref completed);
                scaffold.Start();
            }
            Assert(completed == 10, "Large ThreadLimit should work");
            Console.WriteLine("  ✓ Large ThreadLimit handled");

            // Test 4: Null Worker validation
            try
            {
                using (var scaffold = new MTScaffold())
                {
                    scaffold.Workload = 10;
                    scaffold.Worker = null;
                    scaffold.Start();
                }
                throw new Exception("Should reject null Worker");
            }
            catch (ArgumentNullException)
            {
                Console.WriteLine("  ✓ Null Worker rejected");
            }
        }

        #endregion

        #region Helper Methods

        static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception($"Assertion failed: {message}");
            }
        }

        class TestCase
        {
            public string Name { get; set; }
            public Action Action { get; set; }

            public TestCase(string name, Action action)
            {
                Name = name;
                Action = action;
            }
        }

        #endregion
    }
}
