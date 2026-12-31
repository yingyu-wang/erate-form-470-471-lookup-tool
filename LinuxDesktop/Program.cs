using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using ERateLookup.MacDesktop;
using ERateLookup.Core;
using Avalonia.Media.Imaging;

namespace ERateLookup.LinuxDesktop;

internal static class Program
{
    internal static bool SmokeTest;
    internal static bool PortfolioSmoke;
    internal static bool ProviderSmoke;
    [STAThread]
    public static int Main(string[] args)
    {
        PortfolioSmoke = args.Contains("--smoke-portfolio", StringComparer.Ordinal);
        ProviderSmoke = args.Contains("--smoke-provider", StringComparer.Ordinal);
        SmokeTest = ProviderSmoke || PortfolioSmoke || args.Contains("--smoke-test", StringComparer.Ordinal);
        return AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace().StartWithClassicDesktopLifetime(args);
    }
}
public sealed class App : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        Styles.Add(new StyleInclude(new Uri("avares://ERateLookup/"))
        { Source = new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml") });
    }
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Window window;
            if (Program.PortfolioSmoke || Program.ProviderSmoke)
            {
                var folder = Path.Combine(Path.GetTempPath(), "ERatePortfolioSmoke-" + Guid.NewGuid().ToString("N"));
                var http = new HttpClient(); var directory = new CaliforniaDirectory(http, folder); directory.LoadSeedIfEmpty();
                var client = new UsacClient(http, folder);
                window = Program.ProviderSmoke
                    ? new ProviderWindow(new PortfolioSession(client, new PortfolioStore(folder)))
                    : new PortfolioWindow(client, folder, directory, new FilingWindow(http, folder));
                window.Closed += (_, _) => { client.Dispose(); http.Dispose(); Directory.Delete(folder, true); };
            }
            else window = new MainWindow(refreshOnOpen: !Program.SmokeTest);
            using var icon = typeof(App).Assembly.GetManifestResourceStream("ERateLookup.png");
            if (icon is not null) window.Icon = new WindowIcon(icon);
            desktop.MainWindow = window;
            if (Program.SmokeTest)
                window.Opened += (_, _) => DispatcherTimer.RunOnce(() =>
                {
                    if (window.Content is null || window.Bounds.Width <= 0 || !window.IsVisible)
                        desktop.Shutdown(1);
                    else
                    {
                        if (Program.PortfolioSmoke || Program.ProviderSmoke)
                        {
                            using var bitmap = new RenderTargetBitmap(new PixelSize((int)window.Bounds.Width, (int)window.Bounds.Height));
                            bitmap.Render(window); bitmap.Save(Program.ProviderSmoke ? "provider-smoke.png" : "portfolio-smoke.png");
                        }
                        Console.WriteLine("Linux Avalonia window launch passed.");
                        desktop.Shutdown(0);
                    }
                }, TimeSpan.FromSeconds(2));
        }
        base.OnFrameworkInitializationCompleted();
    }
}
