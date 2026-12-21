using System.Runtime.CompilerServices;
using Echosync.Core.Identity.Cutscene;
using Echosync.Core.Tests.Sync;

namespace Echosync.Core.Tests.Identity.Cutscene;

public class CutsceneTextIndexHolderTests
{
    private readonly RecordingLog log = new();
    private readonly TaskCompletionSource<ICutsceneTextIndex> build = new(TaskCreationOptions.None);

    [Fact]
    public void Pending_HasNoIndexAndLogsNothing()
    {
        using var holder = new CutsceneTextIndexHolder(build.Task, log);

        Assert.Null(holder.Current);
        Assert.Empty(log.Lines);
    }

    [Fact]
    public void Completed_ExposesIndexAndLogsEntryCountOnce()
    {
        using var holder = new CutsceneTextIndexHolder(build.Task, log);
        var index = new FakeCutsceneTextIndex { EntryCount = 41234 };

        build.SetResult(index);

        Assert.Same(index, holder.Current);
        Assert.Equal(["INFO OnBuildCompleted: cutscene text index ready, 41234 entries"], log.Lines);
    }

    [Fact]
    public void Faulted_HasNoIndexAndLogsBaseExceptionMessageOnce()
    {
        using var holder = new CutsceneTextIndexHolder(build.Task, log);

        build.SetException(new InvalidDataException("sheet CutsceneText missing"));

        Assert.Null(holder.Current);
        Assert.Equal(["ERROR OnBuildCompleted: cutscene text index build failed: sheet CutsceneText missing"], log.Lines);
    }

    [Fact]
    public void Cancelled_HasNoIndexAndLogsInfoOnce()
    {
        using var holder = new CutsceneTextIndexHolder(build.Task, log);

        build.SetCanceled();

        Assert.Null(holder.Current);
        Assert.Equal(["INFO OnBuildCompleted: cutscene text index build cancelled"], log.Lines);
    }

    [Fact]
    public void AfterDispose_LaterCompletionLogsNothing()
    {
        var holder = new CutsceneTextIndexHolder(build.Task, log);
        holder.Dispose();

        build.SetResult(new FakeCutsceneTextIndex { EntryCount = 3 });

        Assert.Empty(log.Lines);
    }

    [Fact]
    public void AfterDispose_LaterFaultLogsNothing()
    {
        var holder = new CutsceneTextIndexHolder(build.Task, log);
        holder.Dispose();

        build.SetException(new InvalidDataException("late failure"));

        Assert.Empty(log.Lines);
    }

    [Fact]
    public void FaultedBuild_ExceptionIsObservedEvenAfterDispose() =>
        Assert.Empty(UnobservedAfter(FaultDisposedHolder));

    [Fact]
    public void ThrowingLog_LeavesNoUnobservedContinuationFault() =>
        Assert.Empty(UnobservedAfter(CompleteWithThrowingLog));

    private static List<string> UnobservedAfter(Action<string> scenario)
    {
        var marker = $"unobserved-{Guid.NewGuid():N}";
        var unobserved = new List<string>();
        EventHandler<UnobservedTaskExceptionEventArgs> handler = (_, e) =>
        {
            if (e.Exception.Flatten().InnerExceptions.Any(x => x.Message == marker))
                lock (unobserved)
                    unobserved.Add(marker);
        };
        TaskScheduler.UnobservedTaskException += handler;
        try
        {
            scenario(marker);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= handler;
        }

        lock (unobserved)
            return unobserved.ToList();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void FaultDisposedHolder(string message)
    {
        var source = new TaskCompletionSource<ICutsceneTextIndex>(TaskCreationOptions.None);
        var holder = new CutsceneTextIndexHolder(source.Task, new RecordingLog());
        holder.Dispose();
        source.SetException(new InvalidDataException(message));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CompleteWithThrowingLog(string message)
    {
        var source = new TaskCompletionSource<ICutsceneTextIndex>(TaskCreationOptions.None);
        _ = new CutsceneTextIndexHolder(source.Task, new ThrowingLog(message));
        source.SetResult(new FakeCutsceneTextIndex { EntryCount = 1 });
    }

    private sealed class ThrowingLog(string message) : ICoreLog
    {
        public void Debug(string method, string text) => throw new IOException(message);

        public void Info(string method, string text) => throw new IOException(message);

        public void Warning(string method, string text) => throw new IOException(message);

        public void Error(string method, string text) => throw new IOException(message);
    }
}
