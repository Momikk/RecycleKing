using System.Collections.Concurrent;
using System.Text.RegularExpressions;

// Source contracts protect the actual entry points. The concurrent scenario below
// exercises their portable scheduling contract with controlled service/config I/O;
// it deliberately does not run Dalamud, KamiToolKit native code, or the game.
internal static class StartupThreadBoundaryTests
{
    internal static async Task<int> RunAsync(string repositoryRoot)
    {
        var checks = 0;
        void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            checks++;
        }

        var toolkitSource = await File.ReadAllTextAsync(Path.Combine(repositoryRoot, "vendor", "KamiToolKit", "KamiToolKitLibrary.cs")).ConfigureAwait(false);
        var servicesSource = await File.ReadAllTextAsync(Path.Combine(repositoryRoot, "vendor", "KamiToolKit", "Internal", "Classes", "DalamudServices.cs")).ConfigureAwait(false);
        var pluginSource = await File.ReadAllTextAsync(Path.Combine(repositoryRoot, "RecycleKing", "Plugin.cs")).ConfigureAwait(false);
        var toolkit = MethodBody(toolkitSource, "InitializeAsync");
        var config = MethodBody(toolkitSource, "LoadAddonConfigFileAsync");
        var loader = MethodBody(pluginSource, "LoadAsync");
        var boot = MethodBody(pluginSource, "InitializeAfterBootAsync");
        var native = MethodBody(pluginSource, "InitializeNativeAsync");
        var dispose = MethodBody(pluginSource, "DisposeAsync");
        var callbacks = MethodBody(toolkit, "RegisterCallbacks", localFunction: true);
        var toolkitTick = TickBody(toolkit);
        var pluginTick = TickBody(native);

        Check(Regex.IsMatch(MaskTrivia(servicesSource), @"PluginInterface\s*\.\s*GetService\s*\(\s*typeof\s*\(\s*T\s*\)\s*\)")
            && !Regex.IsMatch(toolkit, @"\.\s*CreateAsync\s*<\s*Services\s*>"),
            "Toolkit 3.0.46 must use public on-demand service lookup instead of the removed legacy service-container injection");
        Check(!Regex.IsMatch(toolkit, @"\.\s*Create\s*<\s*Services\s*>"),
            "the synchronous legacy service-container injection must not reappear in cold startup");
        Check(NoSynchronousWait(toolkit + config + loader + boot + native + MaskTrivia(servicesSource)),
            "startup entry points must contain no Task.Result, Wait, Sleep, or GetAwaiter().GetResult blocking bridge");
        Check(Regex.Matches(toolkit, @"\.\s*RunOnTick\s*\(").Count == 1
            && !Regex.IsMatch(toolkit, @"\.\s*Run\s*\("),
            "toolkit initialization must schedule exactly one explicit framework tick instead of wrapping async initialization in Framework.Run");
        Check(Regex.IsMatch(toolkit, @"AddonConfigFile\s*=\s*await\s+LoadAddonConfigFileAsync\s*\(\s*\)\s*\.\s*ConfigureAwait\s*\(\s*false\s*\)"),
            "toolkit configuration I/O must be awaited without recapturing the framework context");
        Check(Regex.IsMatch(config, @"await\s+AddonConfigFile\s*\.\s*LoadAsync\s*\(\s*\)\s*\.\s*ConfigureAwait\s*\(\s*false\s*\)")
            && Regex.IsMatch(config, @"await\s+configFile\s*\.\s*TryMigrateOldConfigs\s*\(\s*\)\s*\.\s*ConfigureAwait\s*\(\s*false\s*\)"),
            "both loading and migrating toolkit config must keep their continuations outside the framework tick");
        Check(!Regex.IsMatch(toolkitTick, @"\bawait\b|CreateAsync|LoadAddonConfigFileAsync|TryMigrateOldConfigs")
            && Regex.IsMatch(toolkitTick, @"\bRegisterCallbacks\s*\(\s*\)"),
            "the toolkit framework tick must dispatch native registration rather than service or configuration I/O");
        Check(Regex.IsMatch(callbacks, @"NativeAddon\s*\.\s*InitializeCloseCallback\s*\(\s*\)")
            && Regex.IsMatch(callbacks, @"\bRegisterDebugHelpers\s*\(\s*\)")
            && !Regex.IsMatch(callbacks, @"\bawait\b|CreateAsync|LoadAddonConfigFileAsync"),
            "the framework registration target must contain the native close callback and debug callback registration only");
        Check(Regex.IsMatch(loader, @"nativeStartup\s+is\s+null")
            && Regex.Matches(loader, @"Task\s*\.\s*Run\s*\(").Count == 1
            && Regex.IsMatch(loader, @"return\s+coldBoot\s*\?\s*Task\s*\.\s*CompletedTask\s*:\s*nativeStartup"),
            "each plugin must keep one background startup task while returning its cold-boot LoadAsync promptly");
        Check(Regex.IsMatch(native, @"await\s+toolkitInitialization\s*\.\s*ConfigureAwait\s*\(\s*false\s*\)")
            && Regex.Matches(native, @"\.\s*RunOnTick\s*\(").Count == 1
            && !Regex.IsMatch(pluginTick, @"\bawait\b|KamiToolKitLibrary|CreateAsync|LoadAddonConfigFileAsync")
            && Regex.IsMatch(pluginTick, @"\bRegisterNativeFeatures\s*\(\s*\)"),
            "the plugin must await background toolkit initialization before scheduling only its native features on the framework");
        Check(Regex.IsMatch(loader, @"startupCancellation\s*=\s*NativeStartupWait\s*\.\s*CreateStartupCancellation\s*\(\s*coldBoot\s*,\s*cancellationToken\s*\)")
            && !Regex.IsMatch(loader, @"CreateLinkedTokenSource\s*\("),
            "the actual plugin loader must use cold/manual cancellation ownership instead of unconditionally linking to the host timeout");
        Check(Regex.IsMatch(boot, @"PluginInterface\s*\.\s*InstalledPlugins")
            && Regex.IsMatch(boot, @"\.\s*IsLoaded\b")
            && Regex.IsMatch(boot, @"NativeStartupWait\s*\.\s*IsDailyRoutinesReady\s*\([^,]+,\s*Commands\s*\.\s*Commands\s*\.\s*Keys\s*\)"),
            "the actual boot wait must bind public installed-plugin load state and registered command keys through the dual-condition readiness helper");
        var cancelStartup = Regex.Match(dispose, @"startupCancellation\s*\?\.\s*Cancel\s*\(\s*\)");
        var awaitStartup = Regex.Match(dispose, @"await\s+pendingStartup\s*\.\s*ConfigureAwait\s*\(\s*false\s*\)");
        Check(cancelStartup.Success && awaitStartup.Success && cancelStartup.Index < awaitStartup.Index,
            "plugin unload must cancel its owned startup source before asynchronously waiting for startup cleanup");
        Check(Regex.IsMatch(toolkitTick, @"lock\s*\(\s*registrationLock\s*\)")
            && Regex.IsMatch(toolkit, @"cancellationToken\s*:\s*cancellationToken")
            && Regex.IsMatch(callbacks, @"cancellationToken\s*\.\s*ThrowIfCancellationRequested\s*\(\s*\)[\s\S]*NativeAddon\s*\.\s*InitializeCloseCallback\s*\(\s*\)"),
            "Toolkit native registration keeps its lifecycle lock and rechecks cancellation on the scheduled framework callback");
        Check(Regex.IsMatch(native, @"KamiToolKitLibrary\s*\.\s*InitializeAsync\s*\(\s*PluginInterface\s*,\s*cancellationToken\s*:\s*cancellationToken\s*,\s*registrationLock\s*:\s*nativeLifecycle\s*\)")
            && Regex.IsMatch(dispose, @"lock\s*\(\s*nativeLifecycle\s*\)"),
            "Toolkit registration and plugin unload must share the same native lifecycle lock and cancellation token");

