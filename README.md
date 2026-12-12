# GPT 桌宠

运行于 Windows 桌面的透明置顶桌宠，带有流畅的动态表情与物理反馈，同时支持查看本机 Codex 账号额度。

## 动效预览

| 轻触反应 | 灵动细节 | 边界弹跳 |
| :---: | :---: | :---: |
| <img src="assets/previews/cowlick.gif" width="240" alt="轻触反应" /> | <img src="assets/previews/tail-wag.gif" width="240" alt="灵动细节" /> | <img src="assets/previews/corner-rebound.gif" width="240" alt="边界弹跳" /> |

> 更多细节互动与隐藏反应留待你在桌面上亲自发掘。

## 基本使用

- **启动与常驻**：双击 `GPT.exe`，角色会出现在桌面右下角（默认无边框透明置顶、不占用任务栏，且保持单实例运行）。
- **拖拽与互动**：左键可将角色拖到桌面任意位置；拖至屏幕边缘松手时会自动回弹。鼠标悬停、点击或拖拽时，角色会随之做出不同的神态与动作反馈。
- **头顶互动**：不用按键，从上往下快速划过头顶，或贴着呆毛横向掠过，她会缩着脑袋露出委屈的 `><` 表情。
- **状态与设置**：右键点击角色可呼出或关闭状态菜单。在设置中可以调整角色大小、菜单不透明度，以及剩余额度与重置倒计时两项显示开关；窗口位置与设置均自动保存。

隐藏两项状态就能看到她的自言自语。点进文字框，按回车即可退出输入并换一句话。试试「我回来了」「晚安」或「星星」，也可以在菜单开着时，让鼠标从刘海上左右来回掠过。留言仅在本机匹配预设短语。

## 状态数据

账号额度通过本机 Codex 的 App Server 读取。若 Codex 已使用同一个 ChatGPT 账号登录，菜单用进度条和百分比显示剩余额度，并显示重置倒计时。[Codex App Server 文档](https://learn.chatgpt.com/docs/app-server#6-rate-limits-chatgpt)

角色动画跟随 Windows 的画面合成节拍，可见帧率受显示器刷新率和系统负载影响。

## 环境与构建

当前构建适用于 Windows x64，运行需要 [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)。

```powershell
dotnet publish .\DragonPet.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:EnableSingleFileAnalyzer=false -p:DebugType=None -o .\release
```

仓库目录结构：`src/` 存放应用入口、状态核心、角色渲染与界面源码；`assets/` 存放角色立绘、拆分部件、图标与预览动图。

## 角色参考

当前使用选定的透明正面立绘 `assets/GPT-front.png`。程序去除外层贴纸白边，独立绘制图层。角色造型参考 ZipZipPipe 的 ChatGPT 白紫龙娘。[原设整理](https://github.com/HABAI182/ai-girls-atlas/blob/main/characters/gpt/README.md)
