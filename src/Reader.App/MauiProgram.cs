using Microsoft.Extensions.DependencyInjection;
using Reader.Packages;

namespace Reader.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder().UseMauiApp<ReaderApp>()
            .ConfigureMauiHandlers(handlers => handlers.AddHandler<PassageView, PassageHandler>());
        builder.Services.AddSingleton(_ => new ReadpackStore(Path.Combine(FileSystem.AppDataDirectory, "books")));
        builder.Services.AddTransient<ReaderViewModel>();
        return builder.Build();
    }
}

internal sealed class ReaderApp(IServiceProvider services) : Microsoft.Maui.Controls.Application
{
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var model = services.GetRequiredService<ReaderViewModel>();
        var page = new ReaderPage(model);
        var window = new Window(page) { Title = "Language Reader" };
        window.Deactivated += (_, _) => model.Suspend();
        window.Stopped += (_, _) => model.Suspend();
        window.Destroying += (_, _) => model.Dispose();
        return window;
    }
}
