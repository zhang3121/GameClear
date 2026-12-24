// Harmless sleeper used only by GameClear's automated integration test.
namespace GameClear.DummyGame;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Thread.Sleep(Timeout.Infinite);
    }
}
