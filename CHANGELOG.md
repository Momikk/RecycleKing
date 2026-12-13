# 更新记录

## 0.1.8.1 — 2026-12-13

· 出售、分解、垃圾出库和行情更新提示统一发送到 Echo 频道。

### English

· Send sale, desynthesis, Armoury Chest transfer and market update messages to the Echo channel.

## 0.1.8.0 — 2026-12-10

· 改善回收清单关闭、重开及开窗重载时的窗口处理。

### English

· Improve recycling-list handling when closing, reopening, or reloading the plugin with the window open.

## 0.1.7.5 — 2026-12-04

· 启动时等 Daily Routines 就绪再加载界面。

### English

· Wait for Daily Routines to be ready before loading the interface on startup.

## 0.1.7.4 — 2026-12-04

· 恢复启动时等待 Daily Routines，最多等 60 秒。<br>
· 修复加载界面时可能卡住游戏启动的问题。

### English

· Restore the startup wait of up to 60 seconds for Daily Routines.<br>
· Prevent interface loading from blocking game startup.

## 0.1.7.3 — 2026-12-04

· 收到游戏卡死反馈后，撤回启动时等待 Daily Routines 的改动。

### English

· Roll back the startup wait for Daily Routines after reports of game freezes.

## 0.1.7.2 — 2026-12-04

· 启动时最多等 Daily Routines 60 秒，再启用功能。<br>
· 手动启用插件时立即加载。

### English

· Wait up to 60 seconds for Daily Routines before enabling features on startup.<br>
· Load immediately when the plugin is enabled manually.

## 0.1.7.1 — 2026-11-30

· 修复批量出售刚开始就停止的问题。

### English

· Fix an issue that could stop batch sales as soon as they started.

## 0.1.7.0 — 2026-11-21

· 回收清单新增可排序的平均单价。<br>
· 支持其他插件读取或写入平均单价。

### English

· Add a sortable average unit price to the recycling list.<br>
· Let other plugins read or update the average unit price.

## 0.1.6.2 — 2026-11-21

· 修复成交记录先显示时清单更新中断的问题。

### English

· Fix updates interrupted by sales history loading before listings.

## 0.1.6.1 — 2026-11-21

· 修复打开市场布告板时关闭回收清单并中断更新的问题。

### English

· Fix an issue where opening the market board closed the recycling list and interrupted updates.

## 0.1.6.0 — 2026-11-21

· 支持在市场布告板附近更新单项或整份清单的成交统计。

### English

· Refresh sale statistics for one item or the entire list near a market board.

## 0.1.5.0 — 2026-11-19

· 清单新增最早售出日期、距统计天数和更新距今天数。<br>
· 支持按名称、日期和天数排序。<br>
· 将「移出清单」按钮改名为「删除」。<br>
· 支持其他插件导入物品时一并传入统计。

### English

· Show the earliest sale date, days from that sale to observation, and days since the update.<br>
· Sort the list by name, date, or age.<br>
· Rename the removal button to Delete.<br>
· Accept statistics along with items imported from other plugins.

## 0.1.4.3 — 2026-11-19

· 自动分解时跳过本轮产生的新物品。<br>
· 向联动插件提供分解后保留的产物堆数。

### English

· Skip newly produced items during auto desynthesis.<br>
· Report the number of output stacks kept after desynthesis to other plugins.

## 0.1.4.2 — 2026-11-18

· 批量出售时，等上一笔交易完成后再继续。<br>
· 完善出售日志。

### English

· Wait for each sale to finish before continuing with the next.<br>
· Improve sale logging.

## 0.1.4.1 — 2026-11-17

· 移除「废品回收」按钮的悬停提示。

### English

· Remove the tooltip from the recycling button.

## 0.1.4.0 — 2026-11-17

· 新增插件IPC。

### English

· Add plugin IPC.

## 0.1.3.5 — 2026-11-06

· 背包只剩 5 个空格时，停止垃圾出库。

### English

· Stop Garbage Out when only five bag slots are free.

## 0.1.3.4 — 2026-11-04

· 修复珍稀及独占道具确认不生效导致自动分解中断的问题。

### English

· Fix auto desynthesis stopping when rare or unique item confirmation fails.

## 0.1.3.3 — 2026-11-04

· 支持自动确认当前分解清单上的珍稀及独占道具。<br>
· 精简插件简介。

### English

· Automatically confirm rare and unique items in the current desynthesis list.<br>
· Shorten the plugin description.

## 0.1.3.2 — 2026-11-03

· 修复自动分解在物品仍在处理时中断的问题。<br>
· 完善分解日志。

### English

· Fix an issue that stopped auto desynthesis while an item was still processing.<br>
· Improve desynthesis logging.

