using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using WASHCBAR.App.ViewModels;
using WASHCBAR.App.Views;
using WASHCBAR.Application;
using WASHCBAR.Infrastructure;

namespace WASHCBAR.App;

public sealed partial class App : Avalonia.Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            ServiceProvider services = ConfigureServices();
            desktop.MainWindow = new MainWindow
            {
                DataContext = services.GetRequiredService<MainWindowViewModel>(),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static ServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();
        ApplicationOptions options = ApplicationConfiguration.Load(
            Path.Combine(AppContext.BaseDirectory, "appsettings.json"));
        var userSettingsStore = new UserSettingsStore();
        UserSettings userSettings = userSettingsStore.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        services.AddSingleton(options);
        services.AddSingleton<IUserSettingsStore>(userSettingsStore);
        services.AddSingleton(userSettings);
        services.AddSingleton<ISafeProcessRunner, SafeProcessRunner>();
        services.AddSingleton<IExecutableLocator, ExecutableLocator>();
        services.AddSingleton<IPlatformService, PlatformService>();
        services.AddSingleton<IAwsProfileSource, AwsProfileSource>();
        services.AddSingleton<IDiagnosticsExporter, DiagnosticsExporter>();
        services.AddSingleton<IEnvironmentWorkflow, EnvironmentWorkflow>();
        services.AddSingleton<IUserInteractionService, AvaloniaUserInteractionService>();
        services.AddTransient<MainWindowViewModel>();
        return services.BuildServiceProvider();
    }
}
