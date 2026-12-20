namespace Echosync.Core;

public interface ICoreLog
{
    void Debug(string method, string message);

    void Info(string method, string message);

    void Warning(string method, string message);

    void Error(string method, string message);
}
