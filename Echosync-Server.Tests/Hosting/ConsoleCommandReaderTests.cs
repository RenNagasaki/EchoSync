using Echosync.Server.Hosting;

namespace Echosync.Server.Tests.Hosting;

public class ConsoleCommandReaderTests
{
    private readonly RecordingHandler handler = new();

    [Fact]
    public void Run_WithClosedInput_ReturnsWithoutExecutingAnything()
    {
        var input = new CountingInput(TextReader.Null);

        new ConsoleCommandReader(input, handler).Run(CancellationToken.None);

        Assert.Empty(handler.Commands);
        Assert.Equal(1, input.Reads);
    }

    [Fact]
    public void Run_ExecutesEachNonBlankLine_AndStopsWhenTheInputEnds()
    {
        var input = new CountingInput(new StringReader("channels\n\n   \nbot room pw 250\n"));

        new ConsoleCommandReader(input, handler).Run(CancellationToken.None);

        Assert.Equal(["channels", "bot room pw 250"], handler.Commands);
        Assert.Equal(5, input.Reads);
    }

    [Fact]
    public void Run_WhenCancelled_DoesNotReadFurther()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var input = new CountingInput(new StringReader("channels\n"));

        new ConsoleCommandReader(input, handler).Run(cancellation.Token);

        Assert.Empty(handler.Commands);
        Assert.Equal(0, input.Reads);
    }

    private sealed class RecordingHandler : IConsoleCommandHandler
    {
        public List<string> Commands { get; } = [];

        public void Execute(string commandLine) => Commands.Add(commandLine);
    }

    private sealed class CountingInput(TextReader reader) : IConsoleInput
    {
        public int Reads { get; private set; }

        public string? ReadLine()
        {
            Reads++;
            return reader.ReadLine();
        }
    }
}
