// App.xaml.cs
using FTS_OperatorGUI.Services;
using MaterialDesignThemes.Wpf;
using OpenTap;
using System;
using System.IO;
using System.Reflection;
using System.Windows;

namespace FTS_OperatorGUI
{
    public partial class App : Application
    {


        // Expose EarlyLogListener for controlled shutdown
        internal static EarlyLogListener? EarlyLogListener { get; private set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            // 1. Assembly resolution FIRST
            AppDomain.CurrentDomain.AssemblyResolve += ResolveFromPackageFolder;

            // 2. Register EarlyLogListener BEFORE OpenTAP initializes
            EarlyLogListener = new EarlyLogListener();
            OpenTap.Log.AddListener(EarlyLogListener);

            // 3. Initialize OpenTAP environment
            InitializeOpenTapEnvironment();

            // 4. Set OpenTAP UI
            OpenTap.UserInput.SetInterface(new WpfUserInput());

            base.OnStartup(e);

            bool isDarkTheme = Settings.Default.IsDarkTheme;
            ApplySavedTheme(isDarkTheme);
        }

        private static void ApplySavedTheme(bool isDarkTheme)
        {
            var paletteHelper = new PaletteHelper();
            var theme = paletteHelper.GetTheme();

            theme.SetBaseTheme(isDarkTheme ? BaseTheme.Dark : BaseTheme.Light);
            paletteHelper.SetTheme(theme);
        }



        // Optional helper to stop early logging
        internal static void StopEarlyLogging()
        {
            if (EarlyLogListener != null)
            {
                OpenTap.Log.RemoveListener(EarlyLogListener);
                EarlyLogListener = null;
            }
        }


        private static void InitializeOpenTapEnvironment()
        {
            try
            {
                // Get the directory where OpenTap.dll is located
                string openTapDllPath = typeof(ComponentSettings).Assembly.Location;
                string openTapDir = Path.GetDirectoryName(openTapDllPath) ?? string.Empty;


                if (string.IsNullOrEmpty(openTapDir))
                {
                    // Fallback to base directory
                    openTapDir = AppContext.BaseDirectory;
                }

                // Ensure the directory actually exists
                if (!Directory.Exists(openTapDir))
                {
                    throw new DirectoryNotFoundException($"OpenTAP directory not found: {openTapDir}");
                }

                // CRITICAL: Set the environment variable that ExecutorClient.ExeDir checks
                Environment.SetEnvironmentVariable("OPENTAP_INIT_DIRECTORY", openTapDir);

                // Set current directory
                Directory.SetCurrentDirectory(openTapDir);

                // Set additional environment variables
                Environment.SetEnvironmentVariable("OPENTAP_HOME", openTapDir);
                Environment.SetEnvironmentVariable("TAP_PATH", openTapDir);

                // Ensure critical directories exist
                EnsureDirectoryExists(openTapDir, "Settings");
                EnsureDirectoryExists(openTapDir, "Packages");
                EnsureDirectoryExists(openTapDir, "Dependencies");

                // Initialize PluginManager search paths
                InitializePluginManager(openTapDir);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Failed to initialize OpenTAP environment:\n\n{ex.Message}\n\n" +
                    $"OpenTap.dll location: {typeof(ComponentSettings).Assembly.Location}\n" +
                    $"Base Directory: {AppContext.BaseDirectory}",
                    "Initialization Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                Environment.Exit(1);
            }
        }

        private static void EnsureDirectoryExists(string baseDir, string subDir)
        {
            string fullPath = Path.Combine(baseDir, subDir);
            if (!Directory.Exists(fullPath))
            {
                Directory.CreateDirectory(fullPath);
            }
        }

        private static void InitializePluginManager(string openTapDir)
        {
            try
            {
                // Get PluginManager type
                var pluginManagerType = typeof(ComponentSettings).Assembly
                    .GetType("OpenTap.PluginManager");

                if (pluginManagerType == null)
                    return;

                // Clear any null paths from DirectoriesToSearch
                var directoriesToSearchProperty = pluginManagerType.GetProperty("DirectoriesToSearch",
                    BindingFlags.Public | BindingFlags.Static);

                if (directoriesToSearchProperty?.GetValue(null) is System.Collections.IList directories)
                {
                    // Remove invalid entries (null, empty, or non-existent directories)
                    for (int i = directories.Count - 1; i >= 0; i--)
                    {
                        if (directories[i] is not string dir || string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                        {
                            directories.RemoveAt(i);
                        }
                    }

                    // Ensure the main OpenTAP directory is included
                    if (!directories.Contains(openTapDir))
                        directories.Add(openTapDir);
                }


                // Try to run Search() to initialize plugins early
                var searchMethod = pluginManagerType.GetMethod("Search",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    Type.EmptyTypes,
                    null);

                if (searchMethod != null)
                {
                    try
                    {
                        searchMethod.Invoke(null, null);
                    }
                    catch (Exception ex)
                    {
                        // Log but don't fail - plugins will be searched later
                        System.Diagnostics.Debug.WriteLine($"PluginManager.Search() failed: {ex.InnerException?.Message ?? ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                // Don't fail initialization, just log
                System.Diagnostics.Debug.WriteLine($"Failed to initialize PluginManager: {ex.Message}");
            }
        }

        private Assembly? ResolveFromPackageFolder(object? sender, ResolveEventArgs args)
        {
            string baseDir = AppContext.BaseDirectory;
            string pkgDir = Path.Combine(baseDir, "Packages", "Fts_OperatorGUI");
            string asmName = new AssemblyName(args.Name).Name + ".dll";
            string asmPath = Path.Combine(pkgDir, asmName);

            return File.Exists(asmPath)
                ? Assembly.LoadFrom(asmPath)
                : null;
        }
    }
}