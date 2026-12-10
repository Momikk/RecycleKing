using System.Text.RegularExpressions;
using System.Xml.Linq;

// These checks read the production sources used in the build. They protect known
// ownership/order boundaries without loading SDK assemblies or invoking game code.
internal static class ToolkitMigrationTests
{
    internal static async Task<int> RunAsync(string repositoryRoot)
    {
        var checks = 0;
        void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            checks++;
        }

        var nativeRoot = Path.Combine(repositoryRoot, "vendor", "KamiToolKit", "Core", "Primitives", "NativeAddon");
        async Task<string> Read(string path) => await File.ReadAllTextAsync(path).ConfigureAwait(false);
        var properties = await Read(Path.Combine(nativeRoot, "NativeAddon.Properties.cs"));
        var virtualTable = await Read(Path.Combine(nativeRoot, "NativeAddon.VirtualTable.cs"));
        var nativeAddon = await Read(Path.Combine(nativeRoot, "NativeAddon.cs"));
        var functions = await Read(Path.Combine(nativeRoot, "NativeAddon.Functions.cs"));
        var disposal = await Read(Path.Combine(nativeRoot, "NativeAddon.Disposal.cs"));
        var closeCallback = await Read(Path.Combine(nativeRoot, "NativeAddon.CloseCallback.cs"));
        var toolkit = await Read(Path.Combine(repositoryRoot, "vendor", "KamiToolKit", "KamiToolKitLibrary.cs"));
        var window = await Read(Path.Combine(repositoryRoot, "RecycleKing", "NativeListWindow.cs"));
        var plugin = await Read(Path.Combine(repositoryRoot, "RecycleKing", "Plugin.cs"));
        var listNode = await Read(Path.Combine(repositoryRoot, "vendor", "KamiToolKit", "UI", "Nodes", "Layout", "ListNode.cs"));

        var project = XDocument.Load(Path.Combine(repositoryRoot, "vendor", "KamiToolKit", "KamiToolKit.csproj"));
        Check(project.Descendants("Version").Single().Value == "3.0.46"
            && project.Descendants("AssemblyName").Single().Value == "RecycleKing.KamiToolKit",
            "the migrated Toolkit keeps its fixed 3.0.46 version and RecycleKing-specific assembly identity");
        Check(Regex.IsMatch(toolkit, "NodeDataShareKey\\s*=\\s*\"RecycleKing\\.TypeMappedCustomNodes\""),
            "the migrated Toolkit must not reuse another plugin's native-node data key");

        foreach (var title in new[] { "Title", "Subtitle" })
        {
            var property = PropertyBody(properties, title);
            Check(Ordered(property, "field = value", "if (IsAllocated && !IsClosing && !isFinalized)", "WindowNode?.SetTitle"),
                title + " caches text before guarding every native update against missing, closing or finalized allocations");
        }
        var finalizer = Body(virtualTable, "Finalizer");
        Check(Ordered(finalizer, "isFinalized = true", "IsClosing = true", "OnFinalize(addon)")
            && !Regex.IsMatch(finalizer, @"WindowNode\s*=\s*null|InternalAddon\s*=\s*null"),
            "native Finalize guards stale title access before derived cleanup but does not claim that destruction has already happened");
        var destructor = Body(virtualTable, "Destructor");
        var released = BlockAfter(destructor, @"if\s*\(\s*\(\s*flags\s*&\s*1\s*\)\s*==\s*1\s*\)");
        Check(Regex.IsMatch(Code(virtualTable), @"destructorFunction\s*=\s*Destructor")
            && Regex.IsMatch(Code(virtualTable), @"modifiedVirtualTable\s*->\s*Dtor\s*="),
            "released-reference cleanup is wired to the real native Dtor slot rather than only the earlier Finalize callback");
        Check(Ordered(destructor, "originalVirtualTable->Dtor(addon, flags)", "if ((flags & 1) == 1)")
            && Ordered(released, "WindowNode = null", "RootNode = null!", "InternalAddon = null", "disposeHandle?.Dispose()", "CreatedAddons.Remove(this)", "IMemorySpace.Free(modifiedVirtualTable)"),
            "only a freeing Dtor clears the native window/root/allocation references and releases its handle and custom vtable after the real destructor");
        var allocate = Body(nativeAddon, "AllocateAddon");
        Check(Ordered(allocate, "isFinalized = false", "IsClosing = false", "InternalAddon =", "RegisterVirtualTable()", "WindowNode =", "InitializeAddon("),
            "reopening resets lifetime guards and creates a new native window before native initialization");
        Check(Ordered(Body(nativeAddon, "SetInitialState"), "WindowNode?.SetTitle(Title.ToString(), Subtitle?.ToString()", "LoadAddonConfig()", "SetWindowSize(Size)"),
            "the next allocation applies cached parent titles and saved window state before laying out its content");
        Check(Ordered(Body(virtualTable, "Setup"), "SetInitialState()", "originalVirtualTable->OnSetup", "OnSetup(addon,", "SetupTextRecursive()", "OnPostTextSetup()", "isSetup = true"),
            "parent window configuration precedes derived row setup and final text initialization");

        var parentList = BlockAfter(Code(window), @"new\s+ListNode\s*<\s*RecycleRow\s*,\s*RecycleRowNode\s*>\s*");
        Check(Ordered(parentList, "EnableSelection = false", "SelectOnNavigation = false", "Options ="),
            "read-only list selection is disabled on the parent before options can construct or recycle rows");
        Check(Regex.IsMatch(Code(listNode), @"new\s+TU\s*\{\s*EnableSelection\s*=\s*EnableSelection"),
            "the migration test follows the real parent policy that overrides a row constructor's selection flag");

