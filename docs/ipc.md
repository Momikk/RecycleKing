# 回收之王 IPC

通过 Dalamud IPC 管理回收清单和显示设置，或启动、停止及查询回收之王的批处理。

## 调用方式

回收之王从 0.1.4.0 起提供此组接口。用 `IDalamudPluginInterface.GetIpcSubscriber<参数类型, 返回类型>` 按表中的完整名称订阅，无参数时只写返回类型。

0.1.7.5 的冷启动 IPC 在原生初始化完成后可用。等待 Daily Routines 加载并注册 `/pdr` 的上限为 60 秒，期间若收到 `IpcNotReadyError`，可以稍后重试。手动启用时直接开始初始化。

返回 `Task<T>` 的接口用 `await` 等待结果。游戏线程上应避免用 `.Result` 或 `.Wait()` 阻塞。插件未加载时调用可能抛出 `IpcNotReadyError`，卸载期间已排队的调用也可能失败。

## 接口列表

| 接口 | 参数 | 返回 | 用途 |
| --- | --- | --- | --- |
| `RecycleKing.GetApiVersion` | 无 | `int` | 当前接口版本为 `1`。 |
| `RecycleKing.GetItemIds` | 无 | `Task<uint[]>` | 读取已保存的完整回收清单，返回基础物品 ID。 |
| `RecycleKing.GetHighlightedItemIds` | 无 | `uint[]` | 保留原接口。关闭粉色标记时返回空数组。 |
| `RecycleKing.AddItem` | `uint itemId` | `Task<bool>` | 添加有效物品，HQ 和 NQ 归并。已有或无效 ID 返回 `false`。 |
| `RecycleKing.AddItemWithSaleStatistics` | `string json` | `Task<bool>` | 0.1.5.0 起，一次调用加入物品并保存成交统计；已有物品更新统计。 |
| `RecycleKing.SetSaleStatistics` | `string json` | `Task<bool>` | 0.1.5.0 起，更新已在清单中的物品统计，不添加物品。 |
| `RecycleKing.GetSaleStatistics` | 无 | `Task<string>` | 0.1.5.0 起，返回已保存统计的 JSON 数组。 |
| `RecycleKing.RemoveItem` | `uint itemId` | `Task<bool>` | 移除物品，接受基础或 HQ 编码。未登记时返回 `false`。 |
| `RecycleKing.ClearItems` | 无 | `Task<bool>` | 清空回收清单。清单原本为空时返回 `false`。 |
| `RecycleKing.SetListOpen` | `bool open` | `Task<bool>` | 请求打开或关闭清单窗口。通过 `GetStatus` 确认实际显示。 |
| `RecycleKing.SetHighlightListedItems` | `bool enabled` | `Task<bool>` | 保存背包粉色标记开关。 |
| `RecycleKing.SetHideAutoRetainerGcOverlay` | `bool enabled` | `Task<bool>` | 保存隐藏 AutoRetainer 军票悬浮框的开关。 |
| `RecycleKing.SetShowExpertDeliveryLevels` | `bool enabled` | `Task<bool>` | 保存稀有品品级列开关。 |
| `RecycleKing.StartBatchSale` / `RecycleKing.StopBatchSale` | 无 | `Task<bool>` | 启动或停止「废品回收」。 |
| `RecycleKing.StartBatchDesynthesis` / `RecycleKing.StopBatchDesynthesis` | 无 | `Task<bool>` | 启动或停止当前原生标签的「自动分解」。 |
| `RecycleKing.StartArmouryCleanup` / `RecycleKing.StopArmouryCleanup` | 无 | `Task<bool>` | 启动或停止「垃圾出库」，保留套装装备及 5 个普通背包空格。 |
| `RecycleKing.GetStatus` | 无 | `Task<string>` | 返回 JSON 状态快照。 |

## 批处理

调用启动接口前，先核对调用方自己的触发条件并打开对应的游戏窗口。废品回收还需要打开普通背包。三种批处理互斥。

`Start…` 返回 `true` 表示已启动。游戏条件不足、无待处理项目或该操作已在运行时返回 `false`。`Stop…` 只停止指定操作，已提交的游戏动作仍可能完成。停止时仍待核对的游戏动作可能暂时阻止同类操作重新启动。

## 状态快照