## 0.1.3.1 — 2026-11-03

· 修复自动分解卡在第一件物品的结果窗口的问题。<br>
· 移除「自动分解」和「垃圾出库」按钮的悬停提示。

### English

· Fix auto desynthesis getting stuck on the results window after the first item.<br>
· Remove tooltips from the Auto Desynthesis and Garbage Out buttons.

## 0.1.3.0 — 2026-11-03

· 新增兵装库「垃圾出库」功能。<br>
· 修复自动分解无法识别部分物品的问题。

### English

· Add Armoury Chest cleanup.<br>
· Fix automatic desynthesis failing to recognize some items.

## 0.1.2.0 — 2026-11-03

· 新增「自动分解」，逐件分解当前标签页中的物品。<br>
· 切换标签、清单变化或需要手动确认时停止分解。<br>
· 停止后，已提交的分解仍可能完成。

### English

· Add Auto Desynthesis to process items in the current tab one at a time.<br>
· Stop desynthesis when the tab or list changes, or when manual confirmation is needed.<br>
· Desynthesis already submitted may finish after stopping.

## 0.1.1.2 — 2026-10-28

· 将「加入回收清单」移到右键菜单底部。

### English

· Move Add to Recycling List to the bottom of the context menu.

## 0.1.1.1 — 2026-10-24

· 物品说明、右键菜单或出售确认框遮住背包格子时，暂时隐藏粉色标记。

### English

· Hide pink markers on bag slots covered by item tooltips, context menus, or sale dialogs.

## 0.1.1.0 — 2026-10-23

· 打开雇员出售列表时，固定显示「废品回收」。<br>
· 手动出售或改价时，暂时停用「废品回收」。

### English

· Keep the recycling button visible while the retainer sale list is open.<br>
· Disable recycling during manual sales or price changes.

## 0.1.0.5 — 2026-10-23

· 加快批量出售，减少窗口闪烁。

### English

· Speed up batch selling and reduce window flicker.

## 0.1.0.4 — 2026-10-23

· 修复雇员回收卡在右键菜单的问题。<br>
· 核对出售菜单失败时显示具体原因。

### English

· Fix an issue that left retainer recycling stuck in the item menu.<br>
· Show why the sale menu could not be verified.

## 0.1.0.3 — 2026-10-23

· 打开雇员主菜单时就能使用「废品回收」。<br>
· 支持通过雇员出售清单物品。<br>
· 关闭或切换雇员时停止回收。

### English

· Use the recycling button directly from the retainer's main menu.<br>
· Sell items from the list through a retainer.<br>
· Stop recycling when dismissing or switching retainers.

## 0.1.0.2 — 2026-10-23

· 将背包按钮改为「废品回收」，可批量出售清单里的物品。<br>
· 仅在可以出售时显示「废品回收」按钮。<br>
· 批量出售支持 HQ 物品和整组数量。<br>
· 再次点击「废品回收」可停止。<br>
· 可通过插件设置或 `/rking` 打开清单。<br>
· 出售后继续保留清单条目。

### English

· Turn the bag button into a batch sale button for items on the recycling list.<br>
· Show the recycling button only when selling is available.<br>
· Support HQ items and full stacks in batch sales.<br>
· Click the recycling button again to stop.<br>
· Open the list through plugin settings or `/rking`.<br>
· Keep list entries after selling the items.

## 0.1.0.1 — 2026-10-23

· 回收清单按物品名称拼音排序。<br>
· 清单里的背包物品显示粉色遮罩和 X。<br>
· 回收标记优先于压价之王 0.1.0.21 的蓝框。<br>
· 新增隐藏 AutoRetainer 军票悬浮框的选项，默认开启。

### English

· Sort the recycling list by the pinyin of item names.<br>
· Mark listed items in bags with a pink overlay and X.<br>
· Show recycling markers ahead of UndercutKing 0.1.0.21's blue outlines.<br>
· Add an option to hide the AutoRetainer Grand Company overlay, enabled by default.

## 0.1.0.0 — 2026-10-23

· 新增背包「回收废品」入口。<br>
· 右键菜单新增带粉色 K 的「加入回收清单」。<br>
· 清单显示物品图标和名称，可移出单项或清空。<br>
· HQ 和 NQ 物品共用一个清单条目。<br>
· 筹备稀有品列表新增物品品级。

### English

· Add a recycling button to the inventory.<br>
· Add a pink K menu entry for adding an item to the recycling list.<br>
· Show item icons and names, with options to remove entries or clear the list.<br>
· Store HQ and NQ versions of an item as one entry.<br>
· Show item levels in the Expert Delivery list.
