namespace Echosync.Core.Identity.Cutscene;

public sealed class CutsceneTextIndexHolder : ICutsceneTextIndexSource, IDisposable
{
    private readonly Task<ICutsceneTextIndex> build;
    private readonly ICoreLog log;
    private volatile bool disposed;

    public CutsceneTextIndexHolder(Task<ICutsceneTextIndex> build, ICoreLog log)
    {
        this.build = build;
        this.log = log;
        build.ContinueWith(
            OnBuildCompleted,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    public ICutsceneTextIndex? Current => build.IsCompletedSuccessfully ? build.Result : null;

    public void Dispose() => disposed = true;

    private void OnBuildCompleted(Task<ICutsceneTextIndex> completed)
    {
        try
        {
            var failure = completed.Exception?.GetBaseException().Message;
            if (disposed)
                return;

            if (completed.IsCompletedSuccessfully)
                log.Info(nameof(OnBuildCompleted), $"cutscene text index ready, {completed.Result.EntryCount} entries");
            else if (completed.IsFaulted)
                log.Error(nameof(OnBuildCompleted), $"cutscene text index build failed: {failure}");
            else
                log.Info(nameof(OnBuildCompleted), "cutscene text index build cancelled");
        }
        catch
        {
            // Runs on whichever thread completes the build; a throwing log sink must not fault it.
        }
    }
}