        var explicitClose = Body(window, "CloseList");
        Check(Ordered(explicitClose, "pendingOpen = false", "plugin.MarketRefresh?.Stop()", "Close()")
            && Regex.IsMatch(explicitClose, @"if\s*\(\s*IsAllocated\s*&&\s*!IsClosing\s*\)"),
            "explicit list close cancels pending reopen and market refresh before requesting an allocated window's close");
        Check(Regex.IsMatch(Body(window, "OnSetup"), @"CloseButtonNode\s*\.\s*OnClick\s*=\s*CloseList")
            && Regex.IsMatch(Body(plugin, "SetListOpen"), @"else\s+window\s*\.\s*CloseList\s*\(\s*\)"),
            "both the native title-bar close button and explicit IPC closure use the cancellation-aware CloseList entry");
        Check(!Regex.IsMatch(Body(window, "OnFinalize"), @"MarketRefresh|CloseList\s*\(")
            && !Regex.IsMatch(Code(window), @"override\s+void\s+(?:Close|OnHide)\s*\("),
            "a non-explicit native hide or Finalize does not stop the independently owned market query");
        Check(Ordered(Body(window, "StartMarketRefresh"), "RespectCloseAll = false", "plugin.MarketRefresh.Start(itemId)", "RespectCloseAll = !plugin.MarketRefresh.IsRunning")
            && Regex.IsMatch(Body(window, "Tick"), @"RespectCloseAll\s*=\s*plugin\s*\.\s*MarketRefresh\?\.IsRunning\s*!=\s*true"),
            "market startup disables Close All before opening the board and keeps that policy synchronized while the query runs");
        Check(Regex.IsMatch(Body(closeCallback, "OnFireCallback"), @"RespectCloseAll\s*:\s*true")
            && !Regex.IsMatch(Body(closeCallback, "OnFireCallback"), @"CloseList\s*\("),
            "the Toolkit Close All hook honors the window policy without pretending that a native close is an explicit list stop");
        Check(Regex.IsMatch(Body(window, "Tick"), @"if\s*\(\s*!pendingOpen\s*\|\|\s*IsAllocated\s*\)\s*return")
            && Ordered(Body(window, "Tick"), "if (!pendingOpen || IsAllocated) return", "pendingOpen = false", "Open()"),
            "a rapid reopen remains queued until the previous native allocation has actually been destroyed");

        var closeAsync = Body(functions, "CloseAsync");
        Check(Ordered(closeAsync, "CloseAndWaitForReleaseAsync(", "framework.Run(Close)", "framework.Run(() => !framework.IsFrameworkUnloading && IsAllocated)", "framework.DelayTicks(1)"),
            "the actual close path dispatches Close, observes allocation on the framework, and yields to a later frame");
        var releaseWait = Body(functions, "CloseAndWaitForReleaseAsync");
        Check(YieldsWhileAllocated(releaseWait),
            "the release coroutine requests close once and asynchronously yields for every still-allocated frame");
        Check(!YieldsWhileAllocated(releaseWait.Replace("await nextFrame().ConfigureAwait(false)", "Task.CompletedTask", StringComparison.Ordinal)),
            "the release-boundary check rejects the regression that spins on allocation without yielding a frame");
        Check(Ordered(Body(disposal, "DisposeAsync"), "await CloseAsync().ConfigureAwait(false)", "CreatedAddons.Remove(this)", "isDisposed = true"),
            "an asynchronously disposed addon stays owned until native close and allocation release complete");
        Check(Ordered(Body(plugin, "DisposeNativeAsync"), "await Framework.RunOnFrameworkThread", "window?.StopPendingOpen()", "window?.Close()", "await list.DisposeAsync().ConfigureAwait(false)", "await KamiToolKitLibrary.DisposeAsync().ConfigureAwait(false)"),
            "plugin unload closes on the framework and awaits native release before disposing the Toolkit");
        Check(Ordered(Body(toolkit, "DisposeAsync"), "await NativeAddon.DisposeAddonsAsync().ConfigureAwait(false)", "await NodeBase.DisposeNodesAsync().ConfigureAwait(false)", "AllocatedNodes = null", "PluginInterface.RelinquishData(NodeDataShareKey)"),
            "Toolkit teardown waits for addons before disposing nodes and relinquishing plugin-specific shared state");

        return checks;
    }

    private static string Code(string source) => StartupThreadBoundaryTests.MaskTrivia(source);
    private static string Body(string source, string method) => StartupThreadBoundaryTests.MethodBody(source, method);
    private static string BlockAfter(string code, string pattern)
    {
        var match = Regex.Match(code, pattern);
        if (!match.Success) throw new InvalidOperationException("Toolkit migration source block is missing: " + pattern);
        return StartupThreadBoundaryTests.BraceBody(code, code.IndexOf('{', match.Index + match.Length));
    }
    private static string PropertyBody(string source, string name)
        => BlockAfter(Code(source), @"public\s+ReadOnlySeString\??\s+" + Regex.Escape(name) + @"\s*");
    private static bool Ordered(string source, params string[] fragments)
    {
        var position = 0;
        foreach (var fragment in fragments)
        {
            position = source.IndexOf(fragment, position, StringComparison.Ordinal);
            if (position < 0) return false;
            position += fragment.Length;
        }
        return true;
    }
    private static bool YieldsWhileAllocated(string code)
        => Regex.IsMatch(code, @"await\s+requestClose\s*\(\s*\)\s*\.\s*ConfigureAwait\s*\(\s*false\s*\)")
            && Regex.IsMatch(code, @"while\s*\(\s*await\s+isAllocated\s*\(\s*\)\s*\.\s*ConfigureAwait\s*\(\s*false\s*\)\s*\)\s*await\s+nextFrame\s*\(\s*\)\s*\.\s*ConfigureAwait\s*\(\s*false\s*\)");
}