`GetStatus` 包含 `listOpen`、`highlightListedItems`、`hideAutoRetainerGcOverlay` 和 `showExpertDeliveryLevels`。`batchSale`、`batchDesynthesis`、`armouryCleanup` 各包含 `running`、`confirmedItems` 和 `message`。`batchSale` 另含 `confirmedStacks`。计数来自当前或最近一次成功启动的批次。`message` 是供人阅读的中文提示，调用方可以用布尔值判断是否已启动或正在运行。

从 0.1.4.3 起，`batchDesynthesis` 另含可选整数 `outputRows`，统计原批全部完成后当前标签页中仍保留且已经核对的产物，每行计一次。默认值为 `0`，每次成功启动时归零，只有正常完成时才赋值。旧版缺少该字段时按 `0` 处理。

调用方应结合本批启动是否已受理、`running=false`、原批确认件数和正常完成状态判断结束。`outputRows=0` 本身无法判定完成。原有「当前标签页已分解完成。」提示和接口版本 `1` 保持不变。

## 成交统计（0.1.5.0）

`AddItemWithSaleStatistics` 和 `SetSaleStatistics` 接受同一 JSON 对象。`itemId` 为物品 ID，接受 HQ 编码，按基础 ID 保存。`oldestSaleAt` 为这次统计实际读到的最早成交时间，`observedAt` 为实际统计时间。两个时间使用带时区的 ISO 8601 字符串，也可为 `null`。日期按本机时区显示，天数取完整的 24 小时。“距统计”用 `observedAt - oldestSaleAt`，“更新距今”用当前时间减 `observedAt`。缺少数据的单元格留空。

从 0.1.7.0 起，可用 JSON number 传入同次统计的未取整平均金币单价 `averageUnitPrice`，在 C# 中为 `decimal?`。无样本可传 `null`，省略或传 `null` 时，均价留空。计算时，把本次完整在售中单价最低的 5 条（不足 5 条取实际条数）和本次全部成交的单价等权平均，每条只计一次。`AddItemWithSaleStatistics` 和 `SetSaleStatistics` 会把均价与两个时间保存为同一条观测，`GetSaleStatistics` 返回原值。界面显示最多两位小数，接口版本 `1` 和原有接口签名保持不变。

输入必须是单个对象，最长 2048 字符。拒绝无效物品、未来时间、UnixEpoch 前的默认时间、最早成交晚于统计时间，以及用更旧或缺失的统计时间覆盖已有观测。同一统计时间内容冲突时拒绝，重复的相同快照返回 `true`；更新的统计可以替换旧记录。`AddItemWithSaleStatistics` 先核对全部数据，再一次保存物品和统计，`SetSaleStatistics` 对未登记物品返回 `false`。删除物品或清空清单时一并删除统计，旧 `AddItem` 入口仍可使用。接口版本仍为 `1`，旧插件可能没有这些新端点；调用方应处理 `IpcNotReadyError`，必要时退回旧 `AddItem`，不要因此出售或丢弃物品。

`GetSaleStatistics` 返回 `[{"itemId":5187,"oldestSaleAt":"2026-07-01T08:00:00+00:00","observedAt":"2026-11-19T14:00:00+00:00","averageUnitPrice":99.625}]` 这样的数组，只含已保存的统计。清单内 HQ/NQ 共用一份最近收到的统计，调用方负责当前世界与查询范围的归属。清单的更新按钮通过原生市场布告板读取当前世界的在售和成交历史。

```csharp
using System.Text.Json;

var add = pluginInterface.GetIpcSubscriber<string, Task<bool>>("RecycleKing.AddItemWithSaleStatistics");
var json = JsonSerializer.Serialize(new { itemId, oldestSaleAt, observedAt, averageUnitPrice });
bool accepted = await add.InvokeFunc(json);
// 已有条目同样可更新；false 表示本次数据未应用，不能据此判定物品已处理。
```

## 调用示例

启动垃圾出库后，通过状态快照读取任务状态。调用方收到停止指令时，可调用 `StopArmouryCleanup`。

```csharp
using System.Text.Json;

var start = pluginInterface.GetIpcSubscriber<Task<bool>>("RecycleKing.StartArmouryCleanup");
var status = pluginInterface.GetIpcSubscriber<Task<string>>("RecycleKing.GetStatus");
var started = await start.InvokeFunc();
using var snapshot = JsonDocument.Parse(await status.InvokeFunc());
bool running = snapshot.RootElement.GetProperty("armouryCleanup").GetProperty("running").GetBoolean();

// 在调用方收到停止指令时使用。
var stop = pluginInterface.GetIpcSubscriber<Task<bool>>("RecycleKing.StopArmouryCleanup");
// await stop.InvokeFunc();
```