        // Three independent cold starts share a framework scheduler, but their
        // service resolution and file I/O have separate controlled completion gates.
        var framework = new FrameworkProbe();
        var startups = Enumerable.Range(0, 3).Select(_ => new ColdStartupProbe(framework)).ToArray();
        var pending = framework.Invoke(() => startups.Select(startup => startup.Start()).ToArray());
        try
        {
            await Task.WhenAll(startups.Select(startup => startup.ServiceEntered.Task)).WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
            Check(pending.All(task => !task.IsCompleted) && framework.PendingCount == 0,
                "three background cold starts must all reach asynchronous service resolution without holding the shared framework scheduler");

            startups[1].Services.TrySetResult(true);
            startups[2].Services.TrySetResult(true);
            await Task.WhenAll(startups.Skip(1).Select(startup => startup.ConfigEntered.Task)).WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
            Check(!startups[0].ConfigEntered.Task.IsCompleted && framework.PendingCount == 0,
                "one unresolved service must not stop two other plugins from reaching configuration I/O");

            startups[2].Config.TrySetResult(true);
            await startups[2].NativeQueued.Task.WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
            Check(framework.PendingCount == 1 && !pending[0].IsCompleted && !pending[1].IsCompleted,
                "a ready plugin must queue only its native callback while two slower startups remain independently pending");
            framework.RunOne();
            await pending[2].WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
            Check(!pending[0].IsCompleted && !pending[1].IsCompleted && startups[2].NativeCalls == 1,
                "the third plugin can complete native startup while the first service and second configuration are still unresolved");

            startups[1].Config.TrySetResult(true);
            await startups[1].NativeQueued.Task.WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
            framework.RunOne();
            await pending[1].WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
            Check(!pending[0].IsCompleted && startups[1].NativeCalls == 1,
                "a second independent plugin can finish without waiting for the slowest service");

            startups[0].Services.TrySetResult(true);
            await startups[0].ConfigEntered.Task.WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
            startups[0].Config.TrySetResult(true);
            await startups[0].NativeQueued.Task.WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
            framework.RunOne();
            await Task.WhenAll(pending).WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
            Check(startups.All(startup => startup.NativeCalls == 1) && framework.PendingCount == 0,
                "each completed cold start registers its native callback exactly once");
            Check(startups.All(startup => !startup.ServiceOnFramework && !startup.ConfigOnFramework && startup.NativeOnFramework),
                "service and configuration stages stay on background execution while only native callbacks run under the framework boundary");
        }
        finally
        {
            foreach (var startup in startups) { startup.Services.TrySetResult(true); startup.Config.TrySetResult(true); }
            // Drain only this test's fake callbacks so a failed assertion leaves no
            // pending test work behind; this never dispatches a real framework call.
            for (var i = 0; i < 100 && pending.Any(task => !task.IsCompleted); i++)
            {
                while (framework.PendingCount != 0) framework.RunOne();
                await Task.Delay(1).ConfigureAwait(false);
            }
        }

