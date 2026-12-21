using Microsoft.Extensions.DependencyInjection;
using Reader.Application;
using Reader.Packages;
using Reader.Storage;

namespace Reader.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder().UseMauiApp<ReaderApp>()
            .ConfigureMauiHandlers(handlers => handlers.AddHandler<PassageView, PassageHandler>());
        builder.Services.AddSingleton(_ => new ReadpackStore(Path.Combine(DataRoot(), "books")));
        builder.Services.AddSingleton<Func<IProfileStore>>(_ => () =>
        {
            var directory = DataRoot();
            Directory.CreateDirectory(directory);
            return new SqliteProfileStore(Path.Combine(directory, "profile.sqlite3"));
        });
        builder.Services.AddTransient<ReaderViewModel>();
        return builder.Build();
    }

    private static string DataRoot()
    {
        var root = FileSystem.AppDataDirectory;
#if DEBUG
        if (Environment.GetEnvironmentVariable("LANGUAGE_READER_SMOKE") == "1")
            root = Path.Combine(root, "smoke");
#endif
        return root;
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
