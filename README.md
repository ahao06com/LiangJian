# 晾笺 · LiangJian

挂在屏幕顶部的一根晾衣绳：便签纸被木夹夹在麻绳上，随手记、随手看，收起时只剩一条细细的状态条。

![晾笺预览](assets/preview.png)

## 特性

- **晾衣绳造型**：一条贝塞尔曲线麻绳，木夹夹着便签纸，纸有投影、圆角与顶边高光；窗口无边框、透明、置顶
- **便签**：5 种纸色（杏黄 / 薄荷 / 蜜桃 / 晴蓝 / 丁香）各有同色系木夹；`NO. 01` 编号；输入即自动保存
- **完成**：点「○ 完成」切换，完成后文字加删除线并变淡；点「×」摘掉便签（有内容会二次确认）
- **分页**：按屏幕宽度自动一行放 1–3 张，`‹ 1/2 ›` 翻页；`＋ 新笺`（或 `Ctrl+N`）新建并自动聚焦
- **收起**：点「收起」或按 `Esc`，整条收到屏幕顶部只剩一根状态条，点「展开」还原；位置、收起状态都会记住
- **拖动**：按住顶栏即可上下左右移动整根晾衣绳（限制在屏幕工作区内），松手后记住相对位置；`WorkArea` 变化（分辨率、任务栏改动）时自动重排
- **系统监控**：顶栏实时显示 CPU 占用率、内存占用率、GPU 温度和 CPU 温度（见下）

![收起状态](assets/fold.png)

| 指标 | 来源 | 说明 |
| --- | --- | --- |
| CPU 占用 | `GetSystemTimes` 差分 | 每秒采样，无依赖 |
| 内存 | `GlobalMemoryStatusEx` | 悬停可看「已用 / 共 / 可用」GB |
| GPU 温度 | NVIDIA NVML（`nvml.dll`） | 仅 NVIDIA 显卡，无显卡时显示 `—` |
| CPU 温度 | `Thermometer.exe` + WMI | 点击「测温」后以管理员身份启动辅助程序，读取 `LENOVO_OTHER_METHOD`（**仅联想机型**），通过共享内存回传读数 |

## 运行与构建

**运行**：运行 `dist\LiangJian.exe`（`Thermometer.exe` 需与它同目录，用于 CPU 温度）。系统要求 Windows 10 / 11，自带 .NET Framework 4.x，无需额外安装。

**构建**：双击 `build.bat` 或在终端执行：

```bat
build.bat
```

使用系统自带的 `csc.exe` 直接编译出 `dist\LiangJian.exe`（WPF，32 KB）和 `dist\Thermometer.exe`（控制台，6 KB），不需要 Visual Studio 或 .NET SDK。

**自测**：`dist\LiangJian.exe --test` 会在 `dist\test-data\` 跑一遍新建 / 翻页 / 收起 / 保存 / 监控采样的冒烟测试，并输出截图 `preview.png`、`fold.png`，退出码 0 表示通过。

## 操作速查

| 操作 | 效果 |
| --- | --- |
| 按住顶栏空白处拖动 | 上下左右移动晾衣绳（限制在屏幕工作区内） |
| `＋ 新笺` / `Ctrl+N` | 新建一张便签并聚焦输入框 |
| `‹` `›` | 上一页 / 下一页 |
| `○ 完成` | 切换完成状态（删除线） |
| 彩色圆点 | 换纸色（木夹同色） |
| 卡片右上 `×` | 删除该便签 |
| `收起` / `Esc` | 收起到顶部；点「展开 ﹀」恢复 |
| 顶栏 `退出` | 保存并退出程序 |

## 数据与隐私

全部数据保存在 `%LOCALAPPDATA%\晾笺\notes.xml`：便签正文、颜色、完成状态、横向位置、距顶部距离、收起状态、当前页。写入采用临时文件 + `File.Replace` 原子替换，上一版自动保留为 `notes.xml.bak`。程序没有网络代码。

## 项目结构

```
Rack.cs          主程序：窗口/界面绘制、便签卡片、晾衣绳、分页、收起、数据存取、自测入口
Meters.cs        顶栏监控：CPU/内存/GPU 采样与展示（partial class Rack）
Thermometer.cs   测温辅助程序：管理员权限读取联想 WMI 温度传感器，共享内存回传
build.bat        一键构建
tools/           图标生成器（make-icon.bat / make-icon.cs，重新生成 assets/icon.ico）
assets/          预览图与图标
```

## 已知限制

- CPU 温度仅支持联想机型（`root\wmi` 的 `LENOVO_OTHER_METHOD`），其他机型会停在「重试」；且每次启动需点一次「测温」并确认 UAC
- GPU 温度仅支持 NVIDIA 显卡
- 仅支持 Windows；界面为中文
- 仅纯文本便签，不支持图片、Markdown、云同步

## License

[MIT](LICENSE)
