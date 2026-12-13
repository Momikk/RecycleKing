using Dalamud.Game.Command;
using Dalamud.Game.Gui.ContextMenu;
using Dalamud.Game.Text;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using KamiToolKit;
using Item = Lumina.Excel.Sheets.Item;

namespace RecycleKing;

public sealed class Plugin : IAsyncDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager Commands { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static IAddonLifecycle Addons { get; private set; } = null!;
    [PluginService] internal static IDataManager Data { get; private set; } = null!;
    [PluginService] internal static IContextMenu ContextMenu { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IPlayerState Player { get; private set; } = null!;
    [PluginService] internal static ICondition Conditions { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IChatGui Chat { get; private set; } = null!;
    [PluginService] internal static IToastGui Toasts { get; private set; } = null!;
    [PluginService] internal static IObjectTable Objects { get; private set; } = null!;
    [PluginService] internal static IMarketBoard MarketBoard { get; private set; } = null!;

    internal Configuration Config { get; }
    internal int Revision { get; private set; }
    internal BatchSale Sales { get; private set; } = null!;
    internal BatchDesynthesis Desynthesis { get; private set; } = null!;
    internal ArmouryCleanup Armoury { get; private set; } = null!;
    internal MarketRefresh MarketRefresh { get; private set; } = null!;
    private NativeListWindow? window;
    private InventoryButton? inventoryButton;
    private ExpertDeliveryLevels? deliveryLevels;
    private AutoRetainerOverlayHider? overlayHider;
    private RecycleBagOverlay? bagOverlay;
    private uint[] itemSnapshot = [];
    internal const string HighlightIpcName = "RecycleKing.GetHighlightedItemIds";
    private readonly object nativeLifecycle = new();
    private readonly List<string> registeredCommands = [];
    private CancellationTokenSource? startupCancellation;
    private Task? nativeStartup;
    private bool toolkitStarted;
    private bool highlightIpcRegistered;
    private volatile bool disposing;
    private RecycleKingIpc? ipc;
    internal bool IsDisposing => disposing;
    private static readonly string[] CommandNames = ["/recycleking", "/rking"];

    internal static void Echo(string message)
    {
        Chat.Print(new XivChatEntry { Type = XivChatType.Echo, Message = $"[回收之王] {message}" });
    }

    public Plugin()
    {
        Config = PluginInterface.GetPluginConfig() as Configuration ?? new();
        Config.ItemIds = RecycleList.Normalize(Config.ItemIds ?? []);
        var now = DateTimeOffset.UtcNow;
        Config.SaleStatistics = (Config.SaleStatistics ?? []).Where(pair => Config.ItemIds.Contains(pair.Key)
            && pair.Value != null && SaleStatisticsDisplay.IsValid(pair.Value, now))
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        itemSnapshot = Config.ItemIds.ToArray();
    }

    public Task LoadAsync(CancellationToken cancellationToken)
    {
        lock (nativeLifecycle)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(disposing, this);
            var coldBoot = (PluginInterface.Reason & PluginLoadReason.Boot) != 0;
            if (nativeStartup is null)
            {
                startupCancellation = NativeStartupWait.CreateStartupCancellation(coldBoot, cancellationToken);
                var token = startupCancellation.Token;
                Log.Information("RecycleKing {Version} 基础加载完成，加载原因：{Reason}。",
                    PluginInterface.Manifest.AssemblyVersion, PluginInterface.Reason);
                nativeStartup = Task.Run(() => coldBoot ? InitializeAfterBootAsync(token) : InitializeNativeAsync(token));
            }

            // Let Dalamud finish its boot load before waiting on another plugin.
            return coldBoot ? Task.CompletedTask : nativeStartup;
        }
    }

    private async Task InitializeAfterBootAsync(CancellationToken cancellationToken)
    {
        try
        {
            var dailyRoutinesLoaded = false;
            var release = await NativeStartupWait.WaitAsync(() =>
            {
                dailyRoutinesLoaded = PluginInterface.InstalledPlugins
                    .Any(plugin => plugin.InternalName == "DailyRoutines" && plugin.IsLoaded);
                return NativeStartupWait.IsDailyRoutinesReady(dailyRoutinesLoaded, Commands.Commands.Keys);
            }, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (release == NativeStartupRelease.DailyRoutinesReady)
                Log.Information("Daily Routines 已加载且 /pdr 已注册，开始原生初始化。");
            else
                Log.Information("等待 Daily Routines 注册 /pdr 达到 {Seconds} 秒，开始独立原生初始化。DailyRoutines.IsLoaded={IsLoaded}。",
                    NativeStartupWait.MaximumWaitSeconds, dailyRoutinesLoaded);
            await InitializeNativeAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception error)
        {
            Log.Error(error, "回收之王冷启动原生初始化失败。");
            try { await DisposeNativeAsync().ConfigureAwait(false); }
            catch (Exception cleanupError) { Log.Error(cleanupError, "回收之王初始化失败后的清理未完成。"); }
        }
    }

    private async Task InitializeNativeAsync(CancellationToken cancellationToken)
    {
        Task toolkitInitialization;
        lock (nativeLifecycle)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (disposing || Framework.IsFrameworkUnloading) return;
            toolkitStarted = true;
            toolkitInitialization = KamiToolKitLibrary.InitializeAsync(PluginInterface,
                cancellationToken: cancellationToken, registrationLock: nativeLifecycle);
        }
        await toolkitInitialization.ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        await Framework.RunOnTick(() =>
        {
            lock (nativeLifecycle)
            {
                if (disposing || Framework.IsFrameworkUnloading) return;
                cancellationToken.ThrowIfCancellationRequested();
                RegisterNativeFeatures();
            }
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private void RegisterNativeFeatures()
    {
        window = new NativeListWindow(this)
        {
            InternalName = "RecycleKingList", Title = "回收之王", Size = new(696, 530),
        };
        Sales = new BatchSale(this);
        Desynthesis = new BatchDesynthesis(this);
        Armoury = new ArmouryCleanup(this);
        MarketRefresh = new MarketRefresh(this);
        inventoryButton = new InventoryButton(this);
        deliveryLevels = new ExpertDeliveryLevels(this);
        overlayHider = new AutoRetainerOverlayHider(this);
        bagOverlay = new RecycleBagOverlay(this);
        PluginInterface.UiBuilder.Draw += DrawOverlays;
        PluginInterface.GetIpcProvider<uint[]>(HighlightIpcName).RegisterFunc(() => HighlightedItemIds().ToArray());
        highlightIpcRegistered = true;
        ipc = new RecycleKingIpc(this);
        ipc.Register();
        foreach (var command in CommandNames)
            if (Commands.AddHandler(command, new CommandInfo((_, _) => OpenList()) { HelpMessage = "打开回收之王物品清单。" }))
                registeredCommands.Add(command);
        ContextMenu.OnMenuOpened += OnMenuOpened;
        PluginInterface.UiBuilder.OpenMainUi += OpenList;
        PluginInterface.UiBuilder.OpenConfigUi += OpenList;
        Log.Information("RecycleKing {Version} 原生初始化完成。操作日志可在 /xllog 按 RecycleKing 筛选。",
            PluginInterface.Manifest.AssemblyVersion);
    }

    private void OnMenuOpened(IMenuOpenedArgs args)
    {
        if (disposing || args.Target is not MenuTargetInventory { TargetItem: { } target }) return;
        var id = RecycleList.BaseId(target.ItemId);
        if (id is 0 or >= 500_000 || !Data.GetExcelSheet<Item>().TryGetRow(id, out _)) return;
        args.AddMenuItem(new MenuItem
        {
            Priority = int.MaxValue,
            Name = "加入回收清单", PrefixChar = 'K', PrefixColor = RecycleAppearance.PrefixColor,
            IsEnabled = !Config.ItemIds.Contains(id),
            OnClicked = _ => Queue(() => AddItem(id)),
        });
    }

    internal bool AddItem(uint rawId)
    {
        var id = RecycleList.BaseId(rawId);
        if (id is 0 or >= 500_000 || !Data.GetExcelSheet<Item>().TryGetRow(id, out _)
            || !RecycleList.Add(Config.ItemIds, id)) return false;
        Save();
        return true;
    }

    internal void Remove(uint id) => RemoveItem(id);

    internal bool RemoveItem(uint id)
    {
        id = RecycleList.BaseId(id);
        if (!Config.ItemIds.Remove(id)) return false;
        Config.SaleStatistics.Remove(id);
        Save();
        return true;
    }

    internal bool Clear()
    {
        if (Config.ItemIds.Count == 0) return false;
        Config.ItemIds.Clear();
        Config.SaleStatistics.Clear();
        Save();
        return true;
    }

    internal bool IsListOpen => window?.IsOpen == true;

    internal bool SetSaleStatistics(SaleStatisticsUpdate update) => ApplySaleStatistics(update, false);
    internal bool AddItemWithSaleStatistics(SaleStatisticsUpdate update) => ApplySaleStatistics(update, true);

    private bool ApplySaleStatistics(SaleStatisticsUpdate update, bool addIfMissing)
    {
        var id = RecycleList.BaseId(update.ItemId);
        var value = new SaleStatistics(update.OldestSaleAt, update.ObservedAt, update.AverageUnitPrice);
        if (id is 0 or >= 500_000 || !Data.GetExcelSheet<Item>().TryGetRow(id, out _)
            || (!addIfMissing && !Config.ItemIds.Contains(id))
            || !SaleStatisticsDisplay.IsValid(value, DateTimeOffset.UtcNow)) return false;
        var existing = Config.SaleStatistics.GetValueOrDefault(id);
        // A delayed caller must not overwrite a newer observation.
        if (!SaleStatisticsRules.CanReplace(existing, value)) return false;
        if (Config.ItemIds.Contains(id) && existing == value) return true;
        if (addIfMissing) RecycleList.Add(Config.ItemIds, id);
        if (value == new SaleStatistics()) Config.SaleStatistics.Remove(id);
        else Config.SaleStatistics[id] = value;
        Save();
        return true;
    }

    internal bool SetListOpen(bool open)
    {
        if (window is null) return false;
        if (open) window.RequestOpen();
        else window.CloseList();
        return true;
    }

    internal bool SetHighlightListedItems(bool enabled)
    {
        if (Config.HighlightListedItems == enabled) return true;
        Config.HighlightListedItems = enabled;
        Save();
        return true;
    }

    internal bool SetHideAutoRetainerGcOverlay(bool enabled)
    {
        if (Config.HideAutoRetainerGcOverlay == enabled) return true;
        Config.HideAutoRetainerGcOverlay = enabled;
        Save();
        return true;
    }

    internal bool SetShowExpertDeliveryLevels(bool enabled)
    {
        if (Config.ShowExpertDeliveryLevels == enabled) return true;
        Config.ShowExpertDeliveryLevels = enabled;
        Save();
        return true;
    }

    internal void Save()
    {
        itemSnapshot = Config.ItemIds.ToArray();
        Revision++;
        PluginInterface.SavePluginConfig(Config);
    }

    internal void OpenList() => Queue(() => SetListOpen(true));
    internal uint[] HighlightedItemIds() => Config.HighlightListedItems ? itemSnapshot : [];

    private void DrawOverlays()
    {
        if (disposing) return;
        overlayHider?.Draw();
        bagOverlay?.Draw();
    }

    private void Queue(Action action) => _ = Framework.Run(() =>
    {
        if (disposing) return;
        try { action(); }
        catch (Exception exception) { Log.Error(exception, "回收之王操作失败。"); }
    });

    public async ValueTask DisposeAsync()
    {
        Task? pendingStartup;
        lock (nativeLifecycle)
        {
            if (disposing) return;
            disposing = true;
            startupCancellation?.Cancel();
            pendingStartup = nativeStartup;
        }

        try
        {
            if (pendingStartup != null) await pendingStartup.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (startupCancellation?.IsCancellationRequested == true) { }
        catch (Exception error) { Log.Error(error, "卸载时发现回收之王初始化失败。"); }
        finally
        {
            startupCancellation?.Dispose();
            await DisposeNativeAsync().ConfigureAwait(false);
        }
    }

    private async Task DisposeNativeAsync()
    {
        if (!toolkitStarted) return;
        toolkitStarted = false;
        try
        {
            await Framework.RunOnFrameworkThread(() =>
            {
                ipc?.Dispose();
                if (highlightIpcRegistered) PluginInterface.GetIpcProvider<uint[]>(HighlightIpcName).UnregisterFunc();
                PluginInterface.UiBuilder.Draw -= DrawOverlays;
                overlayHider?.Dispose();
                ContextMenu.OnMenuOpened -= OnMenuOpened;
                PluginInterface.UiBuilder.OpenMainUi -= OpenList;
                PluginInterface.UiBuilder.OpenConfigUi -= OpenList;
                foreach (var command in registeredCommands) Commands.RemoveHandler(command);
                window?.StopPendingOpen();
                MarketRefresh?.Dispose();
                Sales?.Dispose();
                Desynthesis?.Dispose();
                Armoury?.Dispose();
                inventoryButton?.Dispose();
                deliveryLevels?.Dispose();
                window?.Close();
            }).ConfigureAwait(false);
            // Keep the toolkit alive until its native window has finished releasing.
            if (window is { } list) await list.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            await KamiToolKitLibrary.DisposeAsync().ConfigureAwait(false);
        }
    }
}
