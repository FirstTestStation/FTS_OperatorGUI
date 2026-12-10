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

        protected override void OnStartup(StartupEventArgs e)
        {
            // 0. Let OpenTAP's parallel Open() calls start immediately instead of waiting for thread injection
            ThreadPool.GetMinThreads(out int worker, out int io);
            ThreadPool.SetMinThreads(Math.Max(worker, 32), Math.Max(io, 32));

            // 1. Setup Assembly Resolver FIRST for WPF/MaterialDesign
            AppDomain.CurrentDomain.AssemblyResolve += ResolveFromPackageFolder;

            // 2. Fix OpenTAP Environment BEFORE any OpenTAP classes are touched
            InitializeOpenTapEnvironment();

            // 3. NOW it is safe to initialize OpenTAP listeners and UI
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

            // 4. Start the plugin search in the background (below-normal priority) while the UI loads
            _ = TestPlanModel.EnsurePluginsSearched();

            // 5. Apply theme and launch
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

        private Assembly? ResolveFromPackageFolder(object? sender, ResolveEventArgs args)
        {
            string assemblyName = new AssemblyName(args.Name).Name ?? string.Empty;

            // Ignore system and core OpenTap assemblies
            if (assemblyName.StartsWith("System") ||
                assemblyName.StartsWith("Microsoft") ||
                assemblyName.Equals("OpenTap", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            // Cheap check first: most resolve requests are not for our package folder
            string path = Path.Combine(AppContext.BaseDirectory, "Packages", "Fts_OperatorGUI", assemblyName + ".dll");
            if (!File.Exists(path)) return null;

            // Check if already loaded
            var existing = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == assemblyName);

            return existing ?? Assembly.LoadFrom(path);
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