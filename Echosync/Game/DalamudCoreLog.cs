using Echosync.Core;
using Echotools.Logging.DataClasses;
using Echotools.Logging.Enums;
using Echotools.Logging.Services;

namespace Echosync.Game;

public sealed class DalamudCoreLog : ICoreLog
{
    private readonly ILogService _log;
    private readonly EchoEventId _eventId = new(0, TextSource.Sync);

    public DalamudCoreLog(ILogService log)
    {
        _log = log;
    }

    public void Debug(string method, string message) => _log.Debug(method, message, _eventId);

    public void Info(string method, string message) => _log.Info(method, message, _eventId);

    public void Warning(string method, string message) => _log.Warning(method, message, _eventId);

    public void Error(string method, string message) => _log.Error(method, message, _eventId);
}
