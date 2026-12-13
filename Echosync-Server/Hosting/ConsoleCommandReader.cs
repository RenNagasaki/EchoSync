namespace Echosync.Server.Hosting;

public interface IConsoleInput
{
    // Returns null once the input is closed.
    string? ReadLine();
}

public sealed class TextReaderConsoleInput(TextReader reader) : IConsoleInput
{
    public string? ReadLine() => reader.ReadLine();
}

public interface IConsoleCommandReader
{
    void Run(CancellationToken cancellationToken);
}

public sealed class ConsoleCommandReader(IConsoleInput input, IConsoleCommandHandler handler) : IConsoleCommandReader
{
    public void Run(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && input.ReadLine() is { } line)
        {
            if (!string.IsNullOrWhiteSpace(line))
                handler.Execute(line);
        }
    }
}
