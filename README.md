<p align="center">
  <img src="images/icon.png" alt="回收之王图标" width="128" />
</p>

<h1 align="center">回收之王 RecycleKing</h1>

<p align="center">用于整理 FFXIV 回收清单、批量处理背包废品的 Dalamud 插件。</p>

<p align="center"><strong>当前版本：0.1.7.5</strong></p>

<p align="center">
  <a href="CHANGELOG.zh-CN.md">查看更新记录</a> · <a href="docs/ipc.md">插件联动 IPC</a> · <a href="README.en.md">English README</a>
</p>

## 当前功能

- 右键将物品加入回收清单
- 标记背包里的清单物品
- 批量出售背包里的清单物品（NPC 商店或雇员）
- 将兵装库里未登记到配装的物品移入背包
- 自动分解当前页签里的物品
- 显示筹备稀有品列表中的装备品级
- 隐藏 AutoRetainer 的军票交纳悬浮框

输入 `/rking` 或 `/recycleking` 可打开回收清单。

## 安装方法

1. 输入 `/xlsettings`，进入 **插件 → 第三方插件**。
2. 添加以下库链，勾选启用并保存：

   ```text
   https://raw.githubusercontent.com/Momikk/DalamudPlugins/main/pluginmaster.json
   ```

3. 输入 `/xlplugins`，搜索 **回收之王** 或 **RecycleKing**，安装并启用。

## 问题反馈

如果你在使用中遇到问题，欢迎到 [GitHub Issues](https://github.com/Momikk/RecycleKing/issues) 提交反馈。

## 项目声明

回收之王是免费、开源的社区第三方插件，与 SQUARE ENIX、盛趣游戏及《最终幻想 XIV》官方无附属关系。

## 开源许可证

Copyright (C) 2026 Momikk。

本项目采用 **GNU Affero General Public License v3.0（AGPL-3.0-only）** 授权，完整条款见 [LICENSE](LICENSE)。

原生 UI 使用 MIT 授权的 KamiToolKit，版权与修改说明见[第三方声明](THIRD-PARTY-NOTICES.md)。
