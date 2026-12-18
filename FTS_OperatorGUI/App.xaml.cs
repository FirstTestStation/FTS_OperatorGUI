using FTS_OperatorGUI.Models;
using FTS_OperatorGUI.Services;
using MaterialDesignThemes.Wpf;
using OpenTap;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Collections;

namespace FTS_OperatorGUI
{
    public partial class App : Application
    {
        internal static EarlyLogListener? EarlyLogListener { get; private set; }

        static App()
        {
            // Must be registered before App.xaml loads its resource dictionaries
            // (MaterialDesign, Emoji.Wpf, ...), so it cannot wait for OnStartup
            AppDomain.CurrentDomain.AssemblyResolve += ResolveFromPackageFolder;
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            // 0. Let OpenTAP's parallel Open() calls start immediately instead of waiting for thread injection
            ThreadPool.GetMinThreads(out int worker, out int io);
            ThreadPool.SetMinThreads(Math.Max(worker, 32), Math.Max(io, 32));

            // 1. Fix OpenTAP Environment BEFORE any OpenTAP classes are touched
            InitializeOpenTapEnvironment();

            // 2. NOW it is safe to initialize OpenTAP listeners and UI
            try
            {
                EarlyLogListener = new EarlyLogListener();
                OpenTap.Log.AddListener(EarlyLogListener);
                OpenTap.UserInput.SetInterface(new WpfUserInput());
            }
            catch (Exception ex)
            {
                // Log to a file if the OpenTAP log fails
                File.AppendAllText("critical_error.log", $"{DateTime.Now}: {ex}\n");
            }

            // 3. Start the plugin search in the background (below-normal priority) while the UI loads
            _ = TestPlanModel.EnsurePluginsSearched();

            // 4. Apply theme and launch
            ApplySavedTheme(Settings.Default.IsDarkTheme);

            base.OnStartup(e);
            var mainWindow = new MainWindow();
            mainWindow.Show();
        }

        private static void InitializeOpenTapEnvironment()
        {
            try
            {
                // Use AppContext.BaseDirectory - it's never null in .NET 9
                string openTapDir = AppContext.BaseDirectory;

                // Sync the process environment
                Directory.SetCurrentDirectory(openTapDir);
                Environment.SetEnvironmentVariable("OPENTAP_HOME", openTapDir);
                Environment.SetEnvironmentVariable("TAP_PATH", openTapDir);
                Environment.SetEnvironmentVariable("OPENTAP_INIT_DIRECTORY", openTapDir);

                System.Diagnostics.Debug.WriteLine($"TAP_PATH: {openTapDir}");

                // CRITICAL FIX: Manually inject valid paths into OpenTAP's PluginManager
                // This prevents the "Value cannot be null (Parameter 'path')" error in AssemblyFinder
                var pluginManagerType = typeof(ComponentSettings).Assembly.GetType("OpenTap.PluginManager");
                if (pluginManagerType != null)
                {
                    var searchDirsProp = pluginManagerType.GetProperty("DirectoriesToSearch",
                        BindingFlags.Public | BindingFlags.Static);

                    if (searchDirsProp?.GetValue(null) is IList directories)
                    {
                        // Remove any null/invalid entries the engine might have guessed
                        directories.Clear();

                        // Add explicitly valid paths
                        directories.Add(openTapDir);

                        string pkgPath = Path.Combine(openTapDir, "Packages", "FTS_OperatorGUI");
                        if (Directory.Exists(pkgPath))
                        {
                            directories.Add(pkgPath);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Fallback debug if initialization fails
                System.Diagnostics.Debug.WriteLine($"OpenTAP Pre-init Failure: {ex.Message}");
            }
        }

        private static Assembly? ResolveFromPackageFolder(object? sender, ResolveEventArgs args)
        {
            string assemblyName = new AssemblyName(args.Name).Name ?? string.Empty;

            // OpenTap comes from the OpenTAP installation, never from the package folder
            if (assemblyName.StartsWith("OpenTap", StringComparison.OrdinalIgnoreCase))
                return null;

            // Only called when the assembly is not already loaded, so no need to check for duplicates
            string path = Path.Combine(AppContext.BaseDirectory, "Packages", "FTS_OperatorGUI", assemblyName + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        }

        private static void ApplySavedTheme(bool isDarkTheme)
        {
            try
            {
                var paletteHelper = new PaletteHelper();
                var theme = paletteHelper.GetTheme();
                theme.SetBaseTheme(isDarkTheme ? BaseTheme.Dark : BaseTheme.Light);
                paletteHelper.SetTheme(theme);
            }
            catch { /* Resolver will catch this if DLL is in subfolder */ }
        }

        internal static void StopEarlyLogging()
        {
            if (EarlyLogListener != null)
            {
                OpenTap.Log.RemoveListener(EarlyLogListener);
                EarlyLogListener = null;
            }
        }
    }
}