        return checks;
    }

    private static bool NoSynchronousWait(string code) => !Regex.IsMatch(code,
        @"\.\s*(?:Result\b|Wait\s*\(|GetResult\s*\()|\bThread\s*\.\s*Sleep\s*\(");

    internal static string MethodBody(string source, string name, bool localFunction = false)
    {
        var code = MaskTrivia(source);
        var declaration = localFunction ? @"\bvoid\s+" : @"\b(?:public|private|internal|protected)\s+(?:(?:static|async|override|virtual|unsafe|sealed)\s+)*[\w<>?,.*]+\s+";
        var match = Regex.Match(code, declaration + Regex.Escape(name) + @"\s*\(");
        if (!match.Success) throw new InvalidOperationException($"Startup boundary method '{name}' was not found.");
        return BraceBody(code, code.IndexOf('{', match.Index + match.Length));
    }

    private static string TickBody(string code)
    {
        var match = Regex.Match(code, @"\.\s*RunOnTick\s*\(\s*\(\s*\)\s*=>\s*\{");
        if (!match.Success) throw new InvalidOperationException("Expected a synchronous native RunOnTick callback.");
        return BraceBody(code, code.IndexOf('{', match.Index));
    }

    internal static string BraceBody(string code, int open)
    {
        if (open < 0) throw new InvalidOperationException("Startup boundary body was not found.");
        var depth = 0;
        for (var index = open; index < code.Length; index++)
        {
            if (code[index] == '{') depth++;
            if (code[index] == '}' && --depth == 0) return code[(open + 1)..index];
        }
        throw new InvalidOperationException("Startup boundary body has unmatched braces.");
    }

    internal static string MaskTrivia(string source) => Regex.Replace(source,
        "//[^\\r\\n]*|/\\*[\\s\\S]*?\\*/|@\"(?:\"\"|[^\"])*\"|\"(?:\\\\.|[^\"\\\\])*\"|'(?:\\\\.|[^'\\\\])*'",
        match => new string(match.Value.Select(character => character is '\r' or '\n' ? character : ' ').ToArray()));

    private sealed class ColdStartupProbe(FrameworkProbe framework)
    {
        internal readonly TaskCompletionSource<bool> Services = Gate();
        internal readonly TaskCompletionSource<bool> Config = Gate();
        internal readonly TaskCompletionSource<bool> ServiceEntered = Gate();
        internal readonly TaskCompletionSource<bool> ConfigEntered = Gate();
        internal readonly TaskCompletionSource<bool> NativeQueued = Gate();
        internal bool ServiceOnFramework, ConfigOnFramework, NativeOnFramework;
        internal int NativeCalls;

        internal Task Start() => Task.Run(async () =>
        {
            ServiceOnFramework = FrameworkProbe.IsFramework;
            ServiceEntered.TrySetResult(true);
            await Services.Task.ConfigureAwait(false);
            ConfigOnFramework = FrameworkProbe.IsFramework;
            ConfigEntered.TrySetResult(true);
            await Config.Task.ConfigureAwait(false);
            var registered = framework.Schedule(() =>
            {
                NativeOnFramework = FrameworkProbe.IsFramework;
                NativeCalls++;
            });
            NativeQueued.TrySetResult(true);
            await registered.ConfigureAwait(false);
        });
    }

    private sealed class FrameworkProbe
    {
        [ThreadStatic] private static bool isFramework;
        private readonly ConcurrentQueue<(Action Callback, TaskCompletionSource<bool> Done)> native = new();
        internal static bool IsFramework => isFramework;
        internal int PendingCount => native.Count;

        internal T Invoke<T>(Func<T> action)
        {
            var previous = isFramework;
            isFramework = true;
            try { return action(); }
            finally { isFramework = previous; }
        }

        internal Task Schedule(Action callback)
        {
            var done = Gate();
            native.Enqueue((callback, done));
            return done.Task;
        }

        internal void RunOne()
        {
            if (!native.TryDequeue(out var work)) throw new InvalidOperationException("No native test callback is ready.");
            Invoke(() => { work.Callback(); work.Done.TrySetResult(true); return true; });
        }
    }

    private static TaskCompletionSource<bool> Gate() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
