namespace NativeText;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp() => MauiApp.CreateBuilder()
        .UseMauiApp<ReaderApp>()
        .ConfigureMauiHandlers(handlers => handlers.AddHandler<PassageView, PassageHandler>())
        .Build();
}

internal sealed class ReaderApp : Application
{
    protected override Window CreateWindow(IActivationState? activationState) => new(new ReaderPage());
}
