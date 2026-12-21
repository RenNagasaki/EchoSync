namespace Echosync.Core.Identity.Cutscene;

public interface ICutsceneTextIndexSource
{
    ICutsceneTextIndex? Current { get; }
}
